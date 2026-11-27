using System;
using System.Threading;
using System.Windows;
using CatKeyboard.UI;

namespace CatKeyboard
{
    internal static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        private static void Main(string[] args)
        {
            bool isRelaunch = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--relaunch", StringComparison.OrdinalIgnoreCase))
                    {
                        isRelaunch = true;
                        break;
                    }
                }
            }

            bool createdNew = false;
            int maxAttempts = isRelaunch ? 25 : 1;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                _singleInstanceMutex = new Mutex(true, "Global\\CatKeyboardDesktopPet_SingleInstance", out createdNew);
                if (createdNew) break;
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                if (attempt + 1 < maxAttempts)
                {
                    Thread.Sleep(150);
                }
            }
            if (!createdNew)
            {
                return;
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                MainWindow window = new MainWindow();
                window.Show();
                app.Run();
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    _singleInstanceMutex.ReleaseMutex();
                    _singleInstanceMutex.Dispose();
                }
            }
        }
    }
}
