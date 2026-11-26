using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Interop;
using CatKeyboard.Services;
using System.Windows.Media;
using CatKeyboard.Models;

namespace CatKeyboard.UI
{
    public sealed class SettingsWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly Action _onSettingsChanged;
        private readonly Action _onPreviewHandover;
        private readonly Action _onResetPosition;
        private readonly Action _onPreviewSound;

        private ComboBox _shiftModeCombo;
        private ComboBox _dayHourCombo;
        private ComboBox _dayMinCombo;
        private ComboBox _nightHourCombo;
        private ComboBox _nightMinCombo;
        private CheckBox _showBubblesCheck;
        private CheckBox _showScrollCheck;
        private CheckBox _autoPasswordCheck;
        private ComboBox _privacyStyleCombo;
        private CheckBox _soundEnabledCheck;
        private CheckBox _soundTypingCheck;
        private CheckBox _soundInteractCheck;
        private Slider _volumeSlider;
        private TextBlock _volumeValueText;
        private Slider _scaleSlider;
        private TextBlock _scaleValueText;
        private Slider _opacitySlider;
        private TextBlock _opacityValueText;
        private CheckBox _lockCheck;
        private CheckBox _autoStartCheck;

        private TextBlock _scheduleHint;
        private readonly bool _privacyHotkeyAvailable;
        private bool _initializing = true;
        private DateTime _lastSoundPreviewUtc = DateTime.MinValue;

        public SettingsWindow(
            AppSettings settings,
            Action onSettingsChanged,
            Action onPreviewHandover,
            Action onResetPosition,
            Action onPreviewSound,
            bool privacyHotkeyAvailable = true)
        {
            _settings = settings;
            _privacyHotkeyAvailable = privacyHotkeyAvailable;
            _onSettingsChanged = onSettingsChanged;
            _onPreviewHandover = onPreviewHandover;
            _onResetPosition = onResetPosition;
            _onPreviewSound = onPreviewSound;

            Title = "猫猫敲键盘 · 设置";
            Width = 428;
            MinWidth = 350;
            MaxHeight = SystemParameters.WorkArea.Height;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            Background = new SolidColorBrush(Color.FromRgb(250, 248, 245));
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize = 13;

            BuildUi();
            RefreshFromSettings();
            SourceInitialized += delegate { UpdateWorkArea(); };
            LocationChanged += delegate { UpdateWorkArea(); };
        }

        private void UpdateWorkArea()
        {
            HwndSource source = PresentationSource.FromVisual(this) as HwndSource;
            if (source == null || source.CompositionTarget == null) return;
            var area = System.Windows.Forms.Screen.FromHandle(source.Handle).WorkingArea;
            MaxHeight = area.Height * source.CompositionTarget.TransformFromDevice.M22;
        }

        private void BuildUi()
        {
            StackPanel root = new StackPanel
            {
                Margin = new Thickness(18, 16, 18, 16)
            };

            // Section 1: Shift Schedule
            root.Children.Add(MakeSectionHeader("昼夜换岗"));

            _shiftModeCombo = new ComboBox { Width = 148, Height = 28 };
            _shiftModeCombo.Items.Add("按时间自动换岗");
            _shiftModeCombo.Items.Add("固定暹罗猫");
            _shiftModeCombo.Items.Add("固定蓝猫");
            _shiftModeCombo.SelectionChanged += OnAnySettingChanged;
            root.Children.Add(MakeRow("换岗模式", _shiftModeCombo));

            _dayHourCombo = MakeTimeCombo(24);
            _dayMinCombo = MakeTimeCombo(60);
            AutomationProperties.SetName(_dayHourCombo, "暹罗猫上岗小时");
            AutomationProperties.SetName(_dayMinCombo, "暹罗猫上岗分钟");
            StackPanel dayPanel = MakeTimePanel(_dayHourCombo, _dayMinCombo);
            root.Children.Add(MakeRow("暹罗猫上岗", dayPanel));

            _nightHourCombo = MakeTimeCombo(24);
            _nightMinCombo = MakeTimeCombo(60);
            AutomationProperties.SetName(_nightHourCombo, "蓝猫接班小时");
            AutomationProperties.SetName(_nightMinCombo, "蓝猫接班分钟");
            StackPanel nightPanel = MakeTimePanel(_nightHourCombo, _nightMinCombo);
            root.Children.Add(MakeRow("蓝猫接班", nightPanel));
            _scheduleHint = MakeHint("两个时间相同，暹罗猫将全天当班。");
            root.Children.Add(_scheduleHint);

            Button previewBtn = new Button
            {
                Content = "立即演示换岗动画",
                Height = 30,
                Margin = new Thickness(0, 4, 0, 12),
                Background = new SolidColorBrush(Color.FromRgb(255, 240, 214)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(228, 168, 72)),
                BorderThickness = new Thickness(1),
                Foreground = new SolidColorBrush(Color.FromRgb(82, 54, 24)),
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            previewBtn.Click += delegate
            {
                if (_onPreviewHandover != null) _onPreviewHandover();
            };
            root.Children.Add(previewBtn);

            // Section 2: Bubbles & Privacy
            root.Children.Add(MakeSectionHeader("气泡与隐私"));

            _showBubblesCheck = MakeCheckBox("显示键鼠气泡");
            _showScrollCheck = MakeCheckBox("显示鼠标滚轮气泡");
            _autoPasswordCheck = MakeCheckBox("密码框自动保护");
            root.Children.Add(_showBubblesCheck);
            root.Children.Add(_showScrollCheck);
            root.Children.Add(_autoPasswordCheck);

            _privacyStyleCombo = new ComboBox { Width = 148, Height = 28 };
            _privacyStyleCombo.Items.Add("脱敏显示 •••");
            _privacyStyleCombo.Items.Add("完全隐藏气泡");
            _privacyStyleCombo.SelectionChanged += OnAnySettingChanged;
            root.Children.Add(MakeRow("密码保护方式", _privacyStyleCombo));

            TextBlock hotkeyTag = new TextBlock
            {
                Text = _privacyHotkeyAvailable ? "Ctrl + Alt + P" : "快捷键不可用，请从托盘切换",
                Foreground = new SolidColorBrush(Color.FromRgb(108, 96, 128)),
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            root.Children.Add(MakeRow("一键隐私快捷键", hotkeyTag));

            // Section 3: Sound Effects
            root.Children.Add(MakeSectionHeader("音效"));

            _soundEnabledCheck = MakeCheckBox("开启音效");
            _soundTypingCheck = MakeCheckBox("键鼠敲击音效");
            _soundInteractCheck = MakeCheckBox("猫猫互动与换岗音效");
            root.Children.Add(_soundEnabledCheck);
            root.Children.Add(_soundTypingCheck);
            root.Children.Add(_soundInteractCheck);

            _volumeValueText = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _volumeSlider = new Slider { Minimum = 0.05, Maximum = 1.0, TickFrequency = 0.05, IsSnapToTickEnabled = true, Width = 140, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(_volumeSlider, "音效音量");
            _volumeSlider.ValueChanged += OnVolumeSliderChanged;
            StackPanel volumePanel = new StackPanel { Orientation = Orientation.Horizontal };
            volumePanel.Children.Add(_volumeSlider);
            volumePanel.Children.Add(_volumeValueText);
            root.Children.Add(MakeRow("音效音量", volumePanel));

            // Section 4: Appearance & System
            root.Children.Add(MakeSectionHeader("外观与窗口"));

            _scaleValueText = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _scaleSlider = new Slider { Minimum = 0.5, Maximum = 2.0, TickFrequency = 0.05, IsSnapToTickEnabled = true, Width = 140, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(_scaleSlider, "挂件尺寸");
            _scaleSlider.ValueChanged += OnSliderChanged;
            StackPanel scalePanel = new StackPanel { Orientation = Orientation.Horizontal };
            scalePanel.Children.Add(_scaleSlider);
            scalePanel.Children.Add(_scaleValueText);
            root.Children.Add(MakeRow("挂件尺寸", scalePanel));

            _opacityValueText = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _opacitySlider = new Slider { Minimum = 0.3, Maximum = 1.0, TickFrequency = 0.05, IsSnapToTickEnabled = true, Width = 140, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(_opacitySlider, "不透明度");
            _opacitySlider.ValueChanged += OnSliderChanged;
            StackPanel opacityPanel = new StackPanel { Orientation = Orientation.Horizontal };
            opacityPanel.Children.Add(_opacitySlider);
            opacityPanel.Children.Add(_opacityValueText);
            root.Children.Add(MakeRow("不透明度", opacityPanel));

            _lockCheck = MakeCheckBox("锁定位置并开启鼠标穿透");
            _autoStartCheck = MakeCheckBox("开机自动启动");
            root.Children.Add(_lockCheck);
            root.Children.Add(MakeHint("锁定后，可从系统托盘右键菜单解锁。"));
            root.Children.Add(_autoStartCheck);

            // Footer buttons
            DockPanel footer = new DockPanel { LastChildFill = false, Margin = new Thickness(18, 10, 18, 12) };
            Button resetBtn = new Button
            {
                Content = "重置位置",
                Width = 96,
                Height = 30,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(200, 194, 190)),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            resetBtn.Click += delegate
            {
                if (_onResetPosition != null) _onResetPosition();
            };
            DockPanel.SetDock(resetBtn, Dock.Left);

            Button closeBtn = new Button
            {
                Content = "完成",
                IsCancel = true,
                Width = 88,
                Height = 30,
                Background = new SolidColorBrush(Color.FromRgb(58, 50, 56)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            closeBtn.Click += delegate { Close(); };
            DockPanel.SetDock(closeBtn, Dock.Right);

            footer.Children.Add(resetBtn);
            footer.Children.Add(closeBtn);
            DockPanel layout = new DockPanel();
            Border footerBar = new Border
            {
                Child = footer,
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromRgb(222, 217, 211))
            };
            DockPanel.SetDock(footerBar, Dock.Bottom);
            layout.Children.Add(footerBar);
            layout.Children.Add(new ScrollViewer
            {
                Content = root,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false
            });
            Content = layout;
        }

        private static TextBlock MakeHint(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(95, 84, 81)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
        }

        private TextBlock MakeSectionHeader(string title)
        {
            return new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(68, 56, 62)),
                Margin = new Thickness(0, 8, 0, 6)
            };
        }

        private DockPanel MakeRow(string label, UIElement control)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 3, 0, 5) };
            TextBlock tb = new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(76, 68, 74))
            };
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

        private CheckBox MakeCheckBox(string text)
        {
            CheckBox cb = new CheckBox
            {
                Content = text,
                Margin = new Thickness(0, 4, 0, 4),
                Foreground = new SolidColorBrush(Color.FromRgb(64, 56, 62))
            };
            cb.Checked += OnAnySettingChanged;
            cb.Unchecked += OnAnySettingChanged;
            return cb;
        }

        private ComboBox MakeTimeCombo(int count)
        {
            ComboBox cb = new ComboBox { Width = 58, Height = 26 };
            for (int i = 0; i < count; i++)
            {
                cb.Items.Add(i.ToString("D2"));
            }
            cb.SelectionChanged += OnAnySettingChanged;
            return cb;
        }

        private static StackPanel MakeTimePanel(ComboBox hourCombo, ComboBox minCombo)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(hourCombo);
            sp.Children.Add(new TextBlock
            {
                Text = " : ",
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.Bold
            });
            sp.Children.Add(minCombo);
            return sp;
        }

        public void RefreshFromSettings()
        {
            _initializing = true;
            _shiftModeCombo.SelectedIndex = (int)_settings.ShiftMode;
            _dayHourCombo.SelectedIndex = _settings.DayStartHour;
            _dayMinCombo.SelectedIndex = _settings.DayStartMinute;
            _nightHourCombo.SelectedIndex = _settings.NightStartHour;
            _nightMinCombo.SelectedIndex = _settings.NightStartMinute;

            _showBubblesCheck.IsChecked = _settings.ShowBubbles;
            _showScrollCheck.IsChecked = _settings.ShowScrollBubbles;
            _autoPasswordCheck.IsChecked = _settings.PrivacyAutoPassword;
            _privacyStyleCombo.SelectedIndex = (int)_settings.PrivacyMaskStyle;

            _soundEnabledCheck.IsChecked = _settings.SoundEnabled;
            _soundTypingCheck.IsChecked = _settings.SoundTyping;
            _soundInteractCheck.IsChecked = _settings.SoundInteract;
            _volumeSlider.Value = _settings.SoundVolume;
            _scaleSlider.Value = _settings.Scale;
            _opacitySlider.Value = _settings.Opacity;
            UpdateSliderLabels();

            _lockCheck.IsChecked = _settings.IsLockedClickThrough;
            _autoStartCheck.IsChecked = _settings.AutoStart;
            UpdateControlsState();
            _initializing = false;
        }

        private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateSliderLabels();
            ApplyChanges();
        }

        private void OnVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateSliderLabels();
            ApplyChanges();
            TryPreviewSound();
        }

        private void OnAnySettingChanged(object sender, RoutedEventArgs e)
        {
            if (_initializing) return;
            bool wasSoundEnabled = _settings.SoundEnabled;
            UpdateControlsState();
            ApplyChanges();
            if (!_initializing && !wasSoundEnabled && _settings.SoundEnabled)
            {
                TryPreviewSound();
            }
        }

        private void UpdateControlsState()
        {
            bool auto = _shiftModeCombo.SelectedIndex == (int)ShiftMode.Auto;
            _dayHourCombo.IsEnabled = _dayMinCombo.IsEnabled = auto;
            _nightHourCombo.IsEnabled = _nightMinCombo.IsEnabled = auto;
            bool sameTime = _dayHourCombo.SelectedIndex == _nightHourCombo.SelectedIndex &&
                _dayMinCombo.SelectedIndex == _nightMinCombo.SelectedIndex;
            _scheduleHint.Visibility = auto && sameTime ? Visibility.Visible : Visibility.Collapsed;
            _showScrollCheck.IsEnabled = _showBubblesCheck.IsChecked == true;
            _privacyStyleCombo.IsEnabled = _autoPasswordCheck.IsChecked == true && _showBubblesCheck.IsChecked == true;
            bool on = (_soundEnabledCheck != null && _soundEnabledCheck.IsChecked == true);
            if (_soundTypingCheck != null) _soundTypingCheck.IsEnabled = on;
            if (_soundInteractCheck != null) _soundInteractCheck.IsEnabled = on;
            if (_volumeSlider != null) _volumeSlider.IsEnabled = on;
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

        private void UpdateSliderLabels()
        {
            if (_volumeValueText != null && _volumeSlider != null)
            {
                _volumeValueText.Text = string.Format("{0}%", (int)Math.Round(_volumeSlider.Value * 100));
            }
            if (_scaleValueText != null)
            {
                _scaleValueText.Text = string.Format("{0}%", (int)Math.Round(_scaleSlider.Value * 100));
            }
            if (_opacityValueText != null)
            {
                _opacityValueText.Text = string.Format("{0}%", (int)Math.Round(_opacitySlider.Value * 100));
            }
        }

        private void ApplyChanges()
        {
            if (_initializing) return;

            _settings.ShiftMode = (ShiftMode)Math.Max(0, _shiftModeCombo.SelectedIndex);
            _settings.DayStartHour = Math.Max(0, _dayHourCombo.SelectedIndex);
            _settings.DayStartMinute = Math.Max(0, _dayMinCombo.SelectedIndex);
            _settings.NightStartHour = Math.Max(0, _nightHourCombo.SelectedIndex);
            _settings.NightStartMinute = Math.Max(0, _nightMinCombo.SelectedIndex);

            _settings.ShowBubbles = _showBubblesCheck.IsChecked == true;
            _settings.ShowScrollBubbles = _showScrollCheck.IsChecked == true;
            _settings.PrivacyAutoPassword = _autoPasswordCheck.IsChecked == true;
            _settings.PrivacyMaskStyle = (PrivacyMaskStyle)Math.Max(0, _privacyStyleCombo.SelectedIndex);

            _settings.SoundInitialized = true;
            _settings.SoundEnabled = _soundEnabledCheck.IsChecked == true;
            _settings.SoundTyping = _soundTypingCheck.IsChecked == true;
            _settings.SoundInteract = _soundInteractCheck.IsChecked == true;
            _settings.SoundVolume = _volumeSlider.Value;

            _settings.Scale = _scaleSlider.Value;
            _settings.Opacity = _opacitySlider.Value;
            _settings.IsLockedClickThrough = _lockCheck.IsChecked == true;
            bool autoStart = _autoStartCheck.IsChecked == true;
            if (_settings.AutoStart != autoStart)
            {
                StartupManager.SetAutoStart(autoStart);
                _settings.AutoStart = StartupManager.IsAutoStartEnabled();
                if (_settings.AutoStart != autoStart)
                {
                    RefreshFromSettings();
                    MessageBox.Show(this, "未能更改开机启动设置。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            _settings.Save();
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged();
            }
        }
    }
}
