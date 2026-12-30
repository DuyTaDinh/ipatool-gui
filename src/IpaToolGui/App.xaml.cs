using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using IpaToolGui.Controls;
using IpaToolGui.Services;

namespace IpaToolGui
{
    public partial class App : Application
    {
        /// <summary>Followed by the version that was replaced. An older exe ignores it.</summary>
        private const string UpdatedFromArg = "--updated-from";

        private EventWaitHandle _showWindow;
        private RegisteredWaitHandle _showWait;
        private Action _startNext;

        protected override void OnStartup(StartupEventArgs e)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            base.OnStartup(e);
            var from = Array.IndexOf(e.Args, UpdatedFromArg);
            if (from >= 0 && from + 1 < e.Args.Length) IpaToolGui.MainWindow.UpdatedFrom = e.Args[from + 1];
            else if (ReplacedOlder())
            {
                Shutdown();
                return;
            }
            if (IsSecondStart())
            {
                Shutdown();
                return;
            }
            var window = new MainWindow();
            window.Closed += (s, a) => MakeSureItEnds();
            window.Show();
        }

        /// <summary>
        /// Twice, the app stayed in the background after its window had closed: it was told to end, but slept until some message
        /// came. It would keep its exe locked, and a new start would only look for its window. Everything is saved by now.
        /// </summary>
        private void MakeSureItEnds() => new Thread(() =>
        {
            Thread.Sleep(5000);
            if (_startNext == null) Environment.Exit(0); // an update starts the next one itself
        }) { IsBackground = true }.Start();

        /// <summary>
        /// One window per data folder: two would overwrite each other's list of Apple IDs, and one could sign out what the
        /// other is downloading with. A second start brings the first window to the front.
        /// </summary>
        private bool IsSecondStart()
        {
            bool first;
            try { _showWindow = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEvent(), out first); }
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

            _showWait = ThreadPool.RegisterWaitForSingleObject(_showWindow, (state, timedOut) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (MainWindow == null) return;
                if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
                MainWindow.Activate();
            })), null, Timeout.Infinite, false);
            return false;
        }

        private static string ShowWindowEvent()
        {
            using (var sha = SHA256.Create())
                return @"Local\IpaToolGui-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(AppPaths.Root.ToUpperInvariant())), 0, 8).Replace("-", "");
        }

        /// <summary>
        /// The user downloaded this exe and opened it, while an older one is still where it was used until now. Without a word
        /// there would be two, and when the older one is open, it would only come to the front. So this offers to take its place.
        /// True when it did: the app then starts from there.
        /// </summary>
        private bool ReplacedOlder()
        {
            var exe = SelfUpdate.ExePath;
            string older;
            try
            {
                // Versions before 1.3.0 didn't write down where they are, but may have a shortcut. That one is never a trial's.
                older = SelfUpdate.FindOlder(exe, CliCommand.AppExe(), !AppPaths.IsCustomRoot && StartMenuShortcut.Exists ? StartMenuShortcut.Target() : null);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is COMException || ex is System.Reflection.TargetInvocationException) { return false; }
            if (older == null) return false;

            var from = SelfUpdate.VersionOf(older);
            var running = SelfUpdate.IsRunning(older);
            if (!AskFirst(running ? "older_ask_running" : "older_ask", from, SelfUpdate.VersionOf(exe), older)) return false;

            if (running)
            {
                // To the front, because it may ask about unfinished downloads.
                AllowSetForegroundWindow(-1);
                if (EventWaitHandle.TryOpenExisting(ShowWindowEvent(), out var show)) using (show) show.Set();
                if (!SelfUpdate.Close(older, TimeSpan.FromMinutes(1)))
                {
                    MessageBox.Show(Loc.T("older_still_open"), "IPA Tool GUI", MessageBoxButton.OK, MessageBoxImage.Information);
                    return true; // the older one stays
                }
            }

            try { SelfUpdate.CopyOver(older, exe); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(Loc.F("older_failed", older, ex.Message), "IPA Tool GUI", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            _startNext = () => Start(older, from);
            return true;
        }

        /// <summary>A question before there is a main window.</summary>
        private bool AskFirst(string key, params object[] args)
        {
            var settings = AppSettings.Load(); // the window does this, and there is none
            Loc.Instance.SetLanguage(settings.Language);
            ThemeManager.Apply(settings.Theme);
            var mode = ShutdownMode;
            ShutdownMode = ShutdownMode.OnExplicitShutdown; // or the app would end with this dialog
            try
            {
                return new ConfirmDialog(Loc.F(key, args), Loc.T("older_action"), danger: false, Loc.T("older_later"))
                {
                    WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = true, // there is no window it belongs to
                }.ShowDialog() == true;
            }
            finally
            {
                MainWindow = null; // the first window that opens becomes it
                ShutdownMode = mode;
            }
        }

        /// <summary>Closes the window and starts the exe that has just been replaced by a newer one.</summary>
        internal void RestartAs(string exe, string from)
        {
            _startNext = () => Start(exe, from);
            MainWindow.Close();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
            if (_startNext == null) return;
            // The next one would take this app for a running one, and only bring its window to the front, which is gone.
            if (_showWait != null)
                using (var done = new ManualResetEvent(false))
                    if (_showWait.Unregister(done)) done.WaitOne(TimeSpan.FromSeconds(2));
            _showWindow?.Dispose();
            _startNext();
        }

        private static void Start(string exe, string from)
        {
            try { Process.Start(new ProcessStartInfo(exe, UpdatedFromArg + " " + from) { UseShellExecute = false })?.Dispose(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException)
            {
                MessageBox.Show(Loc.F("toast_open_failed", ex.Message) + "\n\n" + exe, "IPA Tool GUI", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
