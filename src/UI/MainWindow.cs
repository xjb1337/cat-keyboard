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
        private const uint VkP = 0x50;

        private readonly AppSettings _settings;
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
        private readonly HashSet<int> _pressedKeys = new HashSet<int>();
        private int _pendingSoloModifierVk;
        private bool _isCursorOnCatInteractive;
        private bool _isExiting;
        private bool _privacyHotkeyAvailable;

        private bool KeyboardProtected()
        {
            return _privacyGuard.IsManualPrivacy || (_settings.PrivacyAutoPassword && _privacyGuard.IsPasswordFocused);
        }

        private string PrivacyMenuLabel
        {
            get { return _privacyHotkeyAvailable ? "隐私模式 (Ctrl+Alt+P)" : "隐私模式（快捷键不可用）"; }
        }

        public MainWindow()
        {
            _settings = AppSettings.Load();
            _settings.AutoStart = StartupManager.IsAutoStartEnabled();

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

            // Initial day/night cat resolution
            CatVariant initialVariant = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            _renderer.SetInitialVariant(initialVariant);

            ApplyWindowAppearance();
            RestoreOrDefaultPosition();

            // Mouse interactions on the widget
            MouseLeftButtonDown += OnWindowMouseLeftButtonDown;
            MouseRightButtonUp += OnWindowMouseRightButtonUp;

            _privacyGuard = new PrivacyGuard();
            _inputHook = new GlobalInputHook(KeyboardProtected);
            _soundEngine = new SoundEngine();
            _soundEngine.Volume = _settings.SoundVolume;
            _soundEngine.Enabled = _settings.SoundEnabled;
            _renderer.SoundRequested += OnRendererSoundRequested;

            _shiftTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.0)
            };
            _shiftTimer.Tick += OnShiftTimerTick;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }

            // Hide from Alt+Tab and apply click-through state
            ApplyExtendedWindowStyles(hwnd);

            // Global hotkey: Ctrl + Alt + P to toggle privacy mode
            _privacyHotkeyAvailable = NativeMethods.RegisterHotKey(
                hwnd,
                PrivacyHotkeyId,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                VkP);
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            InitTrayIcon();
            _privacyGuard.Start();
            _inputHook.Start();
            _shiftTimer.Start();

            _lastFrameTick = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnCompositionRendering;

            // Friendly greeting bubble on launch
            string hello = (_renderer.CurrentVariant == CatVariant.White)
                ? "☀ 暹罗猫就位!"
                : "☾ 蓝猫就位!";
            _renderer.ShowBubble(hello, BubbleKind.Shift, false);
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

            if (_hwndSource != null)
            {
                NativeMethods.UnregisterHotKey(_hwndSource.Handle, PrivacyHotkeyId);
                _hwndSource.RemoveHook(WndProc);
            }

            _inputHook.Dispose();
            _privacyGuard.Dispose();
            _soundEngine.Dispose();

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
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == PrivacyHotkeyId)
            {
                ToggleManualPrivacy();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void OnCompositionRendering(object sender, EventArgs e)
        {
            long nowTick = Stopwatch.GetTimestamp();
            double dt = (double)(nowTick - _lastFrameTick) / Stopwatch.Frequency;
            _lastFrameTick = nowTick;

            // Update cursor hover & petting interactions (works even in click-through locked mode)
            UpdatePrivacyFeedback(KeyboardProtected());
            UpdateCursorHoverInteraction();

            // Drain mouse position update (zero-allocation volatile snapshot)
            double normX, normY;
            long moveTick;
            if (_inputHook.ConsumeMousePosition(out normX, out normY, out moveTick))
            {
                if (!_isCursorOnCatInteractive)
                {
                    _renderer.OnMouseMove(normX, normY);
                }
            }

            // Drain discrete keyboard & mouse events
            InputEvent ev;
            while (_inputHook.TryDequeue(out ev))
            {
                HandleInputEvent(ev);
            }

            UpdatePrivacyFeedback(KeyboardProtected());
            _renderer.Update(dt);
        }

        private void UpdateCursorHoverInteraction()
        {
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt))
            {
                _isCursorOnCatInteractive = false;
                return;
            }

            try
            {
                if (PresentationSource.FromVisual(_renderer) != null)
                {
                    Point localPt = _renderer.PointFromScreen(new Point(pt.x, pt.y));
                    _renderer.UpdateCursorPosition(localPt, _settings.ShowBubbles && !_privacyGuard.IsManualPrivacy);
                    _isCursorOnCatInteractive = _renderer.IsPointOnCatInteractiveArea(localPt);
                    return;
                }
            }
            catch
            {
            }

            _isCursorOnCatInteractive = false;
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
                    bool isAutoRepeat = _pressedKeys.Contains(ev.VkCode);
                    _pressedKeys.Add(ev.VkCode);
                    _renderer.OnKeyDown(ev.VkCode);

                    if (_settings.SoundEnabled && _settings.SoundTyping &&
                        (!isAutoRepeat || ev.VkCode == 0x08 || ev.VkCode == 0x2E || ev.VkCode == 0x20))
                    {
                        bool isBigKey = (ev.VkCode == 0x20 || ev.VkCode == 0x0D || ev.VkCode == 0x08);
                        _soundEngine.Play(isBigKey ? CatSoundEffect.KeySpace : CatSoundEffect.KeyTap);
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
                        // A main key was pressed, so cancel pending solo modifier bubble
                        _pendingSoloModifierVk = 0;

                        // Emit bubble on fresh press, or repeat for Backspace/Delete/Arrows/Space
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
                    _pressedKeys.Remove(ev.VkCode);
                    _renderer.OnKeyUp(ev.VkCode);

                    // If user tapped a modifier key alone (like Win or Ctrl), show it cleanly on release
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
                    _renderer.OnMouseButtonDown(ev.MouseButton);
                    if (_settings.SoundEnabled && _settings.SoundTyping)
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
                    if (_settings.SoundEnabled && _settings.SoundTyping)
                    {
                        _soundEngine.Play(CatSoundEffect.MouseScroll);
                    }
                    if (_settings.ShowBubbles && _settings.ShowScrollBubbles && !_privacyGuard.IsManualPrivacy)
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

            string label = KeyFormatter.FormatKey(ev.VkCode, ev.Ctrl, ev.Alt, ev.Shift, ev.Win);
            if (!string.IsNullOrEmpty(label))
            {
                _renderer.ShowBubble(label, BubbleKind.Keyboard, true);
            }
        }

        private void EmitMouseButtonBubble(MouseButtonKind button)
        {
            if (!_settings.ShowBubbles || _privacyGuard.IsManualPrivacy)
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
            CatVariant desired = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            if (desired != _renderer.CurrentVariant)
            {
                _renderer.StartShiftHandover(desired, false);
                UpdateTrayIconForVariant(desired);
            }
        }

        private void OnWindowMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_settings.IsLockedClickThrough) return;
            Point clickPt = e.GetPosition(_renderer);
            double startLeft = Left;
            double startTop = Top;
            try
            {
                DragMove();
            }
            catch
            {
            }

            bool didDrag = (Math.Abs(Left - startLeft) > 2.0 || Math.Abs(Top - startTop) > 2.0);
            if (didDrag)
            {
                ClampPositionToScreen();
                SaveWindowPosition();
            }
            else
            {
                _renderer.OnCatClick(clickPt);
            }
        }

        private void OnWindowMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_settings.IsLockedClickThrough) return;
            ContextMenu menu = BuildWpfContextMenu();
            menu.PlacementTarget = this;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void ApplyWindowAppearance()
        {
            _renderer.UseCompactLegends = _settings.Scale < 0.8;
            Width = CatCanvasRenderer.LogicalWidth * _settings.Scale;
            Height = CatCanvasRenderer.LogicalHeight * _settings.Scale;
            Opacity = _settings.Opacity;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                ApplyExtendedWindowStyles(hwnd);
            }

            if (_soundEngine != null)
            {
                _soundEngine.Volume = _settings.SoundVolume;
                _soundEngine.Enabled = _settings.SoundEnabled;
            }

            CatVariant desired = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            if (desired != _renderer.CurrentVariant)
            {
                _renderer.StartShiftHandover(desired, false);
                UpdateTrayIconForVariant(desired);
            }
        }

        private void ApplyExtendedWindowStyles(IntPtr hwnd)
        {
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW;

            if (_settings.IsLockedClickThrough)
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

        private void PreviewHandoverAnimation()
        {
            CatVariant scheduled = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
            CatVariant other = scheduled == CatVariant.White ? CatVariant.Black : CatVariant.White;
            _renderer.SetInitialVariant(other);
            _renderer.StartShiftHandover(scheduled, true);
        }

        private void OpenSettingsWindow()
        {
            if (_settingsWindow != null && _settingsWindow.IsLoaded)
            {
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(
                _settings,
                delegate
                {
                    ApplyWindowAppearance();
                    if (!_settings.ShowBubbles) _renderer.ClearInputBubbles();
                    RefreshTrayMenu(false);
                },
                PreviewHandoverAnimation,
                ResetPositionToBottomRight,
                PreviewSoundSample, _privacyHotkeyAvailable);

            _settingsWindow.Closed += delegate { _settingsWindow = null; };
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private void OnRendererSoundRequested(CatSoundEffect effect)
        {
            if (_settings.SoundEnabled && _settings.SoundInteract)
            {
                _soundEngine.Play(effect);
            }
        }

        private void PreviewSoundSample()
        {
            if (_settings.SoundEnabled)
            {
                _soundEngine.Volume = _settings.SoundVolume;
                _soundEngine.Enabled = true;
                _soundEngine.PlayMeow(_renderer.CurrentVariant);
            }
        }

        private void ToggleSoundEnabled()
        {
            _settings.SoundEnabled = !_settings.SoundEnabled;
            _settings.Save();
            ApplyWindowAppearance();
            if (_settings.SoundEnabled)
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
            _trayIcon.Text = (variant == CatVariant.White)
                ? "猫猫敲键盘 · 暹罗猫当班"
                : "猫猫敲键盘 · 蓝猫当班";
            if (oldIcon != null)
            {
                oldIcon.Dispose();
            }
        }

        private void RefreshTrayMenu(bool syncSettings = true)
        {
            if (syncSettings && _settingsWindow != null) _settingsWindow.RefreshFromSettings();
            if (_trayIcon == null) return;

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();

            WinForms.ToolStripMenuItem autoItem = new WinForms.ToolStripMenuItem("自动换岗 (" +
                string.Format("{0:D2}:{1:D2} / {2:D2}:{3:D2}",
                    _settings.DayStartHour, _settings.DayStartMinute,
                    _settings.NightStartHour, _settings.NightStartMinute) + ")");
            autoItem.Checked = (_settings.ShiftMode == ShiftMode.Auto);
            autoItem.Click += delegate { SetShiftMode(ShiftMode.Auto); };

            WinForms.ToolStripMenuItem whiteItem = new WinForms.ToolStripMenuItem("切换暹罗猫 (日班)");
            whiteItem.Checked = (_settings.ShiftMode == ShiftMode.ForceWhite);
            whiteItem.Click += delegate { SetShiftMode(ShiftMode.ForceWhite); };

            WinForms.ToolStripMenuItem blackItem = new WinForms.ToolStripMenuItem("切换蓝猫 (夜班)");
            blackItem.Checked = (_settings.ShiftMode == ShiftMode.ForceBlack);
            blackItem.Click += delegate { SetShiftMode(ShiftMode.ForceBlack); };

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

            WinForms.ToolStripMenuItem lockItem = new WinForms.ToolStripMenuItem("锁定位置与鼠标穿透");
            lockItem.Checked = _settings.IsLockedClickThrough;
            lockItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _settings.IsLockedClickThrough = !_settings.IsLockedClickThrough;
                    _settings.Save();
                    ApplyWindowAppearance();
                    RefreshTrayMenu();
                }));
            };

            WinForms.ToolStripMenuItem settingsItem = new WinForms.ToolStripMenuItem("设置...");
            settingsItem.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenSettingsWindow)); };

            WinForms.ToolStripMenuItem resetItem = new WinForms.ToolStripMenuItem("重置到右下角");
            resetItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ResetPositionToBottomRight)); };

            WinForms.ToolStripMenuItem exitItem = new WinForms.ToolStripMenuItem("退出");
            exitItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); };

            menu.Items.Add(autoItem);
            menu.Items.Add(whiteItem);
            menu.Items.Add(blackItem);
            menu.Items.Add(previewItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(bubbleItem);
            menu.Items.Add(soundItem);
            menu.Items.Add(privacyItem);
            menu.Items.Add(lockItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(settingsItem);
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

            menu.Items.Add(MakeWpfItem("自动换岗", _settings.ShiftMode == ShiftMode.Auto, delegate { SetShiftMode(ShiftMode.Auto); }));
            menu.Items.Add(MakeWpfItem("切换暹罗猫", _settings.ShiftMode == ShiftMode.ForceWhite, delegate { SetShiftMode(ShiftMode.ForceWhite); }));
            menu.Items.Add(MakeWpfItem("切换蓝猫", _settings.ShiftMode == ShiftMode.ForceBlack, delegate { SetShiftMode(ShiftMode.ForceBlack); }));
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
            menu.Items.Add(MakeWpfItem("锁定并鼠标穿透", _settings.IsLockedClickThrough, delegate
            {
                _settings.IsLockedClickThrough = !_settings.IsLockedClickThrough;
                _settings.Save();
                ApplyWindowAppearance();
                RefreshTrayMenu();
            }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeWpfItem("设置...", false, OpenSettingsWindow));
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

        private void SetShiftMode(ShiftMode mode)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _settings.ShiftMode = mode;
                _settings.Save();
                CatVariant desired = ShiftScheduler.ResolveVariant(_settings, DateTime.Now);
                if (desired != _renderer.CurrentVariant)
                {
                    _renderer.StartShiftHandover(desired, false);
                    UpdateTrayIconForVariant(desired);
                }
                RefreshTrayMenu();
            }));
        }

        private void ExitApplication()
        {
            if (_isExiting) return;
            _isExiting = true;

            if (_trayIcon != null)
            {
                if (_trayIcon.ContextMenuStrip != null)
                {
                    _trayIcon.ContextMenuStrip.Close();
                    _trayIcon.ContextMenuStrip.Dispose();
                    _trayIcon.ContextMenuStrip = null;
                }
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            Hide();

            if (_settingsWindow != null)
            {
                _settingsWindow.Close();
            }
            Close();
            Application.Current.Shutdown();
        }
    }
}
