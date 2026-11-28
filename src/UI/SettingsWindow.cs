using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using CatKeyboard.Models;
using CatKeyboard.Services;
using CatKeyboard.Visuals;

namespace CatKeyboard.UI
{
    public sealed class SettingsWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly TypingStatsTracker _stats;
        private readonly Action _onSettingsChanged;
        private readonly Action _onPreviewHandover;
        private readonly Action _onResetPosition;
        private readonly Action _onPreviewSound;
        private readonly Action<SoundProfileKind> _onPreviewSoundProfile;
        private readonly Action _onRequestAppExit;
        private readonly Func<HotkeySlot, HotkeyRegState> _getHotkeyState;
        private readonly Action<bool> _onHotkeyRecordingChanged;

        private sealed class HotkeyRecorderRow
        {
            public HotkeySlot Slot;
            public HotkeyBinding DefaultBinding;
            public Button CaptureButton;
            public Button ClearButton;
            public Button ResetButton;
            public TextBlock HintText;
        }

        private readonly List<HotkeyRecorderRow> _hotkeyRows = new List<HotkeyRecorderRow>();
        private HotkeySlot? _recordingSlot;

        private CatVariant _activeCat;
        private bool _isDarkTheme;
        private bool _initializing = true;
        private DateTime _lastSoundPreviewUtc = DateTime.MinValue;
        private int _activeTabIndex;

        // Sidebar controls
        private readonly List<Border> _navButtons = new List<Border>();
        private readonly List<TextBlock> _navLabels = new List<TextBlock>();
        private readonly List<UIElement> _tabPages = new List<UIElement>();
        private Ellipse _sidebarCatDot;
        private TextBlock _sidebarCatName;
        private TextBlock _sidebarCatMode;
        private TextBlock _pageTitleText;

        // Tab 0: Cat & Shift
        private readonly List<Border> _shiftModePills = new List<Border>();
        private readonly List<Border> _dayBreedCards = new List<Border>();
        private readonly List<Border> _nightBreedCards = new List<Border>();
        private readonly List<Border> _fixedBreedCards = new List<Border>();
        private Border _autoShiftCard;
        private Border _fixedShiftCard;
        private ComboBox _dayHourCombo;
        private ComboBox _dayMinCombo;
        private ComboBox _nightHourCombo;
        private ComboBox _nightMinCombo;

        // Tab 1: Appearance & Dress-up
        private readonly List<Border> _kbThemeCards = new List<Border>();
        private readonly CatCanvasRenderer _portraitRenderer = new CatCanvasRenderer();
        private ComboBox _wardrobeCat;
        private Image _outfitPortrait;
        private CheckBox _glasses;
        private CheckBox _bow;
        private bool _syncingOutfit;
        private readonly RadioButton[] _headwear = new RadioButton[3];
        private Slider _scaleSlider;
        private TextBlock _scaleValueText;
        private Slider _opacitySlider;
        private TextBlock _opacityValueText;

        // Tab 2: Bubbles & Privacy & Fullscreen
        private CheckBox _showBubblesToggle;
        private readonly List<Border> _bubbleFilterPills = new List<Border>();
        private CheckBox _showScrollToggle;
        private readonly List<Border> _fullscreenPills = new List<Border>();
        private CheckBox _autoPasswordToggle;
        private readonly List<Border> _privacyStylePills = new List<Border>();

        // Tab 3: Sound & Switches
        private CheckBox _soundEnabledToggle;
        private readonly List<RadioButton> _soundProfiles = new List<RadioButton>();
        private CheckBox _soundTypingToggle;
        private CheckBox _soundInteractToggle;
        private Slider _volumeSlider;
        private TextBlock _volumeValueText;
        private TextBox _auditionField;

        public bool IsAuditioning
        {
            get { return _activeTabIndex == 3 && _auditionField.IsKeyboardFocusWithin; }
        }

        // Tab 4: Stats & Companion
        private TextBlock _statKeysText;
        private TextBlock _statClicksText;
        private TextBlock _statPeakWpmText;
        private TextBlock _statPetsText;
        private Grid _chartGrid;
        private readonly List<Border> _statsOverlayPills = new List<Border>();
        private CheckBox _restReminderToggle;
        private readonly List<Border> _restMinutePills = new List<Border>();
        private static readonly int[] RestMinuteChoices = new int[] { 25, 45, 60, 90 };

        // Tab 5: Window & System & Updates
        private CheckBox _snapEdgesToggle;
        private CheckBox _autoDockEdgesToggle;
        private CheckBox _lockToggle;
        private CheckBox _altDragToggle;
        private CheckBox _autoStartToggle;
        private CheckBox _autoUpdateToggle;
        private TextBlock _updateStatusText;
        private TextBlock _updateNotesText;
        private Button _checkUpdateBtn;
        private Button _installUpdateBtn;
        private Button _openReleaseBtn;
        private StackPanel _updateActionPanel;
        private UpdateReleaseInfo _cachedRelease;
        private bool _isCheckingUpdate;
        private bool _isDownloadingUpdate;

        private DispatcherTimer _statsRefreshTimer;

        public SettingsWindow(
            AppSettings settings,
            TypingStatsTracker stats,
            CatVariant currentCat,
            Action onSettingsChanged,
            Action onPreviewHandover,
            Action onResetPosition,
            Action onPreviewSound,
            Action<SoundProfileKind> onPreviewSoundProfile,
            Func<HotkeySlot, HotkeyRegState> getHotkeyState,
            Action<bool> onHotkeyRecordingChanged,
            Action onRequestAppExit = null,
            UpdateReleaseInfo initialRelease = null,
            int initialTabIndex = -1)
        {
            _settings = settings;
            _stats = stats;
            _activeCat = currentCat;
            _onSettingsChanged = onSettingsChanged;
            _onPreviewHandover = onPreviewHandover;
            _onResetPosition = onResetPosition;
            _onPreviewSound = onPreviewSound;
            _onPreviewSoundProfile = onPreviewSoundProfile;
            _getHotkeyState = getHotkeyState;
            _onHotkeyRecordingChanged = onHotkeyRecordingChanged;
            _onRequestAppExit = onRequestAppExit;
            _cachedRelease = initialRelease;

            Title = "猫猫敲键盘 · 设置";
            Width = 728;
            Height = 564;
            MinWidth = 640;
            MinHeight = 480;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize = 13;

            ApplyThemeResources(CatCatalog.IsDarkMood(_activeCat));
            SetResourceReference(BackgroundProperty, "BgCanvas");

            BuildLayout();
            RefreshFromSettings();
            SyncActiveCat(_activeCat);
            if (_cachedRelease != null)
            {
                ApplyUpdateInfoToUi(_cachedRelease);
            }

            int startTab = (initialTabIndex >= 0 && initialTabIndex <= 5)
                ? initialTabIndex
                : _settings.LastSettingsTab;
            SelectTab(startTab, false);

            _statsRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.0) };
            _statsRefreshTimer.Tick += delegate
            {
                if (_activeTabIndex == 4) RefreshStats();
            };
            _statsRefreshTimer.Start();

            Deactivated += delegate { CancelHotkeyRecording(); };
            Closed += delegate
            {
                CancelHotkeyRecording();
                if (_statsRefreshTimer != null) _statsRefreshTimer.Stop();
                _settings.Save();
            };
            SourceInitialized += delegate { UpdateWorkArea(); };
            LocationChanged += delegate { UpdateWorkArea(); };
        }

        public void OpenUpdateTabAndCheck()
        {
            SelectTab(5, true);
            if (_cachedRelease == null || !_cachedRelease.HasUpdate)
            {
                StartCheckForUpdates();
            }
        }

        public void SetUpdateReleaseInfo(UpdateReleaseInfo release)
        {
            _cachedRelease = release;
            ApplyUpdateInfoToUi(release);
        }

        private void UpdateWorkArea()
        {
            HwndSource source = PresentationSource.FromVisual(this) as HwndSource;
            if (source == null || source.CompositionTarget == null) return;
            var area = System.Windows.Forms.Screen.FromHandle(source.Handle).WorkingArea;
            MaxHeight = Math.Max(460.0, area.Height * source.CompositionTarget.TransformFromDevice.M22 - 20.0);
        }

        private void ApplyThemeResources(bool isDark)
        {
            _isDarkTheme = isDark;
            // Design tokens inspired by warm cream/coral editorial system (light) & charcoal elevated surfaces (dark)
            if (!isDark)
            {
                SetBrush("BgCanvas", Color.FromRgb(250, 249, 245));        // #FAF9F5
                SetBrush("BgSidebar", Color.FromRgb(245, 240, 232));       // #F5F0E8
                SetBrush("BgCard", Color.FromRgb(239, 233, 222));          // #EFE9DE
                SetBrush("BgCardActive", Color.FromRgb(232, 224, 210));    // #E8E0D2
                SetBrush("BgControl", Color.FromRgb(250, 249, 245));       // #FAF9F5
                SetBrush("BorderHairline", Color.FromRgb(230, 223, 216));  // #E6DFD8
                SetBrush("TextInk", Color.FromRgb(20, 20, 19));            // #141413
                SetBrush("TextBody", Color.FromRgb(61, 61, 58));           // #3D3D3A
                SetBrush("TextMuted", Color.FromRgb(108, 106, 100));       // #6C6A64
                SetBrush("Accent", Color.FromRgb(204, 120, 92));           // #CC785C
                SetBrush("AccentHover", Color.FromRgb(169, 88, 62));       // #A9583E
                SetBrush("AccentTint", Color.FromRgb(247, 232, 224));
                SetBrush("TrackOff", Color.FromRgb(212, 204, 194));
                SetBrush("OnAccent", Colors.White);
            }
            else
            {
                SetBrush("BgCanvas", Color.FromRgb(24, 23, 21));           // #181715
                SetBrush("BgSidebar", Color.FromRgb(31, 30, 27));          // #1F1E1B
                SetBrush("BgCard", Color.FromRgb(37, 35, 32));             // #252320
                SetBrush("BgCardActive", Color.FromRgb(49, 46, 41));
                SetBrush("BgControl", Color.FromRgb(28, 27, 24));
                SetBrush("BorderHairline", Color.FromRgb(56, 52, 47));
                SetBrush("TextInk", Color.FromRgb(250, 249, 245));         // #FAF9F5
                SetBrush("TextBody", Color.FromRgb(220, 217, 210));
                SetBrush("TextMuted", Color.FromRgb(160, 157, 150));       // #A09D96
                SetBrush("Accent", Color.FromRgb(204, 120, 92));           // #CC785C
                SetBrush("AccentHover", Color.FromRgb(222, 138, 110));
                SetBrush("AccentTint", Color.FromRgb(58, 40, 33));
                SetBrush("TrackOff", Color.FromRgb(72, 68, 62));
                SetBrush("OnAccent", Colors.White);
            }
        }

        private void SetBrush(string key, Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            Resources[key] = brush;
        }

        public void SyncActiveCat(CatVariant currentCat)
        {
            _activeCat = currentCat;
            bool dark = CatCatalog.IsDarkMood(currentCat);
            if (dark != _isDarkTheme)
            {
                ApplyThemeResources(dark);
            }

            if (_sidebarCatDot != null)
            {
                ThemePalette pal = ThemePalette.ForVariant(currentCat);
                _sidebarCatDot.Fill = new SolidColorBrush(pal.FurBase);
                _sidebarCatDot.Stroke = new SolidColorBrush(pal.EyeTop);
                _sidebarCatDot.StrokeThickness = 2.0;
            }
            if (_sidebarCatName != null)
            {
                _sidebarCatName.Text = CatCatalog.GetDisplayName(currentCat);
            }
            if (_sidebarCatMode != null)
            {
                _sidebarCatMode.Text = (_settings.ShiftMode == ShiftMode.Auto) ? "自动排班中" : "固定当班";
            }
            UpdateAllSelectionVisuals();
        }

        private void BuildLayout()
        {
            Grid shell = new Grid();
            shell.SetResourceReference(Panel.BackgroundProperty, "BgCanvas");
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Sidebar
            Border sidebar = new Border
            {
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(12, 16, 12, 14)
            };
            sidebar.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            sidebar.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");

            DockPanel sidebarDock = new DockPanel { LastChildFill = true };

            // Active Cat Pill at top of sidebar
            Border catBadge = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 9, 10, 9),
                Margin = new Thickness(0, 0, 0, 14)
            };
            catBadge.SetResourceReference(Border.BackgroundProperty, "BgCard");
            catBadge.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");

            StackPanel badgeRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _sidebarCatDot = new Ellipse { Width = 16, Height = 16, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            StackPanel badgeText = new StackPanel();
            _sidebarCatName = new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = 13 };
            _sidebarCatName.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
            _sidebarCatMode = new TextBlock { FontSize = 11, Margin = new Thickness(0, 1, 0, 0) };
            _sidebarCatMode.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            badgeText.Children.Add(_sidebarCatName);
            badgeText.Children.Add(_sidebarCatMode);
            badgeRow.Children.Add(_sidebarCatDot);
            badgeRow.Children.Add(badgeText);
            catBadge.Child = badgeRow;
            DockPanel.SetDock(catBadge, Dock.Top);
            sidebarDock.Children.Add(catBadge);

            // Done button tucked cleanly at bottom of sidebar
            Button doneBtn = CreateStyledButton("完成", true);
            doneBtn.IsCancel = true;
            doneBtn.Height = 34;
            doneBtn.Margin = new Thickness(0, 10, 0, 0);
            doneBtn.Click += delegate { Close(); };
            DockPanel.SetDock(doneBtn, Dock.Bottom);
            sidebarDock.Children.Add(doneBtn);

            // Sidebar Navigation List
            StackPanel navList = new StackPanel();
            string[] navTitles = new string[]
            {
                "猫咪排班",
                "外观装扮",
                "气泡场景",
                "音效轴体",
                "统计陪伴",
                "窗口系统"
            };
            for (int i = 0; i < navTitles.Length; i++)
            {
                int idx = i;
                Border item = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    Background = Brushes.Transparent
                };
                TextBlock label = new TextBlock
                {
                    Text = navTitles[i],
                    FontSize = 13,
                    FontWeight = FontWeights.Medium
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "TextBody");
                item.Child = label;
                item.Focusable = true;
                AutomationProperties.SetName(item, navTitles[i]);
                item.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.Key != Key.Enter && e.Key != Key.Space) return;
                    SelectTab(idx);
                    e.Handled = true;
                };
                item.MouseLeftButtonUp += delegate { SelectTab(idx); };
                _navButtons.Add(item);
                _navLabels.Add(label);
                navList.Children.Add(item);
            }
            sidebarDock.Children.Add(navList);
            sidebar.Child = sidebarDock;

            Grid.SetColumn(sidebar, 0);
            shell.Children.Add(sidebar);

            // Right Content Area
            DockPanel rightDock = new DockPanel();
            _pageTitleText = new TextBlock
            {
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(24, 18, 24, 12)
            };
            _pageTitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
            DockPanel.SetDock(_pageTitleText, Dock.Top);
            rightDock.Children.Add(_pageTitleText);

            Grid pageHost = new Grid();
            _tabPages.Add(BuildCatShiftPage());
            _tabPages.Add(BuildAppearancePage());
            _tabPages.Add(BuildBubblesScenePage());
            _tabPages.Add(BuildSoundPage());
            _tabPages.Add(BuildStatsPage());
            _tabPages.Add(BuildSystemPage());

            for (int i = 0; i < _tabPages.Count; i++)
            {
                ScrollViewer sv = new ScrollViewer
                {
                    Content = _tabPages[i],
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Padding = new Thickness(24, 0, 24, 20),
                    Focusable = false,
                    Visibility = Visibility.Collapsed
                };
                pageHost.Children.Add(sv);
            }
            rightDock.Children.Add(pageHost);

            Grid.SetColumn(rightDock, 1);
            shell.Children.Add(rightDock);
            Content = shell;
        }

        private void SelectTab(int index)
        {
            SelectTab(index, true);
        }

        private void SelectTab(int index, bool persistTab)
        {
            if (index < 0 || index > 5) index = 0;
            CancelHotkeyRecording();
            _activeTabIndex = index;
            if (persistTab && !_initializing && _settings.LastSettingsTab != index)
            {
                _settings.LastSettingsTab = index;
                _settings.Save();
            }
            string[] headers = new string[]
            {
                "猫咪排班",
                "外观与装扮",
                "气泡与场景",
                "音效与轴体",
                "统计与陪伴",
                "窗口与系统"
            };
            _pageTitleText.Text = headers[index];

            Grid pageHost = ((DockPanel)((Grid)Content).Children[1]).Children[1] as Grid;
            for (int i = 0; i < _navButtons.Count; i++)
            {
                bool active = (i == index);
                if (active)
                {
                    _navButtons[i].SetResourceReference(Border.BackgroundProperty, "BgCard");
                    _navLabels[i].SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
                    _navLabels[i].FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    _navButtons[i].Background = Brushes.Transparent;
                    _navLabels[i].SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                    _navLabels[i].FontWeight = FontWeights.Medium;
                }

                if (pageHost != null && i < pageHost.Children.Count)
                {
                    pageHost.Children[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                }
            }

            if (index == 4)
            {
                RefreshStats();
            }
        }

        // ---------------- TAB 0: Cat & Shift ----------------
        private UIElement BuildCatShiftPage()
        {
            StackPanel stack = new StackPanel();

            WrapPanel shortcuts = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            Button wardrobe = CreateStyledButton("猫咪衣橱", false);
            wardrobe.Margin = new Thickness(0, 0, 8, 0);
            wardrobe.Click += delegate { SelectTab(1); };
            Button sounds = CreateStyledButton("试敲音效", false);
            sounds.Click += delegate
            {
                SelectTab(3);
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
                {
                    if (_activeTabIndex == 3 && _auditionField.IsEnabled) _auditionField.Focus();
                }));
            };
            shortcuts.Children.Add(wardrobe);
            shortcuts.Children.Add(sounds);
            stack.Children.Add(shortcuts);

            // Mode segmented card
            StackPanel modeContent = new StackPanel();
            modeContent.Children.Add(MakeSettingRow("换岗模式", BuildSegmentedRow(
                new string[] { "昼夜自动换岗", "固定单只猫猫" },
                _shiftModePills,
                delegate(int idx)
                {
                    _settings.ShiftMode = (idx == 0) ? ShiftMode.Auto : ShiftMode.Fixed;
                    OnSettingMutated();
                })));
            modeContent.Children.Add(BuildHotkeyRecorderRow("快速换猫快捷键", HotkeySlot.NextCat, HotkeyBinding.Empty));
            stack.Children.Add(MakeCard(modeContent));

            // Auto shift schedule & Day/Night breed pickers
            StackPanel autoContent = new StackPanel();
            autoContent.Children.Add(MakeCardTitle("日班猫猫"));
            autoContent.Children.Add(BuildBreedGrid(_dayBreedCards, delegate(CatVariant v)
            {
                _settings.DayCatVariant = v;
                OnSettingMutated();
            }));

            _dayHourCombo = MakeTimeCombo(24);
            _dayMinCombo = MakeTimeCombo(60);
            AutomationProperties.SetName(_dayHourCombo, "日班开始小时");
            AutomationProperties.SetName(_dayMinCombo, "日班开始分钟");
            autoContent.Children.Add(MakeSettingRow("日班上岗时间", MakeTimePanel(_dayHourCombo, _dayMinCombo)));

            autoContent.Children.Add(MakeDivider());
            autoContent.Children.Add(MakeCardTitle("夜班猫猫"));
            autoContent.Children.Add(BuildBreedGrid(_nightBreedCards, delegate(CatVariant v)
            {
                _settings.NightCatVariant = v;
                OnSettingMutated();
            }));

            _nightHourCombo = MakeTimeCombo(24);
            _nightMinCombo = MakeTimeCombo(60);
            AutomationProperties.SetName(_nightHourCombo, "夜班开始小时");
            AutomationProperties.SetName(_nightMinCombo, "夜班开始分钟");
            autoContent.Children.Add(MakeSettingRow("夜班接班时间", MakeTimePanel(_nightHourCombo, _nightMinCombo)));

            _autoShiftCard = MakeCard(autoContent);
            stack.Children.Add(_autoShiftCard);

            // Fixed breed picker
            StackPanel fixedContent = new StackPanel();
            fixedContent.Children.Add(MakeCardTitle("选择当班猫猫"));
            fixedContent.Children.Add(BuildBreedGrid(_fixedBreedCards, delegate(CatVariant v)
            {
                _settings.ShiftMode = ShiftMode.Fixed;
                _settings.FixedCatVariant = v;
                OnSettingMutated();
            }));
            _fixedShiftCard = MakeCard(fixedContent);
            stack.Children.Add(_fixedShiftCard);

            // Preview handover CTA
            Button previewBtn = CreateStyledButton("演示挥爪换岗动画", true);
            previewBtn.Height = 36;
            previewBtn.HorizontalAlignment = HorizontalAlignment.Left;
            previewBtn.Padding = new Thickness(18, 0, 18, 0);
            previewBtn.Margin = new Thickness(0, 2, 0, 0);
            previewBtn.Click += delegate
            {
                if (_onPreviewHandover != null) _onPreviewHandover();
            };
            stack.Children.Add(previewBtn);

            return stack;
        }

        private WrapPanel BuildBreedGrid(List<Border> bucket, Action<CatVariant> onSelect)
        {
            WrapPanel wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            for (int i = 0; i < CatCatalog.AllBreeds.Length; i++)
            {
                CatVariant breed = CatCatalog.AllBreeds[i];
                ThemePalette pal = ThemePalette.ForVariant(breed);

                Border card = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(1.5),
                    Padding = new Thickness(9, 6, 10, 6),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    Tag = breed
                };
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Ellipse dot = new Ellipse
                {
                    Width = 13,
                    Height = 13,
                    Fill = new SolidColorBrush(pal.FurBase),
                    Stroke = new SolidColorBrush(pal.EyeTop),
                    StrokeThickness = 2.0,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                TextBlock txt = new TextBlock
                {
                    Text = CatCatalog.GetDisplayName(breed),
                    FontSize = 12,
                    FontWeight = FontWeights.Medium,
                    VerticalAlignment = VerticalAlignment.Center
                };
                txt.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
                row.Children.Add(dot);
                row.Children.Add(txt);
                card.Child = row;
                card.MouseLeftButtonUp += delegate { onSelect(breed); };
                bucket.Add(card);
                wrap.Children.Add(card);
            }
            return wrap;
        }

        // ---------------- TAB 1: Appearance & Dress-up ----------------
        private UIElement BuildAppearancePage()
        {
            StackPanel stack = new StackPanel();
            stack.Children.Add(BuildWardrobeCard());

            // Keyboard Theme Swatches
            StackPanel kbContent = new StackPanel();
            kbContent.Children.Add(MakeCardTitle("键盘配色"));
            WrapPanel kbWrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 2) };
            KeyboardThemeKind[] themes = new KeyboardThemeKind[]
            {
                KeyboardThemeKind.Auto,
                KeyboardThemeKind.WarmCream,
                KeyboardThemeKind.NightAmber,
                KeyboardThemeKind.SakuraPink,
                KeyboardThemeKind.MatchaGreen,
                KeyboardThemeKind.CyberDark
            };
            for (int i = 0; i < themes.Length; i++)
            {
                KeyboardThemeKind t = themes[i];
                ThemePalette previewPal = ThemePalette.ApplyKeyboardTheme(ThemePalette.ForVariant(_activeCat), t);
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(1.5),
                    Padding = new Thickness(10, 7, 12, 7),
                    Margin = new Thickness(0, 0, 8, 8),
                    Cursor = Cursors.Hand,
                    Tag = t
                };
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Border swatch = new Border
                {
                    Width = 16,
                    Height = 12,
                    CornerRadius = new CornerRadius(3),
                    Background = new SolidColorBrush(t == KeyboardThemeKind.Auto ? Color.FromRgb(204, 120, 92) : previewPal.KeyCap),
                    BorderBrush = new SolidColorBrush(t == KeyboardThemeKind.Auto ? Color.FromRgb(120, 130, 152) : previewPal.KeyCapLit),
                    BorderThickness = new Thickness(2.2),
                    Margin = new Thickness(0, 0, 7, 0)
                };
                TextBlock txt = new TextBlock { Text = CatCatalog.GetKeyboardThemeName(t), FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
                txt.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
                row.Children.Add(swatch);
                row.Children.Add(txt);
                card.Child = row;
                card.MouseLeftButtonUp += delegate
                {
                    _settings.KeyboardTheme = t;
                    OnSettingMutated();
                };
                _kbThemeCards.Add(card);
                kbWrap.Children.Add(card);
            }
            kbContent.Children.Add(kbWrap);
            stack.Children.Add(MakeCard(kbContent));

            // Scale & Opacity
            StackPanel sizeContent = new StackPanel();
            _scaleValueText = MakeValueTag();
            _scaleSlider = MakeSlider(0.5, 2.0, 0.05, "挂件尺寸");
            _scaleSlider.ValueChanged += OnSliderChanged;
            sizeContent.Children.Add(MakeSettingRow("挂件尺寸", MakeSliderPanel(_scaleSlider, _scaleValueText)));

            _opacityValueText = MakeValueTag();
            _opacitySlider = MakeSlider(0.3, 1.0, 0.05, "不透明度");
            _opacitySlider.ValueChanged += OnSliderChanged;
            sizeContent.Children.Add(MakeSettingRow("不透明度", MakeSliderPanel(_opacitySlider, _opacityValueText)));
            stack.Children.Add(MakeCard(sizeContent));

            return stack;
        }

        private Border BuildWardrobeCard()
        {
            StackPanel card = new StackPanel();
            card.Children.Add(MakeCardTitle("猫咪衣橱"));
            DockPanel fitting = new DockPanel();
            _outfitPortrait = new Image { Width = 136, Height = 120, Margin = new Thickness(0, 0, 16, 0) };
            DockPanel.SetDock(_outfitPortrait, Dock.Left);
            fitting.Children.Add(_outfitPortrait);

            StackPanel choices = new StackPanel();
            _wardrobeCat = new ComboBox { MinWidth = 96 };
            foreach (CatVariant cat in CatCatalog.AllBreeds) _wardrobeCat.Items.Add(CatCatalog.GetDisplayName(cat));
            _wardrobeCat.SelectedIndex = (int)_activeCat;
            choices.Children.Add(MakeSettingRow("试穿猫咪", _wardrobeCat));

            WrapPanel accessories = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            _glasses = new CheckBox { Content = "圆框眼镜", Margin = new Thickness(0, 0, 14, 4) };
            _bow = new CheckBox { Content = "蝴蝶结" };
            foreach (CheckBox toggle in new CheckBox[] { _glasses, _bow })
            {
                toggle.SetResourceReference(Control.ForegroundProperty, "TextInk");
                toggle.Checked += OnOutfitChanged;
                toggle.Unchecked += OnOutfitChanged;
                accessories.Children.Add(toggle);
            }
            choices.Children.Add(accessories);
            TextBlock headLabel = new TextBlock { Text = "头饰", Margin = new Thickness(0, 4, 0, 4) };
            headLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            choices.Children.Add(headLabel);
            WrapPanel heads = new WrapPanel();
            string[] names = { "不戴", "耳机", "皇冠" };
            for (int i = 0; i < names.Length; i++)
            {
                RadioButton option = new RadioButton {
                    GroupName = "Headwear", Content = names[i], Margin = new Thickness(0, 0, 10, 4)
                };
                option.SetResourceReference(Control.ForegroundProperty, "TextInk");
                option.Checked += OnOutfitChanged;
                _headwear[i] = option;
                heads.Children.Add(option);
            }
            choices.Children.Add(heads);
            fitting.Children.Add(choices);
            card.Children.Add(fitting);
            _wardrobeCat.SelectionChanged += delegate { RefreshWardrobe(); };
            return MakeCard(card);
        }

        private void OnOutfitChanged(object sender, RoutedEventArgs e)
        {
            if (_initializing || _syncingOutfit) return;
            CatVariant cat = (CatVariant)_wardrobeCat.SelectedIndex;
            _settings.SetOutfit(cat, new CatOutfit {
                Glasses = _glasses.IsChecked == true, Bow = _bow.IsChecked == true,
                Head = _headwear[1].IsChecked == true ? HeadwearKind.Headphones :
                    _headwear[2].IsChecked == true ? HeadwearKind.MiniCrown : HeadwearKind.None
            });
            RefreshWardrobe();
            OnSettingMutated();
        }

        private void RefreshWardrobe()
        {
            CatVariant cat = (CatVariant)_wardrobeCat.SelectedIndex;
            CatOutfit outfit = _settings.GetOutfit(cat);
            _syncingOutfit = true;
            try
            {
                _glasses.IsChecked = outfit.Glasses;
                _bow.IsChecked = outfit.Bow;
                _headwear[(int)outfit.Head].IsChecked = true;
            }
            finally { _syncingOutfit = false; }
            _outfitPortrait.Source = _portraitRenderer.CreateWardrobePortrait(cat, outfit);
            AutomationProperties.SetName(_outfitPortrait, CatCatalog.GetDisplayName(cat) + "试穿预览");
        }

        // ---------------- TAB 2: Bubbles, Fullscreen & Privacy ----------------
        private UIElement BuildBubblesScenePage()
        {
            StackPanel stack = new StackPanel();

            StackPanel bubbleContent = new StackPanel();
            bubbleContent.Children.Add(MakeCardTitle("键鼠气泡"));
            _showBubblesToggle = MakeToggleRow(bubbleContent, "显示键鼠气泡");
            bubbleContent.Children.Add(MakeSettingRow("气泡过滤", BuildSegmentedRow(
                new string[] { "全部键鼠", "仅组合快捷键" },
                _bubbleFilterPills,
                delegate(int idx)
                {
                    _settings.BubbleFilter = (BubbleFilterMode)idx;
                    OnSettingMutated();
                })));
            _showScrollToggle = MakeToggleRow(bubbleContent, "显示滚轮气泡");
            stack.Children.Add(MakeCard(bubbleContent));

            StackPanel fsContent = new StackPanel();
            fsContent.Children.Add(MakeCardTitle("全屏应用感知"));
            fsContent.Children.Add(MakeSettingRow("同屏全屏时", BuildSegmentedRow(
                new string[] { "隐藏并静音", "仅静音", "不干预" },
                _fullscreenPills,
                delegate(int idx)
                {
                    _settings.FullscreenBehavior = (FullscreenBehavior)idx;
                    OnSettingMutated();
                })));
            stack.Children.Add(MakeCard(fsContent));

            StackPanel privContent = new StackPanel();
            privContent.Children.Add(MakeCardTitle("隐私保护"));
            _autoPasswordToggle = MakeToggleRow(privContent, "密码框自动保护");
            privContent.Children.Add(MakeSettingRow("保护方式", BuildSegmentedRow(
                new string[] { "脱敏 •••", "隐藏气泡" },
                _privacyStylePills,
                delegate(int idx)
                {
                    _settings.PrivacyMaskStyle = (PrivacyMaskStyle)idx;
                    OnSettingMutated();
                })));
            privContent.Children.Add(BuildHotkeyRecorderRow("一键隐私快捷键", HotkeySlot.Privacy, HotkeyBinding.DefaultPrivacy));
            TextBlock privNote = new TextBlock
            {
                Text = "密码框自动脱敏；管理员窗口等系统受限界面将自动静默保护",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            privNote.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            privContent.Children.Add(privNote);
            stack.Children.Add(MakeCard(privContent));

            return stack;
        }

        // ---------------- TAB 3: Sound & Switches ----------------
        private UIElement BuildSoundPage()
        {
            StackPanel stack = new StackPanel();

            StackPanel mainSound = new StackPanel();
            _soundEnabledToggle = MakeToggleRow(mainSound, "开启音效");
            _volumeValueText = MakeValueTag();
            _volumeSlider = MakeSlider(0.05, 1.0, 0.05, "音效音量");
            _volumeSlider.ValueChanged += OnVolumeSliderChanged;
            mainSound.Children.Add(MakeSettingRow("主音量", MakeSliderPanel(_volumeSlider, _volumeValueText)));
            mainSound.Children.Add(BuildHotkeyRecorderRow("一键静音快捷键", HotkeySlot.Mute, HotkeyBinding.Empty));
            stack.Children.Add(MakeCard(mainSound));

            StackPanel profileContent = new StackPanel();
            profileContent.Children.Add(MakeCardTitle("键盘轴体音色"));
            WrapPanel profileWrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 2) };
            SoundProfileKind[] profiles = new SoundProfileKind[]
            {
                SoundProfileKind.Thock,
                SoundProfileKind.Clicky,
                SoundProfileKind.Tactile,
                SoundProfileKind.Silent,
                SoundProfileKind.PawSoft
            };
            for (int i = 0; i < profiles.Length; i++)
            {
                SoundProfileKind p = profiles[i];
                RadioButton card = new RadioButton
                {
                    Content = CatCatalog.GetSoundProfileName(p), GroupName = "SoundProfile",
                    Padding = new Thickness(3, 0, 4, 0), Margin = new Thickness(0, 4, 12, 8),
                    VerticalContentAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand
                };
                card.SetResourceReference(Control.ForegroundProperty, "TextInk");
                card.Checked += delegate
                {
                    if (_initializing || _settings.SoundProfile == p) return;
                    _settings.SoundProfile = p;
                    OnSettingMutated();
                };
                card.Click += delegate
                {
                    if (_onPreviewSoundProfile != null) _onPreviewSoundProfile(p);
                };
                _soundProfiles.Add(card);
                profileWrap.Children.Add(card);
            }
            profileContent.Children.Add(profileWrap);
            profileContent.Children.Add(MakeCardTitle("试敲区"));
            _auditionField = new TextBox { MinHeight = 32, Padding = new Thickness(8, 5, 8, 5) };
            _auditionField.SetResourceReference(Control.BackgroundProperty, "BgControl");
            _auditionField.SetResourceReference(Control.ForegroundProperty, "TextInk");
            _auditionField.SetResourceReference(Control.BorderBrushProperty, "TextMuted");
            AutomationProperties.SetName(_auditionField, "试敲区");
            profileContent.Children.Add(_auditionField);
            stack.Children.Add(MakeCard(profileContent));

            StackPanel subSound = new StackPanel();
            _soundTypingToggle = MakeToggleRow(subSound, "键鼠敲击音效");
            _soundInteractToggle = MakeToggleRow(subSound, "猫猫互动与换岗音效");
            stack.Children.Add(MakeCard(subSound));

            return stack;
        }

        // ---------------- TAB 4: Stats & Companion ----------------
        private UIElement BuildStatsPage()
        {
            StackPanel stack = new StackPanel();

            // Today 4-metric summary grid
            Grid metricsGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            for (int c = 0; c < 4; c++)
            {
                metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            _statKeysText = AddMetricCard(metricsGrid, 0, "今日敲击");
            _statClicksText = AddMetricCard(metricsGrid, 1, "鼠标点击");
            _statPeakWpmText = AddMetricCard(metricsGrid, 2, "峰值 WPM");
            _statPetsText = AddMetricCard(metricsGrid, 3, "摸猫次数");
            stack.Children.Add(metricsGrid);

            // 7-day bar chart card
            StackPanel chartCardContent = new StackPanel();
            DockPanel chartHeader = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 8) };
            TextBlock chartTitle = MakeCardTitle("近 7 天敲击趋势");
            chartTitle.Margin = new Thickness(0);
            chartTitle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(chartTitle, Dock.Left);
            Button resetTodayBtn = CreateStyledButton("清空今日", false);
            resetTodayBtn.Height = 26;
            resetTodayBtn.FontSize = 11.5;
            resetTodayBtn.Padding = new Thickness(11, 0, 11, 0);
            resetTodayBtn.Click += delegate
            {
                if (_stats != null)
                {
                    _stats.ResetToday();
                    RefreshStats();
                }
            };
            DockPanel.SetDock(resetTodayBtn, Dock.Right);
            chartHeader.Children.Add(chartTitle);
            chartHeader.Children.Add(resetTodayBtn);
            chartCardContent.Children.Add(chartHeader);

            _chartGrid = new Grid { Height = 86 };
            chartCardContent.Children.Add(_chartGrid);
            stack.Children.Add(MakeCard(chartCardContent));

            // Widget badge & Sedentary rest reminder
            StackPanel companionContent = new StackPanel();
            companionContent.Children.Add(MakeSettingRow("桌面统计胶囊", BuildSegmentedRow(
                new string[] { "悬停/打字", "常驻", "关闭" },
                _statsOverlayPills,
                delegate(int idx)
                {
                    _settings.StatsOverlayMode = (StatsOverlayMode)idx;
                    OnSettingMutated();
                })));
            companionContent.Children.Add(MakeDivider());
            _restReminderToggle = MakeToggleRow(companionContent, "久坐休息提醒");
            companionContent.Children.Add(MakeSettingRow("连续活跃阈值", BuildSegmentedRow(
                new string[] { "25 分", "45 分", "60 分", "90 分" },
                _restMinutePills,
                delegate(int idx)
                {
                    _settings.RestReminderMinutes = RestMinuteChoices[idx];
                    OnSettingMutated();
                })));
            stack.Children.Add(MakeCard(companionContent));

            return stack;
        }

        private TextBlock AddMetricCard(Grid grid, int col, string label)
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 10, 10, 10),
                Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 3 ? 0 : 4, 0)
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");

            StackPanel sp = new StackPanel();
            TextBlock value = new TextBlock
            {
                Text = "0",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold
            };
            value.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
            TextBlock title = new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0)
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            sp.Children.Add(value);
            sp.Children.Add(title);
            card.Child = sp;

            Grid.SetColumn(card, col);
            grid.Children.Add(card);
            return value;
        }

        public void RefreshStats()
        {
            if (_stats == null || _statKeysText == null) return;
            DailyStatEntry today = _stats.Today;
            _statKeysText.Text = string.Format("{0:N0}", today.KeyPresses);
            _statClicksText.Text = string.Format("{0:N0}", today.MouseClicks);
            _statPeakWpmText.Text = today.PeakWpm.ToString();
            _statPetsText.Text = today.PetCount.ToString();

            if (_chartGrid == null) return;
            _chartGrid.Children.Clear();
            _chartGrid.ColumnDefinitions.Clear();

            IList<DailyStatEntry> days = _stats.GetLast7Days();
            int maxKeys = 100;
            for (int i = 0; i < days.Count; i++)
            {
                if (days[i].KeyPresses > maxKeys) maxKeys = days[i].KeyPresses;
            }

            for (int i = 0; i < days.Count; i++)
            {
                _chartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                DailyStatEntry d = days[i];
                bool isToday = (i == days.Count - 1);

                DockPanel colDock = new DockPanel { Margin = new Thickness(3, 0, 3, 0) };
                string shortDate = d.DateKey.Length >= 10 ? d.DateKey.Substring(5) : d.DateKey;
                TextBlock dateLbl = new TextBlock
                {
                    Text = isToday ? "今天" : shortDate,
                    FontSize = 10.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                dateLbl.SetResourceReference(TextBlock.ForegroundProperty, isToday ? "TextInk" : "TextMuted");
                DockPanel.SetDock(dateLbl, Dock.Bottom);
                colDock.Children.Add(dateLbl);

                Grid barArea = new Grid { Height = 60, VerticalAlignment = VerticalAlignment.Bottom };
                double ratio = (double)d.KeyPresses / maxKeys;
                double barH = Math.Max(4.0, Math.Round(ratio * 56.0));
                Border bar = new Border
                {
                    Height = barH,
                    Width = 22,
                    CornerRadius = new CornerRadius(5, 5, 2, 2),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    ToolTip = string.Format("{0}: {1:N0} 键 · {2:N0} 点击", shortDate, d.KeyPresses, d.MouseClicks)
                };
                bar.SetResourceReference(Border.BackgroundProperty, isToday ? "Accent" : "TrackOff");
                barArea.Children.Add(bar);
                colDock.Children.Add(barArea);

                Grid.SetColumn(colDock, i);
                _chartGrid.Children.Add(colDock);
            }
        }

        // ---------------- TAB 5: Window & System & Updates ----------------
        private UIElement BuildSystemPage()
        {
            StackPanel stack = new StackPanel();

            StackPanel winContent = new StackPanel();
            winContent.Children.Add(MakeCardTitle("桌面交互"));
            _snapEdgesToggle = MakeToggleRow(winContent, "拖拽贴边自动吸附");
            _autoDockEdgesToggle = MakeToggleRow(winContent, "拖到左右屏边自动收起");
            _lockToggle = MakeToggleRow(winContent, "锁定位置并开启鼠标穿透");
            _altDragToggle = MakeToggleRow(winContent, "锁定时按住 Alt 临时拖拽");
            winContent.Children.Add(BuildHotkeyRecorderRow("锁定穿透快捷键", HotkeySlot.Lock, HotkeyBinding.DefaultLock));
            stack.Children.Add(MakeCard(winContent));

            // GitHub Online Update card
            StackPanel updContent = new StackPanel();
            updContent.Children.Add(MakeCardTitle("在线更新 · GitHub"));
            DockPanel verRow = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 4, 0, 6) };
            StackPanel verLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock verLabel = new TextBlock
            {
                Text = "当前版本 v" + AppInfo.Version,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            verLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
            _updateStatusText = new TextBlock
            {
                Text = " · 未检查",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0)
            };
            _updateStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            verLeft.Children.Add(verLabel);
            verLeft.Children.Add(_updateStatusText);
            DockPanel.SetDock(verLeft, Dock.Left);

            _checkUpdateBtn = CreateStyledButton("检查更新", false);
            _checkUpdateBtn.Height = 28;
            _checkUpdateBtn.FontSize = 12;
            _checkUpdateBtn.Padding = new Thickness(12, 0, 12, 0);
            _checkUpdateBtn.Click += delegate { StartCheckForUpdates(); };
            DockPanel.SetDock(_checkUpdateBtn, Dock.Right);

            verRow.Children.Add(verLeft);
            verRow.Children.Add(_checkUpdateBtn);
            updContent.Children.Add(verRow);

            _autoUpdateToggle = MakeToggleRow(updContent, "启动时自动检查更新");

            _updateActionPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
            _updateActionPanel.Children.Add(MakeDivider());
            _updateNotesText = new TextBlock
            {
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 68,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _updateNotesText.SetResourceReference(TextBlock.ForegroundProperty, "TextBody");
            _updateActionPanel.Children.Add(_updateNotesText);

            StackPanel updBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _installUpdateBtn = CreateStyledButton("下载并重启更新", true);
            _installUpdateBtn.Height = 32;
            _installUpdateBtn.FontSize = 12.5;
            _installUpdateBtn.Padding = new Thickness(14, 0, 14, 0);
            _installUpdateBtn.Margin = new Thickness(0, 0, 8, 0);
            _installUpdateBtn.Click += delegate { StartDownloadAndInstallUpdate(); };

            _openReleaseBtn = CreateStyledButton("GitHub 发布页", false);
            _openReleaseBtn.Height = 32;
            _openReleaseBtn.FontSize = 12.5;
            _openReleaseBtn.Padding = new Thickness(12, 0, 12, 0);
            _openReleaseBtn.Click += delegate
            {
                string url = (_cachedRelease != null && !string.IsNullOrEmpty(_cachedRelease.HtmlUrl))
                    ? _cachedRelease.HtmlUrl
                    : AppInfo.ReleasesPageUrl;
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            };
            updBtns.Children.Add(_installUpdateBtn);
            updBtns.Children.Add(_openReleaseBtn);
            _updateActionPanel.Children.Add(updBtns);
            updContent.Children.Add(_updateActionPanel);
            stack.Children.Add(MakeCard(updContent));

            // System & Persisted Config card
            StackPanel sysContent = new StackPanel();
            sysContent.Children.Add(MakeCardTitle(AppSettings.IsPortableMode ? "系统与配置 · 便携模式" : "系统与配置 · 自动记住设置"));
            _autoStartToggle = MakeToggleRow(sysContent, "开机自动启动");

            WrapPanel sysActions = new WrapPanel { Margin = new Thickness(0, 8, 0, 2) };
            Button resetPosBtn = CreateStyledButton("重置挂件位置", false);
            resetPosBtn.Height = 30;
            resetPosBtn.FontSize = 12;
            resetPosBtn.Padding = new Thickness(12, 0, 12, 0);
            resetPosBtn.Margin = new Thickness(0, 0, 8, 4);
            resetPosBtn.Click += delegate
            {
                if (_onResetPosition != null) _onResetPosition();
            };

            Button openConfigBtn = CreateStyledButton("打开配置目录", false);
            openConfigBtn.Height = 30;
            openConfigBtn.FontSize = 12;
            openConfigBtn.Padding = new Thickness(12, 0, 12, 0);
            openConfigBtn.Margin = new Thickness(0, 0, 8, 4);
            openConfigBtn.Click += delegate
            {
                try
                {
                    _settings.Save();
                    string dir = AppSettings.SettingsDirectory;
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
                    }
                }
                catch { }
            };

            Button resetAllBtn = CreateStyledButton("恢复默认设置", false);
            resetAllBtn.Height = 30;
            resetAllBtn.FontSize = 12;
            resetAllBtn.Padding = new Thickness(12, 0, 12, 0);
            resetAllBtn.Margin = new Thickness(0, 0, 0, 4);
            resetAllBtn.Click += delegate
            {
                MessageBoxResult r = MessageBox.Show(
                    this,
                    "将所有外观、音效与交互选项恢复为默认值（保留当前窗口位置）？",
                    Title,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    _settings.ResetToDefaults(true);
                    _settings.Save();
                    RefreshFromSettings();
                    if (_onSettingsChanged != null) _onSettingsChanged();
                }
            };

            sysActions.Children.Add(resetPosBtn);
            sysActions.Children.Add(openConfigBtn);
            sysActions.Children.Add(resetAllBtn);
            sysContent.Children.Add(sysActions);
            stack.Children.Add(MakeCard(sysContent));

            return stack;
        }

        private void StartCheckForUpdates()
        {
            if (_isCheckingUpdate || _isDownloadingUpdate) return;
            _isCheckingUpdate = true;
            if (_checkUpdateBtn != null)
            {
                _checkUpdateBtn.IsEnabled = false;
                _checkUpdateBtn.Content = "检查中...";
            }
            if (_updateStatusText != null)
            {
                _updateStatusText.Text = " · 正在连接 GitHub...";
            }

            UpdateService.CheckForUpdatesAsync(delegate(UpdateReleaseInfo info)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isCheckingUpdate = false;
                    if (_checkUpdateBtn != null)
                    {
                        _checkUpdateBtn.IsEnabled = true;
                        _checkUpdateBtn.Content = "检查更新";
                    }
                    _cachedRelease = info;
                    ApplyUpdateInfoToUi(info);
                }));
            });
        }

        private void ApplyUpdateInfoToUi(UpdateReleaseInfo info)
        {
            if (_updateStatusText == null || _updateActionPanel == null || info == null) return;
            if (!string.IsNullOrEmpty(info.ErrorMessage))
            {
                _updateStatusText.Text = " · " + info.ErrorMessage;
                _updateActionPanel.Visibility = Visibility.Collapsed;
                return;
            }
            if (info.HasUpdate)
            {
                _updateStatusText.Text = " · 发现新版本 v" + info.Version;
                string summary = string.IsNullOrEmpty(info.ReleaseNotes)
                    ? "GitHub 已发布 v" + info.Version + "，点击下方按钮即可自动更新。"
                    : info.ReleaseNotes.Replace("\r\n", " ").Replace("\n", " ").Trim();
                if (summary.Length > 150) summary = summary.Substring(0, 150) + "...";
                _updateNotesText.Text = summary;
                _installUpdateBtn.IsEnabled = !string.IsNullOrEmpty(info.DownloadUrl);
                _installUpdateBtn.Content = string.IsNullOrEmpty(info.DownloadUrl) ? "请前往发布页下载" : "下载并重启更新";
                _updateActionPanel.Visibility = Visibility.Visible;
            }
            else
            {
                _updateStatusText.Text = " · 已是最新版本";
                _updateActionPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void StartDownloadAndInstallUpdate()
        {
            if (_isDownloadingUpdate || _cachedRelease == null || string.IsNullOrEmpty(_cachedRelease.DownloadUrl)) return;
            _isDownloadingUpdate = true;
            _installUpdateBtn.IsEnabled = false;
            _checkUpdateBtn.IsEnabled = false;
            _installUpdateBtn.Content = "下载中 0%";
            _updateStatusText.Text = " · 正在从 GitHub 下载 v" + _cachedRelease.Version + "...";

            UpdateService.DownloadAndStageUpdateAsync(
                _cachedRelease,
                delegate(int pct)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_installUpdateBtn != null) _installUpdateBtn.Content = "下载中 " + pct + "%";
                    }));
                },
                delegate(string stagedPath, string error)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _isDownloadingUpdate = false;
                        if (_checkUpdateBtn != null) _checkUpdateBtn.IsEnabled = true;

                        if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(stagedPath))
                        {
                            _installUpdateBtn.IsEnabled = true;
                            _installUpdateBtn.Content = "重试下载";
                            _updateStatusText.Text = " · 下载失败：" + (error ?? "未知错误");
                            return;
                        }

                        _settings.Save();
                        string launchError;
                        if (!UpdateService.LaunchSelfReplaceAndRestart(stagedPath, out launchError))
                        {
                            _installUpdateBtn.IsEnabled = true;
                            _installUpdateBtn.Content = "下载并重启更新";
                            _updateStatusText.Text = " · " + launchError;
                            MessageBox.Show(this, launchError, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        _updateStatusText.Text = " · 正在重启应用完成更新...";
                        if (_onRequestAppExit != null)
                        {
                            _onRequestAppExit();
                        }
                    }));
                });
        }

        // ---------------- UI Helper Factories ----------------
        private Border MakeCard(UIElement child)
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 13, 16, 13),
                Margin = new Thickness(0, 0, 0, 12),
                Child = child
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");
            return card;
        }

        private TextBlock MakeCardTitle(string text)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            return tb;
        }

        private Border MakeDivider()
        {
            Border b = new Border
            {
                Height = 1,
                Margin = new Thickness(0, 8, 0, 10)
            };
            b.SetResourceReference(Border.BackgroundProperty, "BorderHairline");
            return b;
        }

        private DockPanel MakeSettingRow(string label, UIElement control)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextInk");
            if (control is Control) AutomationProperties.SetName(control, label);
            DockPanel.SetDock(tb, Dock.Left);
            if (control is FrameworkElement)
            {
                ((FrameworkElement)control).HorizontalAlignment = HorizontalAlignment.Right;
            }
            DockPanel.SetDock(control, Dock.Right);
            row.Children.Add(tb);
            row.Children.Add(control);
            return row;
        }

        private CheckBox MakeToggleRow(Panel parent, string label)
        {
            CheckBox toggle = CreateToggleSwitch(label);
            toggle.Checked += OnToggleChanged;
            toggle.Unchecked += OnToggleChanged;
            parent.Children.Add(MakeSettingRow(label, toggle));
            return toggle;
        }

        private CheckBox CreateToggleSwitch(string name)
        {
            CheckBox cb = new CheckBox
            {
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(cb, name);

            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Border));
            root.Name = "Track";
            root.SetValue(Border.WidthProperty, 38.0);
            root.SetValue(Border.HeightProperty, 21.0);
            root.SetValue(Border.CornerRadiusProperty, new CornerRadius(10.5));
            root.SetResourceReference(Border.BackgroundProperty, "TrackOff");
            root.SetValue(Border.PaddingProperty, new Thickness(3));

            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Border));
            thumb.Name = "Thumb";
            thumb.SetValue(Border.WidthProperty, 15.0);
            thumb.SetValue(Border.HeightProperty, 15.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(7.5));
            thumb.SetValue(Border.BackgroundProperty, Brushes.White);
            thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            root.AppendChild(thumb);
            tpl.VisualTree = root;

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Accent"), "Track"));
            checkedTrig.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Thumb"));
            tpl.Triggers.Add(checkedTrig);

            Trigger disabledTrig = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrig.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "Track"));
            tpl.Triggers.Add(disabledTrig);

            cb.Template = tpl;
            return cb;
        }

        private Border BuildSegmentedRow(string[] labels, List<Border> bucket, Action<int> onPick)
        {
            Border container = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2)
            };
            container.SetResourceReference(Border.BackgroundProperty, "BgControl");
            container.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(11, 5, 11, 5),
                    Cursor = Cursors.Hand,
                    Background = Brushes.Transparent
                };
                TextBlock tb = new TextBlock
                {
                    Text = labels[i],
                    FontSize = 12,
                    FontWeight = FontWeights.Medium
                };
                tb.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                pill.Child = tb;
                pill.MouseLeftButtonUp += delegate { onPick(idx); };
                bucket.Add(pill);
                sp.Children.Add(pill);
            }
            container.Child = sp;
            return container;
        }

        private Button CreateStyledButton(string text, bool isPrimary)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "Bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(isPrimary ? 0 : 1));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bd.SetResourceReference(Border.BackgroundProperty, isPrimary ? "Accent" : "BgControl");
            if (!isPrimary)
            {
                bd.SetResourceReference(Border.BorderBrushProperty, "BorderHairline");
            }

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(isPrimary ? "AccentHover" : "BgCardActive"), "Bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            btn.SetResourceReference(Control.ForegroundProperty, isPrimary ? "OnAccent" : "TextInk");
            return btn;
        }

        private UIElement BuildHotkeyRecorderRow(string label, HotkeySlot slot, HotkeyBinding defaultBinding)
        {
            StackPanel container = new StackPanel();

            StackPanel controls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button captureBtn = CreateStyledButton("未设置", false);
            captureBtn.Height = 27;
            captureBtn.MinWidth = 112;
            captureBtn.FontSize = 12;
            captureBtn.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI, Segoe UI");
            captureBtn.Padding = new Thickness(10, 0, 10, 0);
            AutomationProperties.SetName(captureBtn, label);

            Button clearBtn = CreateStyledButton("清除", false);
            clearBtn.Height = 27;
            clearBtn.FontSize = 11.5;
            clearBtn.Padding = new Thickness(8, 0, 8, 0);
            clearBtn.Margin = new Thickness(6, 0, 0, 0);

            Button resetBtn = null;
            if (!defaultBinding.IsEmpty)
            {
                resetBtn = CreateStyledButton("默认", false);
                resetBtn.Height = 27;
                resetBtn.FontSize = 11.5;
                resetBtn.Padding = new Thickness(8, 0, 8, 0);
                resetBtn.Margin = new Thickness(6, 0, 0, 0);
            }

            controls.Children.Add(captureBtn);
            controls.Children.Add(clearBtn);
            if (resetBtn != null) controls.Children.Add(resetBtn);

            TextBlock hintText = new TextBlock
            {
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 1, 0, 3),
                Visibility = Visibility.Collapsed
            };
            hintText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

            HotkeyRecorderRow row = new HotkeyRecorderRow
            {
                Slot = slot,
                DefaultBinding = defaultBinding,
                CaptureButton = captureBtn,
                ClearButton = clearBtn,
                ResetButton = resetBtn,
                HintText = hintText
            };
            _hotkeyRows.Add(row);

            captureBtn.Click += delegate
            {
                if (_recordingSlot.HasValue && _recordingSlot.Value == row.Slot)
                {
                    CancelHotkeyRecording();
                }
                else
                {
                    BeginHotkeyRecording(row);
                }
            };
            captureBtn.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                HandleHotkeyPreviewKeyDown(row, e);
            };
            captureBtn.LostKeyboardFocus += delegate
            {
                if (_recordingSlot.HasValue && _recordingSlot.Value == row.Slot)
                {
                    CancelHotkeyRecording();
                }
            };
            clearBtn.Click += delegate
            {
                CancelHotkeyRecording();
                SetHotkeyBinding(row.Slot, HotkeyBinding.Empty);
                OnSettingMutated();
            };
            if (resetBtn != null)
            {
                resetBtn.Click += delegate
                {
                    CancelHotkeyRecording();
                    if (IsBindingDuplicateForSlot(row.Slot, row.DefaultBinding))
                    {
                        row.HintText.Text = "默认快捷键与其他槽位冲突，请先调整";
                        row.HintText.Visibility = Visibility.Visible;
                        return;
                    }
                    SetHotkeyBinding(row.Slot, row.DefaultBinding);
                    OnSettingMutated();
                };
            }

            container.Children.Add(MakeSettingRow(label, controls));
            container.Children.Add(hintText);
            return container;
        }

        private HotkeyBinding GetHotkeyBinding(HotkeySlot slot)
        {
            switch (slot)
            {
                case HotkeySlot.Privacy: return _settings.PrivacyHotkey;
                case HotkeySlot.Lock: return _settings.LockHotkey;
                case HotkeySlot.Mute: return _settings.MuteHotkey;
                case HotkeySlot.NextCat: return _settings.NextCatHotkey;
                default: return HotkeyBinding.Empty;
            }
        }

        private void SetHotkeyBinding(HotkeySlot slot, HotkeyBinding binding)
        {
            switch (slot)
            {
                case HotkeySlot.Privacy: _settings.PrivacyHotkey = binding; break;
                case HotkeySlot.Lock: _settings.LockHotkey = binding; break;
                case HotkeySlot.Mute: _settings.MuteHotkey = binding; break;
                case HotkeySlot.NextCat: _settings.NextCatHotkey = binding; break;
            }
        }

        private bool IsBindingDuplicateForSlot(HotkeySlot slot, HotkeyBinding candidate)
        {
            if (candidate.IsEmpty) return false;
            HotkeySlot[] all = new HotkeySlot[] { HotkeySlot.Privacy, HotkeySlot.Lock, HotkeySlot.Mute, HotkeySlot.NextCat };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == slot) continue;
                if (GetHotkeyBinding(all[i]).EqualsBinding(candidate)) return true;
            }
            return false;
        }

        private void BeginHotkeyRecording(HotkeyRecorderRow row)
        {
            CancelHotkeyRecording();
            _recordingSlot = row.Slot;
            if (_onHotkeyRecordingChanged != null)
            {
                _onHotkeyRecordingChanged(true);
            }
            row.CaptureButton.Content = "按下组合键...";
            row.CaptureButton.SetResourceReference(Control.ForegroundProperty, "Accent");
            row.HintText.Text = "Esc 取消 · Backspace 清空";
            row.HintText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            row.HintText.Visibility = Visibility.Visible;
            row.CaptureButton.Focus();
        }

        private void CancelHotkeyRecording()
        {
            if (!_recordingSlot.HasValue) return;
            _recordingSlot = null;
            if (_onHotkeyRecordingChanged != null)
            {
                _onHotkeyRecordingChanged(false);
            }
            RefreshHotkeyStates();
        }

        private void HandleHotkeyPreviewKeyDown(HotkeyRecorderRow row, KeyEventArgs e)
        {
            if (!_recordingSlot.HasValue || _recordingSlot.Value != row.Slot) return;
            e.Handled = true;

            Key actualKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            if (actualKey == Key.Escape)
            {
                CancelHotkeyRecording();
                return;
            }

            uint mods = 0;
            ModifierKeys km = Keyboard.Modifiers;
            if ((km & ModifierKeys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
            if ((km & ModifierKeys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
            if ((km & ModifierKeys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;
            if ((km & ModifierKeys.Windows) != 0 ||
                (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LWIN) & 0x8000) != 0 ||
                (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RWIN) & 0x8000) != 0)
            {
                mods |= NativeMethods.MOD_WIN;
            }

            if ((actualKey == Key.Back || actualKey == Key.Delete) && mods == 0)
            {
                _recordingSlot = null;
                SetHotkeyBinding(row.Slot, HotkeyBinding.Empty);
                if (_onHotkeyRecordingChanged != null) _onHotkeyRecordingChanged(false);
                OnSettingMutated();
                return;
            }

            uint vk = (uint)KeyInterop.VirtualKeyFromKey(actualKey);
            if (vk == 0 || KeyFormatter.IsModifier((int)vk))
            {
                return;
            }

            if (!HotkeyBinding.IsValidBinding(mods, vk))
            {
                row.HintText.Text = "请包含 Ctrl/Alt/Shift/Win 组合键";
                row.HintText.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                row.HintText.Visibility = Visibility.Visible;
                return;
            }

            HotkeyBinding candidate = new HotkeyBinding { Modifiers = mods, VirtualKey = vk };
            if (IsBindingDuplicateForSlot(row.Slot, candidate))
            {
                row.HintText.Text = "与其他快捷键重复，请换一个组合";
                row.HintText.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                row.HintText.Visibility = Visibility.Visible;
                return;
            }

            _recordingSlot = null;
            SetHotkeyBinding(row.Slot, candidate);
            if (_onHotkeyRecordingChanged != null) _onHotkeyRecordingChanged(false);
            OnSettingMutated();
        }

        public void RefreshHotkeyStates()
        {
            for (int i = 0; i < _hotkeyRows.Count; i++)
            {
                HotkeyRecorderRow row = _hotkeyRows[i];
                HotkeyBinding binding = GetHotkeyBinding(row.Slot);
                bool isRecording = _recordingSlot.HasValue && _recordingSlot.Value == row.Slot;
                if (isRecording)
                {
                    row.CaptureButton.Content = "按下组合键...";
                    row.CaptureButton.SetResourceReference(Control.ForegroundProperty, "Accent");
                }
                else
                {
                    HotkeyRegState state = _getHotkeyState != null ? _getHotkeyState(row.Slot) : HotkeyRegState.Unbound;
                    if (binding.IsEmpty)
                    {
                        row.CaptureButton.Content = "未设置（点击录制）";
                        row.CaptureButton.SetResourceReference(Control.ForegroundProperty, "TextMuted");
                        row.HintText.Visibility = Visibility.Collapsed;
                    }
                    else if (state == HotkeyRegState.Conflict)
                    {
                        row.CaptureButton.Content = binding.FormatDisplay() + " · 冲突";
                        row.CaptureButton.SetResourceReference(Control.ForegroundProperty, "Accent");
                        row.HintText.Text = "已被其他应用占用，请点击重新录制";
                        row.HintText.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                        row.HintText.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        row.CaptureButton.Content = binding.FormatDisplay();
                        row.CaptureButton.SetResourceReference(Control.ForegroundProperty, "TextInk");
                        row.HintText.Visibility = Visibility.Collapsed;
                    }
                }

                row.ClearButton.IsEnabled = !binding.IsEmpty;
                if (row.ResetButton != null)
                {
                    row.ResetButton.IsEnabled = !binding.EqualsBinding(row.DefaultBinding);
                }
            }
        }

        private Slider MakeSlider(double min, double max, double tick, string name)
        {
            Slider s = new Slider
            {
                Minimum = min,
                Maximum = max,
                TickFrequency = tick,
                IsSnapToTickEnabled = true,
                Width = 148,
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(s, name);
            return s;
        }

        private TextBlock MakeValueTag()
        {
            TextBlock tb = new TextBlock
            {
                Width = 44,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextBody");
            return tb;
        }

        private static StackPanel MakeSliderPanel(Slider slider, TextBlock valueText)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(slider);
            sp.Children.Add(valueText);
            return sp;
        }

        private ComboBox MakeTimeCombo(int count)
        {
            ComboBox cb = new ComboBox { Width = 58, Height = 28 };
            for (int i = 0; i < count; i++)
            {
                cb.Items.Add(i.ToString("D2"));
            }
            cb.SelectionChanged += OnTimeComboChanged;
            return cb;
        }

        private StackPanel MakeTimePanel(ComboBox hourCombo, ComboBox minCombo)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(hourCombo);
            TextBlock sep = new TextBlock
            {
                Text = " : ",
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.Bold
            };
            sep.SetResourceReference(TextBlock.ForegroundProperty, "TextBody");
            sp.Children.Add(sep);
            sp.Children.Add(minCombo);
            return sp;
        }

        // ---------------- Data Binding & Updates ----------------
        public void RefreshFromSettings()
        {
            _initializing = true;

            _dayHourCombo.SelectedIndex = _settings.DayStartHour;
            _dayMinCombo.SelectedIndex = _settings.DayStartMinute;
            _nightHourCombo.SelectedIndex = _settings.NightStartHour;
            _nightMinCombo.SelectedIndex = _settings.NightStartMinute;

            _scaleSlider.Value = _settings.Scale;
            _opacitySlider.Value = _settings.Opacity;

            _showBubblesToggle.IsChecked = _settings.ShowBubbles;
            _showScrollToggle.IsChecked = _settings.ShowScrollBubbles;
            _autoPasswordToggle.IsChecked = _settings.PrivacyAutoPassword;

            _soundEnabledToggle.IsChecked = _settings.SoundEnabled;
            _soundTypingToggle.IsChecked = _settings.SoundTyping;
            _soundInteractToggle.IsChecked = _settings.SoundInteract;
            _volumeSlider.Value = _settings.SoundVolume;

            _restReminderToggle.IsChecked = _settings.RestReminderEnabled;

            _snapEdgesToggle.IsChecked = _settings.SnapToEdges;
            if (_autoDockEdgesToggle != null) _autoDockEdgesToggle.IsChecked = _settings.AutoDockToEdges;
            _lockToggle.IsChecked = _settings.IsLockedClickThrough;
            _altDragToggle.IsChecked = _settings.AltDragWhenLocked;
            _autoStartToggle.IsChecked = _settings.AutoStart;
            if (_autoUpdateToggle != null) _autoUpdateToggle.IsChecked = _settings.AutoCheckUpdates;

            UpdateSliderLabels();
            RefreshWardrobe();
            UpdateAllSelectionVisuals();
            UpdateControlsEnabledState();
            RefreshHotkeyStates();
            RefreshStats();

            _initializing = false;
        }

        private void UpdateAllSelectionVisuals()
        {
            bool isAuto = (_settings.ShiftMode == ShiftMode.Auto);
            ApplySegmentedSelection(_shiftModePills, isAuto ? 0 : 1);
            if (_autoShiftCard != null) _autoShiftCard.Visibility = isAuto ? Visibility.Visible : Visibility.Collapsed;
            if (_fixedShiftCard != null) _fixedShiftCard.Visibility = isAuto ? Visibility.Collapsed : Visibility.Visible;

            CatVariant fixedBreed = _settings.FixedCatVariant;
            if (_settings.ShiftMode == ShiftMode.ForceWhite) fixedBreed = CatVariant.White;
            else if (_settings.ShiftMode == ShiftMode.ForceBlack) fixedBreed = CatVariant.Black;

            ApplyTagCardSelection(_dayBreedCards, _settings.DayCatVariant);
            ApplyTagCardSelection(_nightBreedCards, _settings.NightCatVariant);
            ApplyTagCardSelection(_fixedBreedCards, fixedBreed);
            ApplyTagCardSelection(_kbThemeCards, _settings.KeyboardTheme);
            _soundProfiles[(int)_settings.SoundProfile].IsChecked = true;

            ApplySegmentedSelection(_bubbleFilterPills, (int)_settings.BubbleFilter);
            ApplySegmentedSelection(_fullscreenPills, (int)_settings.FullscreenBehavior);
            ApplySegmentedSelection(_privacyStylePills, (int)_settings.PrivacyMaskStyle);
            ApplySegmentedSelection(_statsOverlayPills, (int)_settings.StatsOverlayMode);

            int restIdx = 1;
            for (int i = 0; i < RestMinuteChoices.Length; i++)
            {
                if (RestMinuteChoices[i] == _settings.RestReminderMinutes)
                {
                    restIdx = i;
                    break;
                }
            }
            ApplySegmentedSelection(_restMinutePills, restIdx);
        }

        private void ApplySegmentedSelection(List<Border> pills, int selectedIndex)
        {
            for (int i = 0; i < pills.Count; i++)
            {
                bool active = (i == selectedIndex);
                TextBlock tb = pills[i].Child as TextBlock;
                if (active)
                {
                    pills[i].SetResourceReference(Border.BackgroundProperty, "Accent");
                    if (tb != null) tb.SetResourceReference(TextBlock.ForegroundProperty, "OnAccent");
                }
                else
                {
                    pills[i].Background = Brushes.Transparent;
                    if (tb != null) tb.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                }
            }
        }

        private void ApplyTagCardSelection(List<Border> cards, object selectedTag)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                bool active = cards[i].Tag != null && cards[i].Tag.Equals(selectedTag);
                cards[i].SetResourceReference(Border.BackgroundProperty, active ? "AccentTint" : "BgControl");
                cards[i].SetResourceReference(Border.BorderBrushProperty, active ? "Accent" : "BorderHairline");
            }
        }

        private void UpdateControlsEnabledState()
        {
            bool bubblesOn = _settings.ShowBubbles;
            _showScrollToggle.IsEnabled = bubblesOn && _settings.BubbleFilter == BubbleFilterMode.All;

            bool soundOn = _settings.SoundEnabled;
            _soundTypingToggle.IsEnabled = soundOn;
            _soundInteractToggle.IsEnabled = soundOn;
            _volumeSlider.IsEnabled = soundOn;
            _auditionField.IsEnabled = soundOn;

            _altDragToggle.IsEnabled = _settings.IsLockedClickThrough;
        }

        private void UpdateSliderLabels()
        {
            if (_volumeValueText != null && _volumeSlider != null)
                _volumeValueText.Text = string.Format("{0}%", (int)Math.Round(_volumeSlider.Value * 100));
            if (_scaleValueText != null && _scaleSlider != null)
                _scaleValueText.Text = string.Format("{0}%", (int)Math.Round(_scaleSlider.Value * 100));
            if (_opacityValueText != null && _opacitySlider != null)
                _opacityValueText.Text = string.Format("{0}%", (int)Math.Round(_opacitySlider.Value * 100));
        }

        private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_initializing) return;
            UpdateSliderLabels();
            _settings.Scale = _scaleSlider.Value;
            _settings.Opacity = _opacitySlider.Value;
            OnSettingMutated();
        }

        private void OnVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_initializing) return;
            UpdateSliderLabels();
            _settings.SoundVolume = _volumeSlider.Value;
            OnSettingMutated();
            TryPreviewSound();
        }

        private void OnTimeComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_initializing) return;
            _settings.DayStartHour = Math.Max(0, _dayHourCombo.SelectedIndex);
            _settings.DayStartMinute = Math.Max(0, _dayMinCombo.SelectedIndex);
            _settings.NightStartHour = Math.Max(0, _nightHourCombo.SelectedIndex);
            _settings.NightStartMinute = Math.Max(0, _nightMinCombo.SelectedIndex);
            OnSettingMutated();
        }

        private void OnToggleChanged(object sender, RoutedEventArgs e)
        {
            if (_initializing) return;
            bool wasSoundEnabled = _settings.SoundEnabled;

            _settings.ShowBubbles = _showBubblesToggle.IsChecked == true;
            _settings.ShowScrollBubbles = _showScrollToggle.IsChecked == true;
            _settings.PrivacyAutoPassword = _autoPasswordToggle.IsChecked == true;
            _settings.SoundInitialized = true;
            _settings.SoundEnabled = _soundEnabledToggle.IsChecked == true;
            _settings.SoundTyping = _soundTypingToggle.IsChecked == true;
            _settings.SoundInteract = _soundInteractToggle.IsChecked == true;
            _settings.RestReminderEnabled = _restReminderToggle.IsChecked == true;
            _settings.SnapToEdges = _snapEdgesToggle.IsChecked == true;
            if (_autoDockEdgesToggle != null) _settings.AutoDockToEdges = _autoDockEdgesToggle.IsChecked == true;
            _settings.IsLockedClickThrough = _lockToggle.IsChecked == true;
            _settings.AltDragWhenLocked = _altDragToggle.IsChecked == true;
            if (_autoUpdateToggle != null) _settings.AutoCheckUpdates = _autoUpdateToggle.IsChecked == true;

            bool autoStart = _autoStartToggle.IsChecked == true;
            if (_settings.AutoStart != autoStart)
            {
                StartupManager.SetAutoStart(autoStart);
                _settings.AutoStart = StartupManager.IsAutoStartEnabled();
                if (_settings.AutoStart != autoStart)
                {
                    RefreshFromSettings();
                    MessageBox.Show(this, "未能更改开机启动设置。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            OnSettingMutated();
            RefreshHotkeyStates();
            if (!wasSoundEnabled && _settings.SoundEnabled)
            {
                TryPreviewSound();
            }
        }

        private void OnSettingMutated()
        {
            if (_initializing) return;
            UpdateAllSelectionVisuals();
            UpdateControlsEnabledState();
            _settings.Save();
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged();
            }
        }

        private void TryPreviewSound()
        {
            if (_initializing || _onPreviewSound == null || !_settings.SoundEnabled) return;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastSoundPreviewUtc).TotalMilliseconds >= 260.0)
            {
                _lastSoundPreviewUtc = now;
                _onPreviewSound();
            }
        }
    }
}
