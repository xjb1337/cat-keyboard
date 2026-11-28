using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CatKeyboard.Services
{
    public enum InputEventKind
    {
        KeyDown,
        KeyUp,
        MouseDown,
        MouseUp,
        MouseWheel
    }

    public enum MouseButtonKind
    {
        None = 0,
        Left = 1,
        Right = 2,
        Middle = 3,
        X1 = 4,
        X2 = 5
    }

    public struct InputEvent
    {
        public InputEventKind Kind;
        public int VkCode;
        public int ScanCode;
        public bool IsExtended;
        public int PhysicalKey
        {
            get
            {
                if (ProtectedKey) return 0;
                if ((ScanCode & 255) != 0) return (ScanCode & 255) | (IsExtended ? 256 : 0);
                // Some injected events have no hardware scan code.
                switch (VkCode)
                {
                    case 0x20: return 0x39;
                    case 0x0D: return IsExtended ? 0x11C : 0x1C;
                    case 0x08: return 0x0E;
                    default: return 512 + (VkCode & 255);
                }
            }
        }
        public bool ProtectedKey;
        public bool Ctrl;
        public bool Alt;
        public bool Shift;
        public bool Win;
        public MouseButtonKind MouseButton;
        public int WheelDelta;
        public long TimestampTicks;
    }

    public sealed class GlobalInputHook : IDisposable
    {
        private IntPtr _keyboardHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;

        // Keep delegates strongly referenced to prevent GC collection
        private readonly NativeMethods.LowLevelProc _keyboardProc;
        private readonly NativeMethods.LowLevelProc _mouseProc;

        private readonly ConcurrentQueue<InputEvent> _events = new ConcurrentQueue<InputEvent>();

        private volatile bool _hasMouseMoved;
        private int _mouseX;
        private int _mouseY;
        private long _lastMouseMoveTick;

        private bool _lCtrl, _rCtrl, _lAlt, _rAlt, _lShift, _rShift, _lWin, _rWin;
        private bool _disposed;

        private readonly Func<bool> _keyboardProtected;

        public GlobalInputHook(Func<bool> keyboardProtected)
        {
            _keyboardProtected = keyboardProtected;
            _keyboardProc = KeyboardHookCallback;
            _mouseProc = MouseHookCallback;
        }

        public void Start()
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr moduleHandle = NativeMethods.GetModuleHandle(curModule != null ? curModule.ModuleName : null);
                _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
            }
        }

        public bool TryDequeue(out InputEvent ev)
        {
            return _events.TryDequeue(out ev);
        }

        public bool ConsumeMousePosition(out double normX, out double normY, out long moveTick)
        {
            if (!_hasMouseMoved)
            {
                normX = 0.5;
                normY = 0.5;
                moveTick = 0;
                return false;
            }

            _hasMouseMoved = false;
            int x = System.Threading.Volatile.Read(ref _mouseX);
            int y = System.Threading.Volatile.Read(ref _mouseY);
            moveTick = System.Threading.Interlocked.Read(ref _lastMouseMoveTick);

            int vx = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
            int vy = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
            int vw = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
            int vh = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
            if (vw <= 0) vw = 1920;
            if (vh <= 0) vh = 1080;

            normX = (double)(x - vx) / vw;
            normY = (double)(y - vy) / vh;
            if (normX < 0) normX = 0;
            if (normX > 1) normX = 1;
            if (normY < 0) normY = 0;
            if (normY > 1) normY = 1;
            return true;
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isDown = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
                bool isUp = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

                if (isDown || isUp)
                {
                    NativeMethods.KBDLLHOOKSTRUCT info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                    int vk = (int)info.vkCode;
                    UpdateModifiers(vk, isDown);
                    ReconcileStaleModifiers(vk);

                    if (_events.Count < 256)
                    {
                        bool protect = _keyboardProtected();
                        _events.Enqueue(new InputEvent
                        {
                            Kind = isDown ? InputEventKind.KeyDown : InputEventKind.KeyUp,
                            VkCode = protect ? 0 : vk,
                            ScanCode = protect ? 0 : (int)info.scanCode,
                            IsExtended = !protect && (info.flags & 1) != 0,
                            ProtectedKey = protect,
                            Ctrl = _lCtrl || _rCtrl,
                            Alt = _lAlt || _rAlt,
                            Shift = _lShift || _rShift,
                            Win = _lWin || _rWin,
                            TimestampTicks = Stopwatch.GetTimestamp()
                        });
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private void UpdateModifiers(int vk, bool isDown)
        {
            switch (vk)
            {
                case 0xA2: _lCtrl = isDown; break;
                case 0xA3: _rCtrl = isDown; break;
                case 0x11: _lCtrl = isDown; break;
                case 0xA4: _lAlt = isDown; break;
                case 0xA5: _rAlt = isDown; break;
                case 0x12: _lAlt = isDown; break;
                case 0xA0: _lShift = isDown; break;
                case 0xA1: _rShift = isDown; break;
                case 0x10: _lShift = isDown; break;
                case 0x5B: _lWin = isDown; break;
                case 0x5C: _rWin = isDown; break;
            }
        }

        internal static bool ReconcileModifierFlag(bool trackedDown, bool osAsyncDown)
        {
            return trackedDown && osAsyncDown;
        }

        public void ResetModifiers()
        {
            _lCtrl = false;
            _rCtrl = false;
            _lAlt = false;
            _rAlt = false;
            _lShift = false;
            _rShift = false;
            _lWin = false;
            _rWin = false;
        }

        private void ReconcileStaleModifiers(int currentVk)
        {
            if (_lCtrl && currentVk != NativeMethods.VK_LCONTROL && currentVk != 0x11)
            {
                _lCtrl = ReconcileModifierFlag(_lCtrl, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LCONTROL) & 0x8000) != 0);
            }
            if (_rCtrl && currentVk != NativeMethods.VK_RCONTROL)
            {
                _rCtrl = ReconcileModifierFlag(_rCtrl, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RCONTROL) & 0x8000) != 0);
            }
            if (_lAlt && currentVk != NativeMethods.VK_LMENU && currentVk != 0x12)
            {
                _lAlt = ReconcileModifierFlag(_lAlt, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LMENU) & 0x8000) != 0);
            }
            if (_rAlt && currentVk != NativeMethods.VK_RMENU)
            {
                _rAlt = ReconcileModifierFlag(_rAlt, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RMENU) & 0x8000) != 0);
            }
            if (_lShift && currentVk != NativeMethods.VK_LSHIFT && currentVk != 0x10)
            {
                _lShift = ReconcileModifierFlag(_lShift, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LSHIFT) & 0x8000) != 0);
            }
            if (_rShift && currentVk != NativeMethods.VK_RSHIFT)
            {
                _rShift = ReconcileModifierFlag(_rShift, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RSHIFT) & 0x8000) != 0);
            }
            if (_lWin && currentVk != NativeMethods.VK_LWIN)
            {
                _lWin = ReconcileModifierFlag(_lWin, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LWIN) & 0x8000) != 0);
            }
            if (_rWin && currentVk != NativeMethods.VK_RWIN)
            {
                _rWin = ReconcileModifierFlag(_rWin, (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RWIN) & 0x8000) != 0);
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                    lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));

                if (msg == NativeMethods.WM_MOUSEMOVE)
                {
                    System.Threading.Volatile.Write(ref _mouseX, info.pt.x);
                    System.Threading.Volatile.Write(ref _mouseY, info.pt.y);
                    System.Threading.Interlocked.Exchange(ref _lastMouseMoveTick, Stopwatch.GetTimestamp());
                    _hasMouseMoved = true;
                }
                else if (_events.Count < 256)
                {
                    InputEvent? ev = null;
                    switch (msg)
                    {
                        case NativeMethods.WM_LBUTTONDOWN:
                            ev = MakeMouseButton(InputEventKind.MouseDown, MouseButtonKind.Left);
                            break;
                        case NativeMethods.WM_LBUTTONUP:
                            ev = MakeMouseButton(InputEventKind.MouseUp, MouseButtonKind.Left);
                            break;
                        case NativeMethods.WM_RBUTTONDOWN:
                            ev = MakeMouseButton(InputEventKind.MouseDown, MouseButtonKind.Right);
                            break;
                        case NativeMethods.WM_RBUTTONUP:
                            ev = MakeMouseButton(InputEventKind.MouseUp, MouseButtonKind.Right);
                            break;
                        case NativeMethods.WM_MBUTTONDOWN:
                            ev = MakeMouseButton(InputEventKind.MouseDown, MouseButtonKind.Middle);
                            break;
                        case NativeMethods.WM_MBUTTONUP:
                            ev = MakeMouseButton(InputEventKind.MouseUp, MouseButtonKind.Middle);
                            break;
                        case NativeMethods.WM_XBUTTONDOWN:
                        case NativeMethods.WM_XBUTTONUP:
                            int xBtn = (int)((info.mouseData >> 16) & 0xFFFF);
                            MouseButtonKind kind = (xBtn == 1) ? MouseButtonKind.X1 : MouseButtonKind.X2;
                            ev = MakeMouseButton(
                                msg == NativeMethods.WM_XBUTTONDOWN ? InputEventKind.MouseDown : InputEventKind.MouseUp,
                                kind);
                            break;
                        case NativeMethods.WM_MOUSEWHEEL:
                            short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                            ev = new InputEvent
                            {
                                Kind = InputEventKind.MouseWheel,
                                WheelDelta = delta,
                                TimestampTicks = Stopwatch.GetTimestamp()
                            };
                            break;
                    }

                    if (ev.HasValue)
                    {
                        _events.Enqueue(ev.Value);
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static InputEvent MakeMouseButton(InputEventKind kind, MouseButtonKind button)
        {
            return new InputEvent
            {
                Kind = kind,
                MouseButton = button,
                TimestampTicks = Stopwatch.GetTimestamp()
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }
    }
}
