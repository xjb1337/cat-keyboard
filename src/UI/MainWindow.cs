using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using CatKeyboard.Models;
using CatKeyboard.Services;
using CatKeyboard.Visuals;
using WinForms = System.Windows.Forms;

namespace CatKeyboard.UI
{
    public sealed class MainWindow : Window
    {
        private const int PrivacyHotkeyId = 9001;
        private const int LockHotkeyId = 9002;
        private const uint VkP = 0x50;
        private const uint VkL = 0x4C;
        private const double EdgeSnapThreshold = 18.0;

        private readonly AppSettings _settings;
        private readonly TypingStatsTracker _statsTracker;
        private readonly GlobalInputHook _inputHook;
        private readonly PrivacyGuard _privacyGuard;
        private readonly SoundEngine _soundEngine;
        private readonly CatCanvasRenderer _renderer;
        private readonly Viewbox _viewbox;
        private readonly DispatcherTimer _shiftTimer;

        private WinForms.NotifyIcon _trayIcon;
        private System.Drawing.Icon _currentTrayDrawingIcon;
        private HwndSource _hwndSource;
        private SettingsWindow _settingsWindow;

        private long _lastFrameTick;
        private long _lastStatsTick;
        private readonly HashSet<int> _pressedKeys = new HashSet<int>();
        private int _pendingSoloModifierVk;
        private bool _isCursorOnCatInteractive;
        private bool _isExiting;
        private bool _privacyHotkeyAvailable;
        private bool _lockHotkeyAvailable;
        private bool _isAltTempUnlocked;
        private bool _isDraggingWindow;
        private bool _isFullscreenSuppressed;
        private int _lastTooltipKeys = -1;
        private UpdateReleaseInfo _latestUpdate;
        private DispatcherTimer _startupUpdateTimer;

        private bool KeyboardProtected()
        {
            return _privacyGuard.IsManualPrivacy || (_settings.PrivacyAutoPassword && _privacyGuard.IsPasswordFocused);
        }

        private string PrivacyMenuLabel
        {
            get { return _privacyHotkeyAvailable ? "隐私模式 (Ctrl+Alt+P)" : "隐私模式"; }
        }

        private string LockMenuLabel
        {
            get { return _lockHotkeyAvailable ? "锁定穿透 (Ctrl+Alt+L)" : "锁定位置与鼠标穿透"; }
        }

        public MainWindow()
        {
            _settings = AppSettings.Load();
            _settings.AutoStart = StartupManager.IsAutoStartEnabled();
            _statsTracker = new TypingStatsTracker();
            _statsTracker.RestReminderTriggered += OnRestReminderTriggered;

            Title = "猫猫敲键盘";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Manual;

            _renderer = new CatCanvasRenderer();
            _viewbox = new Viewbox
            {
                Stretch = Stretch.Uniform,
                Child = _renderer
            };
            Content = _viewbox;

            CatVariant initialVariant = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            _renderer.SetInitialVariant(initialVariant);

            ApplyWindowAppearance();
            RestoreOrDefaultPosition();

            MouseLeftButtonDown += OnWindowMouseLeftButtonDown;
            MouseRightButtonUp += OnWindowMouseRightButtonUp;

            _privacyGuard = new PrivacyGuard();
            _privacyGuard.IsManualPrivacy = _settings.ManualPrivacy;
            _inputHook = new GlobalInputHook(KeyboardProtected);
            _soundEngine = new SoundEngine();
            _soundEngine.Volume = _settings.SoundVolume;
            _soundEngine.SoundProfile = _settings.SoundProfile;
            _soundEngine.Enabled = _settings.SoundEnabled;
            _renderer.SoundRequested += OnRendererSoundRequested;
            _renderer.MeowRequested += OnRendererMeowRequested;
            _renderer.PetInteractionOccurred += OnRendererPetInteraction;

            _shiftTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.0)
            };
            _shiftTimer.Tick += OnShiftTimerTick;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;
            if (Application.Current != null)
            {
                Application.Current.SessionEnding += OnSessionEnding;
            }
        }

        private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            try
            {
                SaveWindowPosition();
                _settings.Save();
                _statsTracker.Flush();
            }
            catch
            {
            }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }

            ApplyExtendedWindowStyles(hwnd);
            if (_settings.WindowLeft.HasValue && _settings.WindowTop.HasValue)
            {
                Left = _settings.WindowLeft.Value;
                Top = _settings.WindowTop.Value;
                ClampPositionToScreen();
            }

            _privacyHotkeyAvailable = NativeMethods.RegisterHotKey(
                hwnd,
                PrivacyHotkeyId,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                VkP);

            _lockHotkeyAvailable = NativeMethods.RegisterHotKey(
                hwnd,
                LockHotkeyId,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                VkL);
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            InitTrayIcon();
            _privacyGuard.Start();
            _inputHook.Start();
            _shiftTimer.Start();

            _lastFrameTick = Stopwatch.GetTimestamp();
            _lastStatsTick = _lastFrameTick;
            CompositionTarget.Rendering += OnCompositionRendering;

            string icon = CatCatalog.IsDarkMood(_renderer.CurrentVariant) ? "☾ " : "☀ ";
            _renderer.ShowBubble(icon + CatCatalog.GetShortName(_renderer.CurrentVariant) + "就位!", BubbleKind.Shift, false);

            if (_settings.AutoCheckUpdates)
            {
                _startupUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.0) };
                _startupUpdateTimer.Tick += delegate
                {
                    if (_startupUpdateTimer != null)
                    {
                        _startupUpdateTimer.Stop();
                        _startupUpdateTimer = null;
                    }
                    RunBackgroundUpdateCheck();
                };
                _startupUpdateTimer.Start();
            }
        }

        private void RunBackgroundUpdateCheck()
        {
            UpdateService.CheckForUpdatesAsync(delegate(UpdateReleaseInfo info)
            {
                if (info == null || !string.IsNullOrEmpty(info.ErrorMessage)) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isExiting) return;
                    _latestUpdate = info;
                    if (_settingsWindow != null && _settingsWindow.IsLoaded)
                    {
                        _settingsWindow.SetUpdateReleaseInfo(info);
                    }
                    if (info.HasUpdate)
                    {
                        RefreshTrayMenu(false);
                        if (!string.Equals(_settings.SkippedUpdateVersion, info.Version, StringComparison.OrdinalIgnoreCase))
                        {
                            _renderer.ShowBubble("✨ 发现新版本 v" + info.Version + "，设置页可更新", BubbleKind.Reminder, false);
                        }
                    }
                }));
            });
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExiting)
            {
                e.Cancel = true;
                return;
            }

            CompositionTarget.Rendering -= OnCompositionRendering;
            _shiftTimer.Stop();
            if (_startupUpdateTimer != null)
            {
                _startupUpdateTimer.Stop();
                _startupUpdateTimer = null;
            }
            if (Application.Current != null)
            {
                Application.Current.SessionEnding -= OnSessionEnding;
            }

            if (_hwndSource != null)
            {
                NativeMethods.UnregisterHotKey(_hwndSource.Handle, PrivacyHotkeyId);
                NativeMethods.UnregisterHotKey(_hwndSource.Handle, LockHotkeyId);
                _hwndSource.RemoveHook(WndProc);
            }

            _inputHook.Dispose();
            _privacyGuard.Dispose();
            _soundEngine.Dispose();
            _statsTracker.Flush();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_currentTrayDrawingIcon != null)
            {
                _currentTrayDrawingIcon.Dispose();
                _currentTrayDrawingIcon = null;
            }

            SaveWindowPosition();
            _settings.Save();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == PrivacyHotkeyId)
                {
                    ToggleManualPrivacy();
                    handled = true;
                }
                else if (id == LockHotkeyId)
                {
                    ToggleLockClickThrough();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void OnCompositionRendering(object sender, EventArgs e)
        {
            long nowTick = Stopwatch.GetTimestamp();
            double dt = (double)(nowTick - _lastFrameTick) / Stopwatch.Frequency;
            _lastFrameTick = nowTick;

            UpdatePrivacyFeedback(KeyboardProtected());
            UpdateCursorHoverAndAltUnlock();

            double normX, normY;
            long moveTick;
            if (_inputHook.ConsumeMousePosition(out normX, out normY, out moveTick))
            {
                if (!_isCursorOnCatInteractive)
                {
                    _renderer.OnMouseMove(normX, normY);
                }
            }

            InputEvent ev;
            while (_inputHook.TryDequeue(out ev))
            {
                // A delayed frame can contain inputs separated by a full idle session.
                AdvanceStatsTo(Math.Min(ev.TimestampTicks, nowTick));
                HandleInputEvent(ev);
            }

            AdvanceStatsTo(nowTick);
            _renderer.TodayKeystrokes = _statsTracker.Today.KeyPresses;
            _renderer.CurrentWpm = _statsTracker.CurrentWpm;

            UpdatePrivacyFeedback(KeyboardProtected());
            _renderer.Update(dt);
        }

        private void AdvanceStatsTo(long tick)
        {
            if (tick <= _lastStatsTick) return;
            double elapsed = (double)(tick - _lastStatsTick) / Stopwatch.Frequency;
            _lastStatsTick = tick;
            _statsTracker.Update(elapsed, _settings.RestReminderEnabled && !_isFullscreenSuppressed,
                _settings.RestReminderMinutes);
        }

        private void UpdateCursorHoverAndAltUnlock()
        {
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt))
            {
                _isCursorOnCatInteractive = false;
                SetAltTempUnlock(false);
                return;
            }

            bool insideBounds = false;
            try
            {
                if (Visibility == Visibility.Visible && PresentationSource.FromVisual(_renderer) != null)
                {
                    Point localPt = _renderer.PointFromScreen(new Point(pt.x, pt.y));
                    insideBounds = localPt.X >= 0 && localPt.X <= CatCanvasRenderer.LogicalWidth &&
                                   localPt.Y >= 80 && localPt.Y <= CatCanvasRenderer.LogicalHeight;
                    _renderer.UpdateCursorPosition(localPt, _settings.ShowBubbles && !_privacyGuard.IsManualPrivacy);
                    _isCursorOnCatInteractive = _renderer.IsPointOnCatInteractiveArea(localPt);
                }
                else
                {
                    _isCursorOnCatInteractive = false;
                }
            }
            catch
            {
                _isCursorOnCatInteractive = false;
            }

            if (_settings.IsLockedClickThrough && _settings.AltDragWhenLocked)
            {
                bool altDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
                bool shouldTempUnlock = _isDraggingWindow || (altDown && insideBounds);
                SetAltTempUnlock(shouldTempUnlock);
            }
            else if (_isAltTempUnlocked)
            {
                SetAltTempUnlock(false);
            }
        }

        private void SetAltTempUnlock(bool active)
        {
            if (_isAltTempUnlocked == active) return;
            _isAltTempUnlocked = active;
            _renderer.IsAltTempUnlockActive = active;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                ApplyExtendedWindowStyles(hwnd);
            }
        }

        private void UpdatePrivacyFeedback(bool protect)
        {
            if (protect && !_renderer.IsPrivacyActive)
            {
                _pendingSoloModifierVk = 0;
                _pressedKeys.Clear();
            }
            _renderer.IsPrivacyActive = protect;
        }

        private void HandleInputEvent(InputEvent ev)
        {
            if (ev.Kind == InputEventKind.KeyDown || ev.Kind == InputEventKind.KeyUp)
            {
                bool protect = ev.ProtectedKey || KeyboardProtected();
                UpdatePrivacyFeedback(protect);
                if (protect)
                {
                    if (ev.Kind == InputEventKind.KeyDown)
                    {
                        _statsTracker.RecordKeyPress();
                        _renderer.TapWithoutKeyPosition();
                        if (_settings.ShowBubbles && !_privacyGuard.IsManualPrivacy &&
                            _settings.PrivacyAutoPassword && _privacyGuard.IsPasswordFocused &&
                            _settings.PrivacyMaskStyle == PrivacyMaskStyle.MaskDots)
                        {
                            _renderer.ShowBubble("•••", BubbleKind.MaskedInput, true);
                        }
                    }
                    return;
                }
            }

            switch (ev.Kind)
            {
                case InputEventKind.KeyDown:
                {
                    int physicalKey = ev.PhysicalKey;
                    bool isAutoRepeat = !_pressedKeys.Add(physicalKey);
                    if (!isAutoRepeat)
                    {
                        _statsTracker.RecordKeyPress();
                    }
                    _renderer.OnKeyDown(ev.VkCode);

                    bool auditioning = _settingsWindow != null && _settingsWindow.IsAuditioning;
                    if (!_isFullscreenSuppressed && _settings.SoundEnabled && (_settings.SoundTyping || auditioning) &&
                        (!isAutoRepeat || ev.VkCode == 0x08 || ev.VkCode == 0x2E || ev.VkCode == 0x20))
                    {
                        _soundEngine.PlayKey(physicalKey);
                    }

                    if (KeyFormatter.IsModifier(ev.VkCode))
                    {
                        if (!isAutoRepeat)
                        {
                            _pendingSoloModifierVk = ev.VkCode;
                        }
                    }
                    else
                    {
                        _pendingSoloModifierVk = 0;
                        bool allowRepeatBubble = (ev.VkCode == 0x08 || ev.VkCode == 0x2E ||
                            (ev.VkCode >= 0x25 && ev.VkCode <= 0x28));
                        if (!isAutoRepeat || allowRepeatBubble)
                        {
                            EmitKeyboardBubble(ev);
                        }
                    }
                    break;
                }
                case InputEventKind.KeyUp:
                {
                    _pressedKeys.Remove(ev.PhysicalKey);
                    _renderer.OnKeyUp(ev.VkCode);

                    if (_pendingSoloModifierVk == ev.VkCode)
                    {
                        _pendingSoloModifierVk = 0;
                        EmitKeyboardBubble(ev);
                    }
                    break;
                }
                case InputEventKind.MouseDown:
                {
                    if (!_settings.IsLockedClickThrough && ev.MouseButton == MouseButtonKind.Left && _isCursorOnCatInteractive)
                    {
                        break;
                    }
                    _statsTracker.RecordMouseClick();
                    _renderer.OnMouseButtonDown(ev.MouseButton);
                    if (!_isFullscreenSuppressed && _settings.SoundEnabled && _settings.SoundTyping)
                    {
                        _soundEngine.Play(ev.MouseButton == MouseButtonKind.Right
                            ? CatSoundEffect.MouseClickRight
                            : CatSoundEffect.MouseClickLeft);
                    }
                    EmitMouseButtonBubble(ev.MouseButton);
                    break;
                }
                case InputEventKind.MouseUp:
                {
                    _renderer.OnMouseButtonUp(ev.MouseButton);
                    break;
                }
                case InputEventKind.MouseWheel:
                {
                    _renderer.OnMouseWheel(ev.WheelDelta);
                    if (_renderer.IsSleeping) break;
                    if (!_isFullscreenSuppressed && _settings.SoundEnabled && _settings.SoundTyping)
                    {
                        _soundEngine.Play(CatSoundEffect.MouseScroll);
                    }
                    if (_settings.ShowBubbles && _settings.BubbleFilter == BubbleFilterMode.All &&
                        _settings.ShowScrollBubbles && !_privacyGuard.IsManualPrivacy)
                    {
                        string label = ev.WheelDelta > 0 ? "滚轮 ↑" : "滚轮 ↓";
                        _renderer.ShowBubble(label, BubbleKind.Mouse, true);
                    }
                    break;
                }
            }
        }

        private void EmitKeyboardBubble(InputEvent ev)
        {
            if (!_settings.ShowBubbles || _privacyGuard.IsManualPrivacy)
            {
                return;
            }
            if (_settings.BubbleFilter == BubbleFilterMode.ShortcutsOnly)
            {
                if (KeyFormatter.IsModifier(ev.VkCode) || (!ev.Ctrl && !ev.Alt && !ev.Win))
                {
                    return;
                }
            }

            string label = KeyFormatter.FormatKey(ev.VkCode, ev.Ctrl, ev.Alt, ev.Shift, ev.Win);
            if (!string.IsNullOrEmpty(label))
            {
                _renderer.ShowBubble(label, BubbleKind.Keyboard, true);
            }
        }

        private void EmitMouseButtonBubble(MouseButtonKind button)
        {
            if (!_settings.ShowBubbles || _settings.BubbleFilter == BubbleFilterMode.ShortcutsOnly || _privacyGuard.IsManualPrivacy)
            {
                return;
            }

            string label = string.Empty;
            switch (button)
            {
                case MouseButtonKind.Left: label = "左键"; break;
                case MouseButtonKind.Right: label = "右键"; break;
                case MouseButtonKind.Middle: label = "中键"; break;
                case MouseButtonKind.X1: label = "侧键4"; break;
                case MouseButtonKind.X2: label = "侧键5"; break;
            }
            if (!string.IsNullOrEmpty(label))
            {
                _renderer.ShowBubble(label, BubbleKind.Mouse, true);
            }
        }

        private void OnShiftTimerTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            CatVariant desired = ShiftScheduler.ResolveVariant(_settings, now);
            _renderer.IsDayAmbient = (_settings.ShiftMode == ShiftMode.Auto)
                ? ShiftScheduler.IsDayWindow(_settings, now)
                : !CatCatalog.IsDarkMood(desired);

            if (desired != _renderer.CurrentVariant)
            {
                _renderer.StartShiftHandover(desired, false);
                UpdateTrayIconForVariant(desired);
                if (_settingsWindow != null) _settingsWindow.SyncActiveCat(desired);
            }

            UpdateFullscreenSuppression();
            UpdateTrayTooltipText();
        }

        private void UpdateFullscreenSuppression()
        {
            if (_settings.FullscreenBehavior == FullscreenBehavior.DoNothing)
            {
                ApplyFullscreenSuppressionState(false);
                return;
            }
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            bool isFs = FullscreenWatcher.IsFullscreenAppOnMonitor(hwnd);
            ApplyFullscreenSuppressionState(isFs);
        }

        private void ApplyFullscreenSuppressionState(bool suppressed)
        {
            bool shouldHide = suppressed && _settings.FullscreenBehavior == FullscreenBehavior.HideAndMute;
            Visibility desiredVis = shouldHide ? Visibility.Hidden : Visibility.Visible;
            if (Visibility != desiredVis)
            {
                Visibility = desiredVis;
            }

            if (_isFullscreenSuppressed != suppressed)
            {
                _isFullscreenSuppressed = suppressed;
                if (_soundEngine != null)
                {
                    _soundEngine.Enabled = _settings.SoundEnabled && !suppressed;
                }
            }
        }

        private void OnRestReminderTriggered(int minutes)
        {
            if (_isFullscreenSuppressed) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _renderer.TriggerRestReminder(minutes);
            }));
        }

        private void OnWindowMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_settings.IsLockedClickThrough && !_isAltTempUnlocked) return;

            Point clickPt = e.GetPosition(_renderer);

            // Check hover mini-toolbar buttons FIRST so clicking them never initiates DragMove
            WidgetToolbarAction toolbarAction = _renderer.HitTestToolbar(clickPt);
            if (toolbarAction != WidgetToolbarAction.None)
            {
                e.Handled = true;
                ExecuteToolbarAction(toolbarAction);
                return;
            }

            double startLeft = Left;
            double startTop = Top;
            _isDraggingWindow = true;
            try
            {
                DragMove();
            }
            catch
            {
            }
            finally
            {
                _isDraggingWindow = false;
            }

            bool didDrag = (Math.Abs(Left - startLeft) > 2.0 || Math.Abs(Top - startTop) > 2.0);
            if (didDrag)
            {
                if (_settings.SnapToEdges)
                {
                    SnapPositionToMonitorEdges();
                }
                ClampPositionToScreen();
                SaveWindowPosition();
            }
            else
            {
                if (_statsTracker.IsReminderPending)
                {
                    _statsTracker.AcknowledgeRestReminder();
                }
                _renderer.OnCatClick(clickPt);
            }
        }

        private void ExecuteToolbarAction(WidgetToolbarAction action)
        {
            switch (action)
            {
                case WidgetToolbarAction.NextCat:
                    CycleNextCat();
                    break;
                case WidgetToolbarAction.ToggleSound:
                    ToggleSoundEnabled();
                    break;
                case WidgetToolbarAction.TogglePrivacy:
                    ToggleManualPrivacy();
                    break;
                case WidgetToolbarAction.ToggleLock:
                    ToggleLockClickThrough();
                    break;
                case WidgetToolbarAction.OpenSettings:
                    OpenSettingsWindow();
                    break;
            }
        }

        private void CycleNextCat()
        {
            CatVariant next = CatCatalog.NextBreed(_renderer.CurrentVariant);
            _settings.ShiftMode = ShiftMode.Fixed;
            _settings.FixedCatVariant = next;
            _settings.Save();
            ApplyWindowAppearance();
            RefreshTrayMenu();
        }

        private void OnWindowMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_settings.IsLockedClickThrough && !_isAltTempUnlocked) return;
            ContextMenu menu = BuildWpfContextMenu();
            menu.PlacementTarget = this;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void ApplyWindowAppearance()
        {
            _renderer.UseCompactLegends = _settings.Scale < 0.8;
            _renderer.KeyboardTheme = _settings.KeyboardTheme;
            _renderer.OutfitForVariant = _settings.GetOutfit;
            _renderer.StatsOverlayMode = _settings.StatsOverlayMode;
            _renderer.IsSoundEnabled = _settings.SoundEnabled;
            _renderer.IsLockedClickThrough = _settings.IsLockedClickThrough;

            Width = CatCanvasRenderer.LogicalWidth * _settings.Scale;
            Height = CatCanvasRenderer.LogicalHeight * _settings.Scale;
            Opacity = _settings.Opacity;

            if (!_settings.IsLockedClickThrough || !_settings.AltDragWhenLocked)
            {
                _isAltTempUnlocked = false;
                _renderer.IsAltTempUnlockActive = false;
            }

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                ApplyExtendedWindowStyles(hwnd);
            }

            if (_soundEngine != null)
            {
                _soundEngine.Volume = _settings.SoundVolume;
                _soundEngine.SoundProfile = _settings.SoundProfile;
                _soundEngine.Enabled = _settings.SoundEnabled && !_isFullscreenSuppressed;
            }

            DateTime now = DateTime.Now;
            CatVariant desired = ShiftScheduler.ResolveVariant(_settings, now);
            _renderer.IsDayAmbient = (_settings.ShiftMode == ShiftMode.Auto)
                ? ShiftScheduler.IsDayWindow(_settings, now)
                : !CatCatalog.IsDarkMood(desired);

            if (desired != _renderer.CurrentVariant)
            {
                _renderer.StartShiftHandover(desired, false);
                UpdateTrayIconForVariant(desired);
            }
            if (_settingsWindow != null)
            {
                _settingsWindow.SyncActiveCat(desired);
            }
            UpdateFullscreenSuppression();
            _renderer.InvalidateVisual();
        }

        private void ApplyExtendedWindowStyles(IntPtr hwnd)
        {
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW;

            bool clickThrough = _settings.IsLockedClickThrough && !_isAltTempUnlocked;
            if (clickThrough)
            {
                exStyle |= NativeMethods.WS_EX_TRANSPARENT;
            }
            else
            {
                exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
            }

            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        private void RestoreOrDefaultPosition()
        {
            if (_settings.WindowLeft.HasValue && _settings.WindowTop.HasValue)
            {
                Left = _settings.WindowLeft.Value;
                Top = _settings.WindowTop.Value;
                ClampPositionToScreen();
            }
            else
            {
                ResetPositionToBottomRight();
            }
        }

        private void ResetPositionToBottomRight()
        {
            Rect work = SystemParameters.WorkArea;
            Left = work.Right - Width - 24.0;
            Top = work.Bottom - Height - 12.0;
            SaveWindowPosition();
            _settings.Save();
        }

        private void SnapPositionToMonitorEdges()
        {
            try
            {
                HwndSource source = PresentationSource.FromVisual(this) as HwndSource;
                if (source == null || source.CompositionTarget == null) return;
                Matrix toDevice = source.CompositionTarget.TransformToDevice;
                Matrix fromDevice = source.CompositionTarget.TransformFromDevice;

                Point centerDev = toDevice.Transform(new Point(Left + Width * 0.5, Top + Height * 0.5));
                WinForms.Screen screen = WinForms.Screen.FromPoint(new System.Drawing.Point((int)centerDev.X, (int)centerDev.Y));
                System.Drawing.Rectangle wa = screen.WorkingArea;

                Point waTopLeft = fromDevice.Transform(new Point(wa.Left, wa.Top));
                Point waBotRight = fromDevice.Transform(new Point(wa.Right, wa.Bottom));

                if (Math.Abs(Left - waTopLeft.X) <= EdgeSnapThreshold) Left = waTopLeft.X;
                else if (Math.Abs((Left + Width) - waBotRight.X) <= EdgeSnapThreshold) Left = waBotRight.X - Width;

                if (Math.Abs(Top - waTopLeft.Y) <= EdgeSnapThreshold) Top = waTopLeft.Y;
                else if (Math.Abs((Top + Height) - waBotRight.Y) <= EdgeSnapThreshold) Top = waBotRight.Y - Height;
            }
            catch
            {
            }
        }

        private void ClampPositionToScreen()
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;

            if (Left < vLeft - Width * 0.5) Left = vLeft;
            if (Left > vRight - Width * 0.5) Left = vRight - Width;
            if (Top < vTop - Height * 0.3) Top = vTop;
            if (Top > vBottom - Height * 0.5) Top = vBottom - Height;
        }

        private void SaveWindowPosition()
        {
            if (_settings.WindowLeft.HasValue && _settings.WindowTop.HasValue &&
                Math.Abs(_settings.WindowLeft.Value - Left) <= 0.1 &&
                Math.Abs(_settings.WindowTop.Value - Top) <= 0.1)
            {
                return;
            }
            _settings.WindowLeft = Left;
            _settings.WindowTop = Top;
            _settings.Save();
        }

        private void ToggleManualPrivacy()
        {
            _privacyGuard.IsManualPrivacy = !_privacyGuard.IsManualPrivacy;
            _settings.ManualPrivacy = _privacyGuard.IsManualPrivacy;
            _settings.Save();
            UpdatePrivacyFeedback(KeyboardProtected());
            if (_privacyGuard.IsManualPrivacy)
            {
                _renderer.ClearInputBubbles();
                _renderer.ShowBubble("隐私模式已开启", BubbleKind.Privacy, false);
            }
            else
            {
                _renderer.ShowBubble("手动隐私已关闭", BubbleKind.Privacy, false);
            }
            RefreshTrayMenu();
        }

        private void ToggleLockClickThrough()
        {
            _settings.IsLockedClickThrough = !_settings.IsLockedClickThrough;
            _settings.Save();
            ApplyWindowAppearance();
            _renderer.ShowBubble(
                _settings.IsLockedClickThrough ? "已锁定鼠标穿透" : "已解锁位置",
                BubbleKind.Privacy,
                false);
            RefreshTrayMenu();
        }

        private void PreviewHandoverAnimation()
        {
            CatVariant scheduled = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            CatVariant other = (_settings.ShiftMode == ShiftMode.Auto)
                ? (scheduled == _settings.DayCatVariant ? _settings.NightCatVariant : _settings.DayCatVariant)
                : CatCatalog.NextBreed(scheduled);
            if (other == scheduled) other = CatCatalog.NextBreed(scheduled);
            _renderer.SetInitialVariant(other);
            _renderer.StartShiftHandover(scheduled, true);
        }

        private void OpenSettingsWindow()
        {
            OpenSettingsWindow(-1, false);
        }

        private void OpenSettingsForUpdate()
        {
            OpenSettingsWindow(5, true);
        }

        private void OpenSettingsWindow(int initialTabIndex, bool triggerUpdateCheck)
        {
            if (_settingsWindow != null && _settingsWindow.IsLoaded)
            {
                _settingsWindow.SyncActiveCat(_renderer.CurrentVariant);
                _settingsWindow.RefreshStats();
                if (_latestUpdate != null) _settingsWindow.SetUpdateReleaseInfo(_latestUpdate);
                if (triggerUpdateCheck) _settingsWindow.OpenUpdateTabAndCheck();
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(
                _settings,
                _statsTracker,
                _renderer.CurrentVariant,
                delegate
                {
                    ApplyWindowAppearance();
                    if (!_settings.ShowBubbles) _renderer.ClearInputBubbles();
                    RefreshTrayMenu(false);
                },
                PreviewHandoverAnimation,
                ResetPositionToBottomRight,
                PreviewSoundSample,
                PreviewSoundProfileSample,
                _privacyHotkeyAvailable,
                _lockHotkeyAvailable,
                ExitApplication,
                _latestUpdate,
                initialTabIndex);

            _settingsWindow.Closed += delegate { _settingsWindow = null; };
            _settingsWindow.Show();
            if (triggerUpdateCheck)
            {
                _settingsWindow.OpenUpdateTabAndCheck();
            }
            _settingsWindow.Activate();
        }

        private void OnRendererSoundRequested(CatSoundEffect effect)
        {
            if (!_isFullscreenSuppressed && _settings.SoundEnabled && _settings.SoundInteract)
            {
                _soundEngine.Play(effect);
            }
        }

        private void OnRendererMeowRequested(CatVariant variant)
        {
            if (!_isFullscreenSuppressed && _settings.SoundEnabled && _settings.SoundInteract)
            {
                _soundEngine.PlayMeow(variant);
            }
        }

        private void OnRendererPetInteraction()
        {
            AdvanceStatsTo(Stopwatch.GetTimestamp());
            _statsTracker.RecordPetInteraction();
        }

        private void PreviewSoundSample()
        {
            if (_settings.SoundEnabled && !_isFullscreenSuppressed)
            {
                _soundEngine.Volume = _settings.SoundVolume;
                _soundEngine.Enabled = true;
                _soundEngine.PlayKey(false);
            }
        }

        private void PreviewSoundProfileSample(SoundProfileKind profile)
        {
            if (_settings.SoundEnabled && !_isFullscreenSuppressed)
            {
                _soundEngine.Volume = _settings.SoundVolume;
                _soundEngine.Enabled = true;
                _soundEngine.PlayKeyForProfile(profile, false);
            }
        }

        private void ToggleSoundEnabled()
        {
            _settings.SoundEnabled = !_settings.SoundEnabled;
            _settings.Save();
            ApplyWindowAppearance();
            if (_settings.SoundEnabled && !_isFullscreenSuppressed)
            {
                _soundEngine.PlayMeow(_renderer.CurrentVariant);
            }
            RefreshTrayMenu();
        }

        private void InitTrayIcon()
        {
            _trayIcon = new WinForms.NotifyIcon
            {
                Text = "猫猫敲键盘",
                Visible = true
            };
            UpdateTrayIconForVariant(_renderer.CurrentVariant);
            _trayIcon.DoubleClick += delegate
            {
                Dispatcher.BeginInvoke(new Action(OpenSettingsWindow));
            };
            RefreshTrayMenu();
        }

        private void UpdateTrayIconForVariant(CatVariant variant)
        {
            if (_trayIcon == null) return;
            System.Drawing.Icon newIcon = IconFactory.CreateCatIcon(variant);
            System.Drawing.Icon oldIcon = _currentTrayDrawingIcon;
            _currentTrayDrawingIcon = newIcon;
            _trayIcon.Icon = newIcon;
            _lastTooltipKeys = -1;
            UpdateTrayTooltipText();
            if (oldIcon != null)
            {
                oldIcon.Dispose();
            }
        }

        private void UpdateTrayTooltipText()
        {
            if (_trayIcon == null) return;
            int keys = _statsTracker.Today.KeyPresses;
            if (keys == _lastTooltipKeys) return;
            _lastTooltipKeys = keys;

            string text = string.Format("猫猫敲键盘 · {0} · 今日 {1:N0} 键",
                CatCatalog.GetShortName(_renderer.CurrentVariant), keys);
            if (text.Length > 63) text = text.Substring(0, 63);
            _trayIcon.Text = text;
        }

        private void RefreshTrayMenu(bool syncSettings = true)
        {
            if (syncSettings && _settingsWindow != null) _settingsWindow.RefreshFromSettings();
            if (_trayIcon == null) return;

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();

            WinForms.ToolStripMenuItem autoItem = new WinForms.ToolStripMenuItem("自动排班 (" +
                string.Format("{0:D2}:{1:D2} / {2:D2}:{3:D2}",
                    _settings.DayStartHour, _settings.DayStartMinute,
                    _settings.NightStartHour, _settings.NightStartMinute) + ")");
            autoItem.Checked = (_settings.ShiftMode == ShiftMode.Auto);
            autoItem.Click += delegate { SetShiftMode(ShiftMode.Auto, _settings.DayCatVariant); };

            WinForms.ToolStripMenuItem breedsMenu = new WinForms.ToolStripMenuItem("切换猫猫品种");
            for (int i = 0; i < CatCatalog.AllBreeds.Length; i++)
            {
                CatVariant breed = CatCatalog.AllBreeds[i];
                WinForms.ToolStripMenuItem bItem = new WinForms.ToolStripMenuItem(CatCatalog.GetDisplayName(breed));
                bItem.Checked = (_settings.ShiftMode != ShiftMode.Auto && ShiftScheduler.ResolveVariant(_settings, DateTime.Now) == breed);
                bItem.Click += delegate { SetShiftMode(ShiftMode.Fixed, breed); };
                breedsMenu.DropDownItems.Add(bItem);
            }

            WinForms.ToolStripMenuItem previewItem = new WinForms.ToolStripMenuItem("演示换岗动画");
            previewItem.Click += delegate { Dispatcher.BeginInvoke(new Action(PreviewHandoverAnimation)); };

            WinForms.ToolStripMenuItem bubbleItem = new WinForms.ToolStripMenuItem("显示键鼠气泡");
            bubbleItem.Checked = _settings.ShowBubbles;
            bubbleItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _settings.ShowBubbles = !_settings.ShowBubbles;
                    _settings.Save();
                    if (!_settings.ShowBubbles) _renderer.ClearInputBubbles();
                    RefreshTrayMenu();
                }));
            };

            WinForms.ToolStripMenuItem soundItem = new WinForms.ToolStripMenuItem("开启音效");
            soundItem.Checked = _settings.SoundEnabled;
            soundItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleSoundEnabled)); };

            WinForms.ToolStripMenuItem privacyItem = new WinForms.ToolStripMenuItem(PrivacyMenuLabel);
            privacyItem.Checked = _privacyGuard.IsManualPrivacy;
            privacyItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleManualPrivacy)); };

            WinForms.ToolStripMenuItem lockItem = new WinForms.ToolStripMenuItem(LockMenuLabel);
            lockItem.Checked = _settings.IsLockedClickThrough;
            lockItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleLockClickThrough)); };

            WinForms.ToolStripMenuItem settingsItem = new WinForms.ToolStripMenuItem("设置...");
            settingsItem.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenSettingsWindow)); };

            string updateLabel = (_latestUpdate != null && _latestUpdate.HasUpdate)
                ? ("✨ 发现新版本 v" + _latestUpdate.Version + "...")
                : ("检查更新 (v" + AppInfo.Version + ")...");
            WinForms.ToolStripMenuItem updateItem = new WinForms.ToolStripMenuItem(updateLabel);
            updateItem.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenSettingsForUpdate)); };

            WinForms.ToolStripMenuItem resetItem = new WinForms.ToolStripMenuItem("重置到右下角");
            resetItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ResetPositionToBottomRight)); };

            WinForms.ToolStripMenuItem exitItem = new WinForms.ToolStripMenuItem("退出");
            exitItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); };

            menu.Items.Add(autoItem);
            menu.Items.Add(breedsMenu);
            menu.Items.Add(previewItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(bubbleItem);
            menu.Items.Add(soundItem);
            menu.Items.Add(privacyItem);
            menu.Items.Add(lockItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(settingsItem);
            menu.Items.Add(updateItem);
            menu.Items.Add(resetItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            if (_trayIcon.ContextMenuStrip != null)
            {
                _trayIcon.ContextMenuStrip.Dispose();
            }
            _trayIcon.ContextMenuStrip = menu;
        }

        private ContextMenu BuildWpfContextMenu()
        {
            ContextMenu menu = new ContextMenu();

            menu.Items.Add(MakeWpfItem("自动排班", _settings.ShiftMode == ShiftMode.Auto, delegate { SetShiftMode(ShiftMode.Auto, _settings.DayCatVariant); }));

            MenuItem breedSub = new MenuItem { Header = "切换猫猫品种" };
            for (int i = 0; i < CatCatalog.AllBreeds.Length; i++)
            {
                CatVariant breed = CatCatalog.AllBreeds[i];
                bool isCurrent = (_settings.ShiftMode != ShiftMode.Auto && ShiftScheduler.ResolveVariant(_settings, DateTime.Now) == breed);
                breedSub.Items.Add(MakeWpfItem(CatCatalog.GetDisplayName(breed), isCurrent, delegate { SetShiftMode(ShiftMode.Fixed, breed); }));
            }
            menu.Items.Add(breedSub);
            menu.Items.Add(MakeWpfItem("演示换岗动画", false, PreviewHandoverAnimation));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeWpfItem("显示键鼠气泡", _settings.ShowBubbles, delegate
            {
                _settings.ShowBubbles = !_settings.ShowBubbles;
                _settings.Save();
                if (!_settings.ShowBubbles) _renderer.ClearInputBubbles();
                RefreshTrayMenu();
            }));
            menu.Items.Add(MakeWpfItem("开启音效", _settings.SoundEnabled, ToggleSoundEnabled));
            menu.Items.Add(MakeWpfItem(PrivacyMenuLabel, _privacyGuard.IsManualPrivacy, ToggleManualPrivacy));
            menu.Items.Add(MakeWpfItem(LockMenuLabel, _settings.IsLockedClickThrough, ToggleLockClickThrough));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeWpfItem("设置...", false, OpenSettingsWindow));
            string wpfUpdLabel = (_latestUpdate != null && _latestUpdate.HasUpdate)
                ? ("✨ 发现新版本 v" + _latestUpdate.Version + "...")
                : "检查更新...";
            menu.Items.Add(MakeWpfItem(wpfUpdLabel, false, OpenSettingsForUpdate));
            menu.Items.Add(MakeWpfItem("退出", false, ExitApplication));

            return menu;
        }

        private static MenuItem MakeWpfItem(string header, bool isChecked, Action onClick)
        {
            MenuItem item = new MenuItem
            {
                Header = header,
                IsChecked = isChecked
            };
            item.Click += delegate { onClick(); };
            return item;
        }

        private void SetShiftMode(ShiftMode mode, CatVariant fixedBreed)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _settings.ShiftMode = mode;
                if (mode == ShiftMode.Fixed)
                {
                    _settings.FixedCatVariant = fixedBreed;
                }
                _settings.Save();
                ApplyWindowAppearance();
                RefreshTrayMenu();
            }));
        }

        private void ExitApplication()
        {
            if (_isExiting) return;
            _isExiting = true;

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
            }
            if (_settingsWindow != null)
            {
                _settingsWindow.Close();
            }
            Close();
            if (Application.Current != null)
            {
                Application.Current.Shutdown();
            }
        }
    }
}
