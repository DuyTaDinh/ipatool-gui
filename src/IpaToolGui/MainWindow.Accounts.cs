using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IpaToolGui.Models;
using IpaToolGui.Services;

namespace IpaToolGui
{
    /// <summary>The saved Apple IDs: checking, switching, signing in and out, and what happens when a session ends.</summary>
    public partial class MainWindow
    {
        private readonly AccountStore _accounts = AccountStore.Load();
        private bool _lostFoldersChecked;

        /// <summary>The Apple ID in use, also while its session has ended: its favorites and cached apps stay on screen.</summary>
        private string _accountEmail => _accounts.Active?.Email;
        private bool _loggedIn => _accounts.Active?.Expired == false;

        private DateTime _loginStarted;
        private bool _loginVerifying;
        private bool _loginFirstRun;
        private bool _awaiting2fa;
        private CancellationTokenSource _loginCts;
        /// <summary>The sign-in window was opened to add an Apple ID to the saved ones.</summary>
        private bool _loginAdds;
        /// <summary>The saved account that the sign-in window was opened for.</summary>
        private Account _loginAccount;
        /// <summary>The folder of an Apple ID that isn't saved yet. The code from Apple belongs to the virtual device in it, so the second step uses it again.</summary>
        private Account _newFolder;

        // ------------------------------------------------------------------ checking

        /// <summary>Asks ipatool about every saved session. It only reads files, so this takes a moment and no network.</summary>
        private async Task RefreshAccountsAsync()
        {
            if (_accounts.All.Count == 0) AccountEmail.Text = Loc.T("account_checking");

            // Before anything can sign in: a folder without a session is deleted here, and that could be a new one.
            var lost = _lostFoldersChecked ? new List<Account>() : _accounts.LostFolders();
            _lostFoldersChecked = true;

            await CheckDefaultAsync();
            var added = _accounts.All.Where(a => !a.IsDefault).ToList();
            if (added.Count + lost.Count > 0 && await FolderProblemAsync() is string problem)
            {
                // What it says about an account would be about the first one. Nothing may be changed on its word.
                if (problem == FolderIgnored) foreach (var account in added) account.Expired = true;
                AppendLog(Errors.Friendly(problem));
                ShowToast(Errors.Friendly(problem), ToastKind.Error);
            }
            else
            {
                foreach (var account in added) await CheckAccountAsync(account);
                foreach (var account in lost) await RecoverAsync(account);
            }

            SaveAccounts();
            UseCountry(_accounts.Active?.Country); // the account in use can have been replaced
            UpdateAccountUi();
            _ = ProcessQueueAsync();
        }

        private const string FolderIgnored = "ipatool ignored the folder of this account";

        /// <summary>
        /// Tries an empty folder: null when this ipatool uses the folder it is given, otherwise what is wrong. One that
        /// doesn't would read, replace or remove the session of the first account instead. The folder of a saved account
        /// can't tell, because it has been used before.
        /// </summary>
        private async Task<string> FolderProblemAsync()
        {
            var probe = Account.NewFolder();
            try
            {
                probe.Prepare();
                var r = await _tool.AuthInfo(probe);
                if (!r.Ok && !Errors.IsNotLoggedIn(r.Error)) return r.Error;
                return !r.Ok && Directory.Exists(Path.GetDirectoryName(probe.SessionFile)) ? null : FolderIgnored;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return ex.Message; }
            finally { AccountStore.TryDelete(probe); }
        }

        private DateTime _defaultVerified;

        /// <summary>
        /// The Apple ID signed in to ipatool's own folder when it isn't the one the list says (a terminal signed in there); null
        /// when it is, or nobody is (the command itself then says so). Asks ipatool only when the session file has changed.
        /// </summary>
        private async Task<string> TerminalSignedInAsync(Account account)
        {
            DateTime stamp;
            try { stamp = File.GetLastWriteTimeUtc(account.SessionFile); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { stamp = default; }
            if (stamp != default && stamp == _defaultVerified) return null;

            var email = EmailIn(await _tool.AuthInfo(account));
            if (email == null) return null;
            if (!SameEmail(email, account.Email)) return email;
            _defaultVerified = stamp;
            return null;
        }

        private static string EmailIn(ToolResult r) => r.Ok ? r.Last("email")?.Str("email") : null;

        private static bool SameEmail(string a, string b) => FavoritesStore.Key(a) == FavoritesStore.Key(b);

        /// <summary>ipatool's own folder is shared with the terminal, so another Apple ID can be signed in there by now.</summary>
        private async Task CheckDefaultAsync()
        {
            var account = _accounts.Default ?? new Account();
            var r = await _tool.AuthInfo(account);
            var saved = _accounts.Default;
            if (r.SignIn != account.SignIns || (saved != null && saved != account)) return; // signed in meanwhile

            var email = EmailIn(r);
            if (string.IsNullOrEmpty(email))
            {
                if (saved != null && Errors.IsNotLoggedIn(r.Error)) account.Expired = true;
                return;
            }

            if (_accounts.Find(email) is Account other && other != account)
            {
                if (saved != null) _accounts.Remove(account); // one entry per Apple ID, and that one has its own session
                return;
            }

            account.Email = email;
            account.Name = r.Last("email").Str("name");
            account.Country = account.Country ?? _settings.Country;
            account.Expired = false;
            if (saved == null) _accounts.Add(account);
        }

        private async Task CheckAccountAsync(Account account)
        {
            var r = await _tool.AuthInfo(account);
            if (r.SignIn != account.SignIns || !_accounts.All.Contains(account)) return;

            var email = EmailIn(r);
            if (SameEmail(email, account.Email))
            {
                account.Name = r.Last("email").Str("name");
                account.Expired = false;
            }
            else if (email != null || Errors.IsNotLoggedIn(r.Error)) account.Expired = true;
        }

        /// <summary>A folder with a session that accounts.json doesn't know, because that file was lost or never written.</summary>
        private async Task RecoverAsync(Account account)
        {
            var r = await _tool.AuthInfo(account);
            var email = EmailIn(r);
            if (string.IsNullOrEmpty(email)) return;
            if (_accounts.Find(email) != null)
            {
                AccountStore.TryDelete(account); // a second session of the same Apple ID
                return;
            }
            account.Email = email;
            account.Name = r.Last("email").Str("name");
            account.Country = _settings.Country;
            _accounts.Add(account);
        }

        private void SaveAccounts()
        {
            if (!_accounts.Save()) AppendLog(Loc.F("log_accounts_save_failed", AppPaths.AccountsFile));
        }

        /// <summary>Marks the Apple ID a command ran for (not the one in use now) when it failed because the session has ended.</summary>
        private void HandleToolError(ToolResult r)
        {
            var account = r.Account;
            if (!Errors.IsNotLoggedIn(r.Error) || account.Expired || r.SignIn != account.SignIns || !_accounts.All.Contains(account)) return;
            account.Expired = true;
            UpdateAccountUi();
            ShowToast(Loc.F("toast_session_expired", account.Email), ToastKind.Warning);
        }

        // ------------------------------------------------------------------ what the window shows

        private void UpdateAccountUi()
        {
            var account = _accounts.Active;
            AccountName.Text = account?.DisplayName ?? Loc.T("account_signed_out");
            AccountEmail.Text = account?.Email ?? Loc.T("account_signed_out_hint");
            AccountCard.ToolTip = account == null ? null : Loc.F("account_switch_tooltip", account.Email);
            System.Windows.Automation.AutomationProperties.SetName(AccountCard, account == null ? Loc.T("account_sign_in") : Loc.F("account_switch_tooltip", account.Email));
            AccountExpired.Visibility = account?.Expired == true ? Visibility.Visible : Visibility.Collapsed;
            AccountChevron.Visibility = account != null ? Visibility.Visible : Visibility.Collapsed;
            AvatarText.Text = account?.Initials ?? "?";
            AvatarCircle.Fill = _loggedIn ? (Brush)FindResource("AvatarBrush") : Brush("#363A4C");
            AccountButton.Visibility = _loggedIn ? Visibility.Collapsed : Visibility.Visible;
            AccountButton.Content = SearchLoginButton.Content = PurchaseSignIn.Content = Loc.T(account == null ? "account_sign_in" : "account_sign_in_again");
            SearchLoginText.Text = account == null ? Loc.T("search_login_banner") : Loc.F("toast_session_expired", account.Email);
            SearchLoginBanner.Visibility = _loggedIn ? Visibility.Collapsed : Visibility.Visible;

            DownloadJob.ShowAccounts = _accounts.All.Count > 1;
            foreach (var job in _jobs) job.RefreshAll();
            UpdateWaitingJobs();

            OnFavoritesAccountChanged();
            if (account == null || (_uiReady && (NavPurchases.IsChecked == true || NavDevice.IsChecked == true))) _ = ShowPurchasesAsync();
            else UpdatePurchaseUi();
        }

        /// <summary>Makes this the Apple ID in use. What is being downloaded goes on with the one it was started with.</summary>
        private void Use(Account account)
        {
            CloseVersions(); // its downloads would go to the new account
            ClearSelection(); // the apps ticked in the other account's list
            _accounts.SetActive(account);
            SaveAccounts();
            UseCountry(account?.Country);
            UpdateAccountUi();
        }

        /// <summary>Every Apple ID remembers its store country.</summary>
        private void UseCountry(string country)
        {
            if (string.IsNullOrEmpty(country) || country == _settings.Country) return;
            _settings.Country = country;
            _settings.Save();
            InitCountryPickers();
            if (_uiReady) _ = LoadChartsAsync();
        }

        private void AccountCard_Click(object sender, RoutedEventArgs e)
        {
            if (_accounts.All.Count == 0)
            {
                ShowLogin();
                return;
            }

            var menu = AccountMenu((UIElement)sender, PlacementMode.Top, _accounts.All, account =>
            {
                if (account != _accounts.Active)
                {
                    Use(account);
                    if (_loggedIn) ShowToast(Loc.F("toast_account_used", account.Email), ToastKind.Success);
                }
                if (account.Expired) ShowLogin(account);
            });
            menu.MinWidth = AccountCard.ActualWidth;
            var active = _accounts.Active;
            menu.Items.Add(MenuEntry(Loc.F("account_sign_out", active.Email), "\uE7E8", () => _ = SignOutAsync(active)));
            menu.IsOpen = true;
        }

        /// <summary>A menu of saved Apple IDs that ends with "Add another". The one in use has a check mark.</summary>
        private ContextMenu AccountMenu(UIElement target, PlacementMode placement, IEnumerable<Account> accounts, Action<Account> pick)
        {
            var menu = new ContextMenu { PlacementTarget = target, Placement = placement };
            foreach (var account in accounts)
            {
                var item = new MenuItem { Header = account, HeaderTemplate = (DataTemplate)FindResource("AccountItemTemplate"), Icon = account == _accounts.Active ? "\uE73E" : null };
                System.Windows.Automation.AutomationProperties.SetName(item, account.Email);
                item.Click += (s, e) => pick(account);
                menu.Items.Add(item);
            }
            if (menu.Items.Count > 0) menu.Items.Add(new Separator { Style = (Style)FindResource("MenuSeparator") });
            menu.Items.Add(MenuEntry(Loc.T("account_add"), "\uE710", () => ShowLogin(add: true)));
            return menu;
        }

        private static MenuItem MenuEntry(string text, string glyph, Action action)
        {
            var item = new MenuItem { Header = text, Icon = glyph };
            item.Click += (s, e) => action();
            return item;
        }

        // ------------------------------------------------------------------ downloads of an account

        private static bool IsFor(DownloadJob job, Account account) => SameEmail(job.Account, account.Email);

        /// <summary>Its Apple ID has to sign in again first. Trying anyway would fail every waiting app, one after the other.</summary>
        private bool WaitsForSignIn(DownloadJob job) => job.State == JobState.Queued && _accounts.Find(job.Account)?.Expired == true;

        private void UpdateWaitingJobs()
        {
            foreach (var job in _jobs)
            {
                job.NeedsSignIn = WaitsForSignIn(job);
                if (job.State == JobState.Queued)
                    job.StatusText = job.NeedsSignIn ? Loc.F("job_waiting_signin", job.Account) : job.RetryText ?? Loc.T("job_waiting");
            }
        }

        /// <summary>Opens the sign-in for the Apple ID this download waits for, which may not be the one in use.</summary>
        private void JobSignIn_Click(object sender, RoutedEventArgs e)
        {
            if (JobOf(sender) is DownloadJob job && _accounts.Find(job.Account) is Account account) ShowLogin(account);
        }

        private void JobOther_Click(object sender, RoutedEventArgs e)
        {
            if (!(JobOf(sender) is DownloadJob job)) return;
            AccountMenu((UIElement)sender, PlacementMode.Bottom, _accounts.All.Where(a => !IsFor(job, a)), account => RetryWith(job, account)).IsOpen = true;
        }

        /// <summary>Downloads it again with this Apple ID, and installs it when that was wanted. The Apple ID in use stays the same.</summary>
        private void RetryWith(DownloadJob job, Account account)
        {
            var install = job.InstallWhenDone || job.Install == InstallState.Failed;
            if (install && _device != null)
            {
                var device = _device;
                if (!MayUse(device, job)) return;
                job.Target = device;
            }

            account = account ?? _accounts.Active;
            if (account == null)
            {
                ShowLogin();
                return;
            }
            job.Account = account.Email;
            job.InstallWhenDone = install;
            RetryDownloads(job);
            if (account.Expired) ShowLogin(account);
        }

        private void CancelQueued(Func<DownloadJob, bool> which)
        {
            foreach (var job in _jobs.Where(j => j.State == JobState.Queued && which(j)).ToList()) CancelWaiting(job);
        }

        private void CancelWaiting(DownloadJob job)
        {
            job.State = JobState.Cancelled;
            job.StatusText = Loc.T("job_cancelled_short");
            JobEnded(job);
        }

        // ------------------------------------------------------------------ signing out

        private async Task SignOutAsync(Account account)
        {
            bool Busy()
            {
                if (!_jobs.Any(j => j.State == JobState.Running && IsFor(j, account))) return false;
                ShowToast(Loc.T("toast_running_wait"), ToastKind.Warning);
                return true;
            }

            if (Busy() || !Ask(Loc.F("signout_confirm", account.Email), Loc.T("signout_title"), danger: true) || Busy()) return; // one can start while the question is open

            CancelQueued(j => IsFor(j, account));
            if (account == _accounts.Active)
            {
                _purchasesCts?.Cancel();
                _purchasesFailed = true; // that list can belong to the next account, and is incomplete now
                CloseVersions();
            }
            account.Expired = true; // nothing starts with it any more

            string warning = null;
            if (account.IsDefault)
            {
                var r = await _tool.Revoke(account);
                if (!r.Ok) warning = r.Error;
            }
            else
            {
                // A command that was just stopped can hold its files for a moment.
                for (int i = 0; i < 10 && !AccountStore.TryDelete(account); i++) await Task.Delay(200);
                if (File.Exists(account.SessionFile))
                {
                    account.Expired = false;
                    UpdateAccountUi();
                    ShowToast(Loc.F("toast_delete_failed", account.Home), ToastKind.Error);
                    return;
                }

                // Nobody in the list stands for ipatool's own folder, but it can hold a session of the same Apple ID:
                // from a terminal, or from a sign-in with its phone number. That would bring it back at the next start.
                if (_accounts.Default == null)
                {
                    var own = new Account();
                    if (SameEmail(EmailIn(await _tool.AuthInfo(own)), account.Email))
                    {
                        var r = await _tool.Revoke(own);
                        if (!r.Ok) warning = r.Error;
                    }
                }
            }

            PurchaseCache.Delete(AppPaths.PurchasesDir, account.Email);
            _accounts.Remove(account);
            Use(_accounts.Active);
            ShowToast(warning == null ? Loc.T("toast_signed_out") : Loc.F("toast_signed_out_warn", warning), ToastKind.Info);
        }

        // ------------------------------------------------------------------ signing in

        private void AccountButton_Click(object sender, RoutedEventArgs e) => ShowLogin();

        private void ShowLogin_Click(object sender, RoutedEventArgs e) => ShowLogin();

        /// <param name="account">The saved account to sign in to again; by default the one in use.</param>
        /// <param name="add">Sign in to one more Apple ID instead.</param>
        private void ShowLogin(Account account = null, bool add = false)
        {
            _loginAdds = add && _accounts.All.Count > 0;
            _loginAccount = add ? null : account ?? _accounts.Active;
            SetLogin2fa(false);
            LoginEmail.Text = _loginAccount?.Email ?? (_loginAdds ? "" : _settings.LastEmail ?? "");
            LoginPassword.Clear();
            LoginErrorBox.Visibility = Visibility.Collapsed;
            LoginProgressPanel.Visibility = Visibility.Collapsed;
            LoginCountryPanel.Visibility = _loginAdds ? Visibility.Visible : Visibility.Collapsed;
            var stores = Itunes.Stores(_settings.Country);
            LoginCountryBox.ItemsSource = stores;
            LoginCountryBox.SelectedItem = stores.FirstOrDefault(s => s.Value == _settings.Country);
            OpenOverlay(LoginOverlay, null);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (string.IsNullOrEmpty(LoginEmail.Text)) LoginEmail.Focus();
                else LoginPassword.Focus();
            }), DispatcherPriority.Input);
        }

        private void SetLogin2fa(bool on)
        {
            _awaiting2fa = on;
            LoginCredPanel.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            Login2faPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            LoginBackButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            SetLoginTexts();
            Login2faCode.Text = "";
            if (on) Dispatcher.BeginInvoke(new Action(() => Login2faCode.Focus()), DispatcherPriority.Input);
        }

        private void SetLoginTexts()
        {
            LoginSubmitText.Text = Loc.T(_awaiting2fa ? "login_verify" : "login_submit");
            LoginTitle.Text = Loc.T(_awaiting2fa ? "login_2fa_title" : _loginAdds ? "login_title_add" : _loginAccount != null ? "login_title_again" : "login_title");
            LoginSubtitle.Text = _awaiting2fa ? Loc.F("login_2fa_subtitle", LoginEmail.Text.Trim()) : Loc.T(_loginAdds ? "login_subtitle_add" : "login_subtitle");
        }

        private void SetLoginBusy(bool busy, bool verifying = false)
        {
            LoginSubmit.IsEnabled = !busy;
            LoginSpinner.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            LoginEmail.IsEnabled = LoginPassword.IsEnabled = Login2faCode.IsEnabled = LoginCountryBox.IsEnabled = LoginBackButton.IsEnabled = !busy;
            LoginProgressPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;

            if (!busy)
            {
                _loginTimer.Stop();
                return;
            }

            LoginErrorBox.Visibility = Visibility.Collapsed;
            _loginVerifying = verifying;
            _loginFirstRun = !verifying && !AppPaths.IpaToolCacheReady();
            _loginStarted = DateTime.UtcNow;
            UpdateLoginProgress();
            _loginTimer.Start();
        }

        /// <summary>
        /// ipatool prints nothing between "preparing authentication" and the result, so the
        /// status is picked from the elapsed time, and the elapsed time shows the app is still working.
        /// </summary>
        private void UpdateLoginProgress()
        {
            var elapsed = DateTime.UtcNow - _loginStarted;
            LoginElapsedText.Text = $"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";

            string key;
            // The 2FA call runs a full ipatool login again, so it gets the same allowance.
            if (elapsed.TotalSeconds >= 180) key = "login_stage_slow";
            else if (_loginVerifying) key = "login_busy_code";
            else if (elapsed.TotalSeconds < 8) key = "login_busy";
            else key = _loginFirstRun ? "login_stage_download" : "login_stage_setup";
            LoginStatusText.Text = Loc.T(key);
        }

        private void ShowLoginError(string text)
        {
            LoginErrorText.Text = text;
            LoginErrorBox.Visibility = Visibility.Visible;
        }

        private void LoginField_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) LoginSubmit_Click(sender, e);
        }

        private void LoginBack_Click(object sender, RoutedEventArgs e)
        {
            SetLogin2fa(false);
            LoginErrorBox.Visibility = Visibility.Collapsed;
        }

        private void LoginClose_Click(object sender, RoutedEventArgs e)
        {
            var running = !LoginSubmit.IsEnabled;
            _loginCts?.Cancel();
            _loginCts = null;
            SetLoginBusy(false);
            LoginPassword.Clear();
            CloseOverlay(LoginOverlay);
            // While ipatool is still ending, the folder is deleted by the one who waits for it (LoginSubmit_Click).
            if (!running && _newFolder != null) AccountStore.TryDelete(_newFolder);
            _newFolder = null;
        }

        private async void LoginSubmit_Click(object sender, RoutedEventArgs e)
        {
            if (!LoginSubmit.IsEnabled) return;
            var email = LoginEmail.Text.Trim();
            var password = LoginPassword.Password;
            var code = _awaiting2fa ? Login2faCode.Text.Trim() : null;

            if (email.Length == 0) { ShowLoginError(Loc.T("login_need_email")); LoginEmail.Focus(); return; }
            if (password.Length == 0) { SetLogin2fa(false); ShowLoginError(Loc.T("login_need_password")); LoginPassword.Focus(); return; }
            if (_awaiting2fa && !Regex.IsMatch(code, @"^\d{6}$")) { ShowLoginError(Loc.T("login_need_code")); Login2faCode.Focus(); return; }

            var cts = _loginCts = new CancellationTokenSource();
            SetLoginBusy(true, _awaiting2fa);

            var target = _accounts.TargetFor(email);
            var isNew = !target.IsDefault && !_accounts.All.Contains(target);
            if (isNew) target = _newFolder = _newFolder ?? target;

            var r = await SignInAsync(target, email, password, code, cts.Token);
            if (cts != _loginCts || r.Cancelled)
            {
                if (isNew) AccountStore.TryDelete(target);
                return; // the window was closed, and may be open again for another sign-in
            }
            SetLoginBusy(false);

            if (r.HasMessage("2FA code is required"))
            {
                SetLogin2fa(true);
                return;
            }

            var ok = r.Events.LastOrDefault(ev => ev.Bool("success") == true && !string.IsNullOrEmpty(ev.Str("email")));
            if (!r.Ok || ok == null)
            {
                ShowLoginError(Errors.Friendly(r.Error ?? Loc.T("login_failed")));
                if (_awaiting2fa) Login2faCode.SelectAll();
                return;
            }

            _newFolder = null;
            _settings.LastEmail = email;
            _settings.Save();
            LoginPassword.Clear();
            CloseOverlay(LoginOverlay);

            var account = Adopt(target, ok.Str("name"), ok.Str("email"), _loginAdds ? (LoginCountryBox.SelectedItem as StoreCountry)?.Value : null);
            // Signing in again to an account that isn't in use, for its waiting downloads, doesn't make it the one in use.
            Use(_loginAccount == null || account != _loginAccount ? account : _accounts.Active);
            ShowToast(Loc.F("toast_signed_in", account.Email), ToastKind.Success);
            _ = ProcessQueueAsync();
        }

        /// <summary>
        /// Runs `auth login` in the account's folder, after making sure that this ipatool uses it. One that doesn't would
        /// replace the session of the first account.
        /// </summary>
        private async Task<ToolResult> SignInAsync(Account account, string email, string password, string code, CancellationToken ct)
        {
            ToolResult Failed(string error) => new ToolResult { ExitCode = -1, Account = account, PlainOutput = { error } };
            if (account.IsDefault) return await _tool.Login(account, email, password, code, ct);
            try { account.Prepare(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return Failed(ex.Message); }

            var problem = await FolderProblemAsync();
            if (ct.IsCancellationRequested) return new ToolResult { Cancelled = true, Account = account };
            return problem != null ? Failed(problem) : await _tool.Login(account, email, password, code, ct);
        }

        /// <summary>
        /// Saves the account that has just signed in, and returns its entry. Apple says which Apple ID it is, which can be
        /// another email than the one that was typed; there is always one entry per Apple ID.
        /// </summary>
        private Account Adopt(Account target, string name, string email, string country)
        {
            target = _accounts.All.FirstOrDefault(a => a.Id == target.Id) ?? target; // a check that ran meanwhile can have saved it
            if (_accounts.Find(email) is Account known && known != target)
            {
                if (_accounts.All.Contains(target)) _accounts.Remove(target);
                // The session that was just made is known to work, the saved one isn't: Apple can have ended it.
                var spare = new Account { Id = known.Id };
                _accounts.Move(known, target.Id);
                // Not under a running download; the next start deletes what is left. ipatool's own folder always stays.
                if (!_jobs.Any(j => j.State == JobState.Running && IsFor(j, known))) AccountStore.TryDelete(spare);
                target = known;
            }

            target.Email = email;
            target.Name = name;
            target.Country = country ?? target.Country ?? _settings.Country;
            target.Expired = false;
            target.SignIns++;
            if (!_accounts.All.Contains(target)) _accounts.Add(target);
            return target;
        }
    }
}
