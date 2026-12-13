using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace SnapTapCS2
{
    internal static class Program
    {
        private static Mutex _instanceMutex;
        private static bool _mutexOwned;

        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                ReportFatalError(e.ExceptionObject as Exception, "UnhandledException");
            };

            try
            {
                RunApplication(args);
            }
            catch (Exception ex)
            {
                ReportFatalError(ex, "Startup");
            }
        }

        private static void RunApplication(string[] args)
        {
            int replacePid = ParseReplacePid(args);
            bool isRelaunch = replacePid > 0 || (args != null && args.Length > 0 && args[0] == "--relaunch");

            uint showMsg = NativeMethods.RegisterWindowMessage("SnapTap_h1karu4_ShowWindow");
            uint quitNonAdminMsg = NativeMethods.RegisterWindowMessage("SnapTap_h1karu4_QuitNonAdmin");

            if (replacePid > 0)
            {
                WaitForProcessExit(replacePid, 3500);
            }

            bool createdNew;
            _instanceMutex = new Mutex(false, "Local\\SnapTap_h1karu4_Mutex", out createdNew);

            try
            {
                _mutexOwned = _instanceMutex.WaitOne(isRelaunch ? 3000 : 0, false);
            }
            catch (AbandonedMutexException)
            {
                _mutexOwned = true;
            }

            if (!_mutexOwned && IsCurrentAdmin() && quitNonAdminMsg != 0)
            {
                // Ask any non-elevated tray instance to yield to the new Administrator instance
                NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, quitNonAdminMsg, IntPtr.Zero, IntPtr.Zero);
                try
                {
                    _mutexOwned = _instanceMutex.WaitOne(2000, false);
                }
                catch (AbandonedMutexException)
                {
                    _mutexOwned = true;
                }
            }

            if (!_mutexOwned)
            {
                if (showMsg != 0)
                    NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, showMsg, IntPtr.Zero, IntPtr.Zero);
                _instanceMutex.Dispose();
                return;
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    ReportFatalError(e.Exception, "Dispatcher");
                    e.Handled = true;
                };

                MainWindow window = new MainWindow(showMsg, quitNonAdminMsg);
                app.MainWindow = window;
                app.Run(window);
            }
            finally
            {
                ReleaseMutexSafely();
                _instanceMutex.Dispose();
            }
        }

        public static void ReleaseMutexForRelaunch()
        {
            ReleaseMutexSafely();
        }

        public static bool IsCurrentAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static int ParseReplacePid(string[] args)
        {
            if (args == null)
                return 0;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--replace")
                {
                    int pid;
                    if (int.TryParse(args[i + 1], out pid) && pid > 0)
                        return pid;
                }
            }
            return 0;
        }

        private static void WaitForProcessExit(int pid, int timeoutMs)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    p.WaitForExit(timeoutMs);
                }
            }
            catch
            {
            }
        }

        private static void ReleaseMutexSafely()
        {
            if (_mutexOwned && _instanceMutex != null)
            {
                try { _instanceMutex.ReleaseMutex(); }
                catch { }
                _mutexOwned = false;
            }
        }

        private static void ReportFatalError(Exception ex, string context)
        {
            if (ex == null)
                return;

            string text = string.Format("[{0}] {1}: {2}\r\n{3}\r\n",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                context,
                ex.Message,
                ex.ToString());

            try
            {
                string logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SnapTapPro");
                Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "crash.log"), text, Encoding.UTF8);
            }
            catch
            {
            }

            try
            {
                MessageBox.Show(
                    "Ошибка запуска SnapTap Pro (" + context + "):\n\n" + ex.Message +
                    "\n\nПодробности сохранены в %LocalAppData%\\SnapTapPro\\crash.log",
                    "SnapTap Pro — Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch
            {
            }
        }
    }
}
