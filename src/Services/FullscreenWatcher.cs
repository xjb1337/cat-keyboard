using System;
using System.Runtime.InteropServices;
using System.Text;

namespace CatKeyboard.Services
{
    public static class FullscreenWatcher
    {
        public static bool IsFullscreenAppOnMonitor(IntPtr widgetHwnd)
        {
            if (widgetHwnd == IntPtr.Zero) return false;

            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == widgetHwnd) return false;
                if (fg == NativeMethods.GetShellWindow() || fg == NativeMethods.GetDesktopWindow()) return false;
                if (!NativeMethods.IsWindowVisible(fg) || NativeMethods.IsIconic(fg)) return false;

                StringBuilder cls = new StringBuilder(64);
                NativeMethods.GetClassName(fg, cls, cls.Capacity);
                string className = cls.ToString();
                if (className == "Progman" || className == "WorkerW" ||
                    className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd" ||
                    className == "Windows.UI.Core.CoreWindow")
                {
                    return false;
                }

                IntPtr widgetMon = NativeMethods.MonitorFromWindow(widgetHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
                IntPtr fgMon = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
                if (widgetMon == IntPtr.Zero || widgetMon != fgMon) return false;

                NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                if (!NativeMethods.GetMonitorInfo(widgetMon, ref mi)) return false;

                NativeMethods.RECT r;
                if (!NativeMethods.GetWindowRect(fg, out r)) return false;

                const int tol = 2;
                return r.Left <= mi.rcMonitor.Left + tol &&
                       r.Top <= mi.rcMonitor.Top + tol &&
                       r.Right >= mi.rcMonitor.Right - tol &&
                       r.Bottom >= mi.rcMonitor.Bottom - tol;
            }
            catch
            {
                return false;
            }
        }
    }
}
