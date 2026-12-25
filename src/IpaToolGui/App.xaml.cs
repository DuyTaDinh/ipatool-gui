using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using IpaToolGui.Services;

namespace IpaToolGui
{
    public partial class App : Application
    {
        private EventWaitHandle _showWindow;

        protected override void OnStartup(StartupEventArgs e)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            base.OnStartup(e);
            if (IsSecondStart())
            {
                Shutdown();
                return;
            }
            new MainWindow().Show();
        }

        /// <summary>
        /// One window per data folder: two would overwrite each other's list of Apple IDs, and one could sign out what the
        /// other is downloading with. A second start brings the first window to the front.
        /// </summary>
        private bool IsSecondStart()
        {
            string name;
            using (var sha = SHA256.Create())
                name = @"Local\IpaToolGui-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(AppPaths.Root.ToUpperInvariant())), 0, 8).Replace("-", "");
            bool first;
            try { _showWindow = new EventWaitHandle(false, EventResetMode.AutoReset, name, out first); }
            catch (UnauthorizedAccessException)
            {
                Loc.Instance.SetLanguage(AppSettings.Load().Language); // the window does this, and there is none
                MessageBox.Show(Loc.T("already_running"), "IPA Tool GUI", MessageBoxButton.OK, MessageBoxImage.Information);
                return true;
            }
            if (!first)
            {
                AllowSetForegroundWindow(-1); // this process was just started by the user, so it may pass that right on
                _showWindow.Set();
                return true;
            }

            ThreadPool.RegisterWaitForSingleObject(_showWindow, (state, timedOut) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (MainWindow == null) return;
                if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
                MainWindow.Activate();
            })), null, Timeout.Infinite, false);
            return false;
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                File.AppendAllText(Path.Combine(AppPaths.Root, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}\r\n\r\n");
            }
            catch
            {
                // ignore logging failures
            }

            MessageBox.Show(Loc.F("crash_message", e.Exception.Message, AppPaths.Root),
                "IPA Tool GUI", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
