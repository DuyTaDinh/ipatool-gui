using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IpaToolGui.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.Win32;

namespace IpaToolGui
{
    public partial class MainWindow : Window
    {
        private enum ToastKind { Info, Success, Warning, Error }

        private static readonly Regex Percent = new Regex(@"(\d{1,3})\s*%", RegexOptions.Compiled);
        private static readonly Regex Paren = new Regex(@"\(([^()]*)\)", RegexOptions.Compiled);
        /// <summary>apps.apple.com/vn/app/name/id6766077304 (also itunes.apple.com and links without a country).</summary>
        private static readonly Regex StoreLinkPattern = new Regex(
            @"(?:apps|itunes)\.apple\.com/(?:(?<cc>[a-z]{2})/)?(?:[^\s?#]*/)?id(?<id>\d{6,})", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BundlePattern = new Regex(@"^[A-Za-z0-9\-_]+(\.[A-Za-z0-9\-_]+)+$", RegexOptions.Compiled);
        private const int ChartSize = 24;

        private readonly AppSettings _settings = AppSettings.Load();
        private readonly IpaTool _tool;
        private readonly ObservableCollection<AppItem> _searchItems = new ObservableCollection<AppItem>();
        /// <summary>Top free apps, shown on the Search page until something is searched.</summary>
        private readonly ObservableCollection<AppItem> _chartItems = new ObservableCollection<AppItem>();
        private readonly FavoritesStore _favorites = FavoritesStore.Load();
        private readonly ObservableCollection<AppItem> _favoriteItems = new ObservableCollection<AppItem>();
        /// <summary>Account key the Favorites list was built for (null when signed out).</summary>
        private string _favoritesAccount;
        private bool _favoritesLoaded;
        private bool _favoritesRefreshed;
        private string _favoriteSort = "recent";
        private CancellationTokenSource _favoritesCts;
        private readonly ObservableCollection<DownloadJob> _jobs = new ObservableCollection<DownloadJob>();
        /// <summary>IPA files the user removed from the list this session, so a folder rescan doesn't bring them back.</summary>
        private readonly HashSet<string> _dismissedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex IpaFileName = new Regex(@"^(.+)_(\d+)_([^_]+)\.(ipa|pkg)$", RegexOptions.IgnoreCase);
        private readonly ObservableCollection<VersionItem> _versions = new ObservableCollection<VersionItem>();
        private readonly DispatcherTimer _toastTimer;
        private readonly DispatcherTimer _toastReady = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        private Point _mouseAtToast;
        private readonly DispatcherTimer _loginTimer;

        private bool _queueRunning;
        private bool _updating;
        private bool _uiReady;
        private bool _applyingSettings;
        /// <summary>The window is closing: finished work must not start the next job.</summary>
        private bool _closing;
        private CancellationTokenSource _versionsCts;
        private AppItem _versionsApp;
        private Account _versionsAccount;
        /// <summary>The device the list of versions was opened for.</summary>
        private DeviceInfo _versionsDevice;
        private AppItem _detailApp;
        /// <summary>The store is being asked about this one. The details can be refreshed for other reasons meanwhile.</summary>
        private AppItem _detailLookup;
        private ReleaseInfo _guiRelease;

        // Texts built from a key + arguments, rebuilt when the language changes.
        private string _toolStatusKey = "tool_status_checking";
        private object _toolStatusArg;
        private Func<string> _searchInfo;
        private Func<string> _versionsInfo;

        public MainWindow()
        {
            Loc.Instance.SetLanguage(_settings.Language);
            ThemeManager.Apply(_settings.Theme);

            InitializeComponent();

            _tool = new IpaTool(account => account.IsDefault ? _settings.GetPassphrase() : account.ReadPassphrase());
            _tool.Output += line => Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));

            SearchResults.ItemsSource = _searchItems;
            ChartResults.ItemsSource = _chartItems;
            InitPurchases();
            InitDevice();
            FavoriteResults.ItemsSource = _favoriteItems;
            CollectionViewSource.GetDefaultView(_favoriteItems).Filter = o => FavoriteMatchesFilter(o as AppItem);
            ApplyFavoriteView();
            DownloadList.ItemsSource = _jobs;
            DownloadView.Filter = o => o is DownloadJob job && (MatchesText(job.App, DownloadFilterBox.Text) || Contains(Path.GetFileName(job.OutputPath), DownloadFilterBox.Text));
            VersionsList.ItemsSource = _versions;
            _jobs.CollectionChanged += (s, e) => UpdateDownloadBadge();
            InitQueueStore();

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                Toast.IsHitTestVisible = false; // it is still there when it is faded out, and would swallow clicks
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(250));
                fade.Completed += (a, b) =>
                {
                    if (!_toastTimer.IsEnabled) ToastView.Visibility = Visibility.Collapsed; // and Tab would stop at its button
                };
                Toast.BeginAnimation(OpacityProperty, fade);
            };

            _toastReady.Tick += (s, e) =>
            {
                _toastReady.Stop();
                Toast.IsHitTestVisible = _toastTimer.IsEnabled && ToastView.Visibility == Visibility.Visible;
            };

            _loginTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _loginTimer.Tick += (s, e) => UpdateLoginProgress();

            PreviewKeyDown += Window_PreviewKeyDown;
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            Closed += (s, e) => SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;

            if (AppPaths.IsCustomRoot) SetupPathCheck.IsChecked = false; // a trial must not change the real Start menu and PATH
            FillLanguages();
            foreach (var box in new[] { LanguageBox, CountryBox }) box.PreviewMouseWheel += ClosedList_PreviewMouseWheel;
            ApplySettingsToUi();
            UpdateAccountUi();
            if (_accounts.All.Count == 0) AccountEmail.Text = Loc.T("account_checking");
            SetLoginTexts();
            ApplyLanguageTexts();
        }

        private static string AppVersion =>
            Assembly.GetExecutingAssembly().GetName().Version is Version v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";

        // =====================================================================
        // Startup
        // =====================================================================

        private void Window_SourceInitialized(object sender, EventArgs e) => ThemeManager.ApplyTitleBar(this);

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            AppendLog(Loc.F("log_started", AppVersion, AppPaths.Root));
            Updater.CleanupOldFiles();
            AfterGuiUpdate();
            DeviceTools.CleanupLeftovers();
            RefreshStartMenuShortcut();
            DeployCliCommand();
            _uiReady = true;
            ScanDownloadFolder();
            if (_favorites.LoadError != null)
            {
                AppendLog(Loc.F("log_fav_load_failed", _favorites.LoadError));
                ShowToast(Loc.T("toast_fav_load_failed"), ToastKind.Warning);
            }

            if (_accounts.LoadError != null) AppendLog(Loc.F("log_accounts_load_failed", _accounts.LoadError));

            UpdateDeviceUi();
            _deviceTimer.Start();
            _ = PollDeviceAsync();
            _ = LoadChartsAsync();

            if (!_tool.IsInstalled)
            {
                await RunSetupAsync();
                OfferRestoredQueue();
            }
            else
            {
                UpdateToolVersionUi();
                await RefreshAccountsAsync();
                OfferRestoredQueue(); // not after an ipatool update, which can take long: a download waits for it by itself
                if (_settings.AutoUpdate) await CheckForUpdatesAsync(auto: true);
                else SetToolStatus("tool_status_autooff", "#6B7086");
            }

            if (_settings.AutoUpdate) await CheckGuiUpdateAsync(auto: true);
        }

        private void ApplySettingsToUi()
        {
            _applyingSettings = true;
            try
            {
                FolderRow.Hint = _settings.DownloadFolder;
                InitCountryPickers();
                AutoPurchaseCheck.IsChecked = _settings.AutoPurchase;
                AutoUpdateCheck.IsChecked = _settings.AutoUpdate;
                DeleteAfterCheck.IsChecked = _settings.DeleteAfterInstall;
                AddToPathCheck.IsChecked = ToolOnPath();
                LanguageBox.SelectedValue = Loc.Languages.Any(l => l.Code == _settings.Language) ? _settings.Language : Loc.Auto;
                SelectPill(ThemePanel, ThemeManager.Mode);
            }
            finally
            {
                _applyingSettings = false;
            }
        }

        private static void SelectPill(Panel panel, string tag)
        {
            foreach (var rb in panel.Children.OfType<RadioButton>())
                rb.IsChecked = (rb.Tag as string) == tag;
        }

        /// <summary>Binds a TextBlock to a localized string so it follows language changes.</summary>
        private static void Bind(TextBlock tb, string key) =>
            tb.SetBinding(TextBlock.TextProperty, new Binding("[" + key + "]") { Source = Loc.Instance, Mode = BindingMode.OneWay });

        /// <summary>Re-renders texts that are built in code (with arguments) after a language change.</summary>
        private void ApplyLanguageTexts()
        {
            DownloadFolderInfo.Text = Loc.F("downloads_saving_to", _settings.DownloadFolder);
            AboutRow.Title = "IPA Tool GUI " + AppVersion;
            UpdateGuiUpdateText();
            if (_uiReady) UpdateAccountUi();
            UpdateToolVersionUi();
            SetToolStatusText();
            SetLoginTexts();
            UpdatePurchaseUi();
            UpdateDeviceUi();
            UpdateChartTitle();
            if (_searchInfo != null) SearchResultInfo.Text = _searchInfo();
            if (_versionsInfo != null) VersionsInfo.Text = _versionsInfo();

            foreach (var item in _searchItems.Concat(_chartItems).Concat(_purchaseItems).Concat(_favoriteItems)) item.RefreshAll();
            UpdateFavoriteUi();
            foreach (var job in _jobs) job.RefreshAll();
            UpdateDownloadUi();
            foreach (var v in _versions) v.RefreshAll();
            if (_detailApp != null && DetailOverlay.Visibility == Visibility.Visible) _ = ShowDetailAsync(_detailApp);
        }

        // =====================================================================
        // Appearance
        // =====================================================================

        /// <summary>Every language in its own words, so that nobody gets stuck in one they can't read.</summary>
        private void FillLanguages()
        {
            var auto = new ComboBoxItem { Tag = Loc.Auto };
            auto.SetBinding(ContentControl.ContentProperty, new Binding("[appearance_auto]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
            LanguageBox.SelectedValuePath = "Tag";
            LanguageBox.Items.Add(auto);
            foreach (var l in Loc.Languages) LanguageBox.Items.Add(new ComboBoxItem { Tag = l.Code, Content = l.NativeName });
        }

        /// <summary>The wheel scrolls the page. A closed list that was used last would take it and change its value unnoticed.</summary>
        private void ClosedList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (((ComboBox)sender).IsDropDownOpen) return;
            e.Handled = true;
            PageSettings.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
        }

        private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_applyingSettings || !IsLoaded) return;
            var code = LanguageBox.SelectedValue as string ?? Loc.Auto;
            _settings.Language = code;
            _settings.Save();
            Loc.Instance.SetLanguage(code);
            ApplyLanguageTexts();
        }

        private void Theme_Checked(object sender, RoutedEventArgs e)
        {
            if (_applyingSettings || !IsLoaded) return;
            var mode = (sender as RadioButton)?.Tag as string ?? ThemeManager.System;
            _settings.Theme = mode;
            _settings.Save();
            ThemeManager.Apply(mode);
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (ThemeManager.Mode != ThemeManager.System) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ThemeManager.SystemPrefersDark() != ThemeManager.IsDark) ThemeManager.Apply(ThemeManager.System);
            }));
        }

        // =====================================================================
        // First run
        // =====================================================================

        private async Task RunSetupAsync()
        {
            OpenOverlay(SetupOverlay, null);
            _ = Dispatcher.BeginInvoke(new Action(() => SetupPathCheck.Focus()), DispatcherPriority.Input); // also on "Retry", when its button disappears
            SetupErrorBox.Visibility = Visibility.Collapsed;
            SetupButtons.Visibility = Visibility.Collapsed;
            SetupProgress.IsIndeterminate = true;
            SetupText.Text = Loc.T("setup_finding");
            _tool.Updating = true;
            try
            {
                var rel = await Updater.GetLatestAsync();
                SetupText.Text = Loc.F("setup_downloading", rel.Version, Updater.Arch);
                await Updater.InstallAsync(rel, new Progress<double>(p =>
                {
                    SetupProgress.IsIndeterminate = p < 0;
                    if (p >= 0) SetupProgress.Value = p * 100;
                }));
                _tool.Updating = false;
                CloseOverlay(SetupOverlay);
                UpdateToolVersionUi();
                SetToolStatus("tool_status_latest", "#3DD68C");
                ShowToast(Loc.F("toast_installed", rel.Version), ToastKind.Success);
                AppendLog(Loc.F("log_installed", rel.Version, AppPaths.BinDir));
                if (SetupPathCheck.IsChecked == true) SetToolOnPath(true, quiet: true);
                await RefreshAccountsAsync();
            }
            catch (Exception ex)
            {
                _tool.Updating = false;
                SetupProgress.IsIndeterminate = false;
                SetupProgress.Value = 0;
                SetupText.Text = Loc.T("setup_failed");
                SetupErrorText.Text = ex.Message;
                SetupErrorBox.Visibility = Visibility.Visible;
                SetupButtons.Visibility = Visibility.Visible;
                AppendLog(Loc.F("log_install_error", ex));
            }
        }

        private async void SetupRetry_Click(object sender, RoutedEventArgs e) => await RunSetupAsync();

        private async void SetupPickExe_Click(object sender, RoutedEventArgs e)
        {
            if (_tool.RunningCount > 0)
            {
                ShowToast(Loc.T("toast_busy"), ToastKind.Warning);
                return;
            }

            var dlg = new OpenFileDialog { Title = Loc.T("pick_dialog_title"), Filter = "ipatool (*.exe)|*.exe" };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                var version = Updater.InstallFromFile(dlg.FileName);
                var firstRun = SetupOverlay.Visibility == Visibility.Visible;
                CloseOverlay(SetupOverlay);
                UpdateToolVersionUi();
                SetToolStatus("tool_status_custom", "#F5A524");
                ShowToast(Loc.F("toast_using", version), ToastKind.Success);
                if (firstRun && SetupPathCheck.IsChecked == true) SetToolOnPath(true, quiet: true);
                await RefreshAccountsAsync();
            }
            catch (Exception ex)
            {
                ShowToast(Loc.T("pick_invalid_title") + ": " + ex.Message, ToastKind.Error);
            }
        }

        // =====================================================================
        // ipatool updates
        // =====================================================================

        private void UpdateToolVersionUi()
        {
            var v = Updater.InstalledVersion();
            ToolVersionText.Text = v == null ? Loc.T("tool_not_installed") : "ipatool " + v;
            SetToolStatusText();
        }

        private void SetToolStatus(string key, string color, object arg = null)
        {
            _toolStatusKey = key;
            _toolStatusArg = arg;
            SetToolStatusText();
            ToolStatusDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        private void SetToolStatusText()
        {
            ToolStatusText.Text = Loc.F(_toolStatusKey, _toolStatusArg);
            ToolRow.Hint = Updater.InstalledVersion() is string v ? v + "  ·  " + ToolStatusText.Text : Loc.T("tool_not_installed");
        }

        private void ToolMenu_Click(object sender, RoutedEventArgs e) => OpenMenu(sender,
            ("ipatool_open_folder", "\uE8B7", () => OpenToolFolder_Click(null, null)),
            ("ipatool_pick", "\uE8E5", () => SetupPickExe_Click(null, null)),
            ("ipatool_notes", "\uE8A7", () => OpenPath(Updater.ReleasesPage)));

        private void SessionMenu_Click(object sender, RoutedEventArgs e) => OpenMenu(sender,
            ("session_copy", "\uE8C8", () => CopyPassphrase_Click(null, null)),
            ("session_other", "\uE8D7", () => ShowPassphraseEdit_Click(null, null)));

        private void AboutMenu_Click(object sender, RoutedEventArgs e) => OpenMenu(sender,
            ("about_project", "\uE8A7", () => OpenPath(Updater.GuiRepoUrl)),
            ("about_ipatool_repo", "\uE8A7", () => OpenPath("https://github.com/" + Updater.Repo)));

        private async void CheckUpdate_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesAsync(auto: false);

        private async Task CheckForUpdatesAsync(bool auto)
        {
            if (_updating) return;
            _updating = true;
            UpdateNowButton.IsEnabled = false;
            SetToolStatus("tool_status_checking", "#6B7086");
            try
            {
                var rel = await Updater.GetLatestAsync();
                var installed = Updater.InstalledVersion();

                if (!Updater.IsNewer(rel.Version, installed))
                {
                    SetToolStatus("tool_status_latest", "#3DD68C");
                    if (!auto) ShowToast(Loc.F("toast_latest", installed), ToastKind.Success);
                    return;
                }

                if (_tool.RunningCount > 0)
                {
                    SetToolStatus("tool_status_available", "#F5A524", rel.Version);
                    ShowToast(Loc.F("toast_update_later", rel.Version), ToastKind.Info);
                    return;
                }

                SetToolStatus("tool_status_updating", "#5B78FF", rel.Version);
                UpdateProgress.Visibility = Visibility.Visible;
                UpdateProgress.IsIndeterminate = true;
                _tool.Updating = true;
                try
                {
                    await Updater.InstallAsync(rel, new Progress<double>(p =>
                    {
                        UpdateProgress.IsIndeterminate = p < 0;
                        if (p >= 0) UpdateProgress.Value = p * 100;
                    }));
                }
                finally
                {
                    _tool.Updating = false;
                }

                UpdateToolVersionUi();
                SetToolStatus("tool_status_latest", "#3DD68C");
                ShowToast(Loc.F("toast_updated", installed, rel.Version), ToastKind.Success);
                AppendLog(Loc.F("toast_updated", installed, rel.Version));
                await RefreshAccountsAsync(); // does the new version still keep the Apple IDs apart?
            }
            catch (Exception ex)
            {
                SetToolStatus("tool_status_failed", "#E0484E");
                AppendLog(Loc.F("log_update_error", ex.Message));
                if (!auto) ShowToast(Loc.F("toast_check_failed", ex.Message), ToastKind.Error);
            }
            finally
            {
                _updating = false;
                UpdateNowButton.IsEnabled = true;
                UpdateProgress.Visibility = Visibility.Collapsed;
            }
        }

        private void OpenToolFolder_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(AppPaths.BinDir);
            OpenPath(AppPaths.BinDir);
        }

        // =====================================================================
        // GUI updates (this app's own GitHub releases; installed when the user asks, see MainWindow.SelfUpdate.cs)
        // =====================================================================

        private async Task CheckGuiUpdateAsync(bool auto)
        {
            try
            {
                var rel = await Updater.GetLatestGuiAsync();
                if (rel == null)
                {
                    if (!auto) ShowToast(Loc.T("toast_gui_none"), ToastKind.Info);
                    return;
                }

                if (Updater.IsNewer(rel.Version, AppVersion))
                {
                    _guiRelease = rel;
                    UpdateGuiUpdateText();
                    GuiUpdateBanner.Visibility = Visibility.Visible;
                    ShowToast(Loc.F("toast_gui_new", rel.Version), ToastKind.Info);
                }
                else if (!auto)
                {
                    ShowToast(Loc.F("toast_gui_latest", AppVersion), ToastKind.Success);
                }
            }
            catch (Exception ex)
            {
                if (!auto) ShowToast(Loc.F("toast_gui_failed", ex.Message), ToastKind.Error);
            }
        }

        private async void CheckGuiUpdate_Click(object sender, RoutedEventArgs e) => await CheckGuiUpdateAsync(auto: false);

        // =====================================================================
        // Navigation
        // =====================================================================

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (PageSearch == null) return; // during InitializeComponent
            PageSearch.Visibility = NavSearch.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageFavorites.Visibility = NavFavorites.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PagePurchases.Visibility = NavPurchases.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageDevice.Visibility = NavDevice.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageDownloads.Visibility = NavDownloads.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageLog.Visibility = NavLog.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageSettings.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            PlaceToast();
            if (NavLog.IsChecked == true) LogBox.ScrollToEnd();
            if (NavDownloads.IsChecked == true && _uiReady) ScanDownloadFolder();
            if (NavFavorites.IsChecked == true && _uiReady) _ = RefreshFavoritesAsync();
            if ((NavPurchases.IsChecked == true || NavDevice.IsChecked == true) && _uiReady)
            {
                if (NavDevice.IsChecked == true) PurchasePlatformAll.IsChecked = true; // its numbers are about every app
                UpdatePurchaseUi();
                _ = ShowPurchasesAsync();
            }
            // Every page with apps compares them with the device.
            if (_uiReady && NavLog.IsChecked != true && NavSettings.IsChecked != true) _ = RefreshDeviceAsync();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Tab && OverlayOpen && (Keyboard.FocusedElement == null || Keyboard.FocusedElement == this))
            {
                // What had the keyboard was hidden or disabled, so it fell to the window, and Tab would go on behind the overlay.
                // Not done before Tab is pressed: a second Enter after the password must not land on "Cancel".
                FocusOverlay();
                e.Handled = true;
                return;
            }
            if (e.Key != Key.Escape)
            {
                e.Handled = HandleShortcut(e.Key);
                return;
            }
            if (DetailOverlay.Visibility == Visibility.Visible) { CloseDetail(); e.Handled = true; }
            else if (VersionsOverlay.Visibility == Visibility.Visible) { CloseVersions(); e.Handled = true; }
            else if (LoginOverlay.Visibility == Visibility.Visible) { LoginClose_Click(sender, e); e.Handled = true; }
        }

        // ------------------------------------------------------------------ overlays

        private bool OverlayOpen => new UIElement[] { DetailOverlay, VersionsOverlay, LoginOverlay, SetupOverlay }.Any(o => o.Visibility == Visibility.Visible);
        /// <summary>What had the keyboard before the first overlay was opened.</summary>
        private IInputElement _focusBefore;

        /// <param name="first">Gets the keyboard; null when the caller takes care of it.</param>
        private void OpenOverlay(UIElement overlay, UIElement first)
        {
            if (overlay.Visibility == Visibility.Visible) return;
            if (!OverlayOpen) _focusBefore = FocusManager.GetFocusedElement(this);
            if (overlay == LoginOverlay || overlay == SetupOverlay) HideToastButton(); // it leads to a page behind them
            overlay.Visibility = Visibility.Visible;
            if (first != null) Dispatcher.BeginInvoke(new Action(() => first.Focus()), DispatcherPriority.Input);
        }

        private void CloseOverlay(UIElement overlay)
        {
            if (overlay.Visibility != Visibility.Visible) return;
            overlay.Visibility = Visibility.Collapsed;
            if (OverlayOpen)
            {
                FocusOverlay();
                return;
            }
            // The button that opened it can be gone by now. Without a place to go on, Tab would start at the top of the window.
            var before = _focusBefore as UIElement;
            _focusBefore = null;
            if (before?.IsVisible != true || !before.Focus())
                new[] { NavSearch, NavFavorites, NavPurchases, NavDevice, NavDownloads, NavLog, NavSettings }.First(n => n.IsChecked == true).Focus();
        }

        /// <summary>Puts the keyboard into the overlay on top, on something that is always there.</summary>
        private void FocusOverlay()
        {
            if (SetupOverlay.Visibility == Visibility.Visible) SetupPathCheck.Focus();
            else if (LoginOverlay.Visibility == Visibility.Visible)
            {
                var box = Login2faPanel.Visibility == Visibility.Visible ? Login2faCode : LoginEmail;
                (box.IsEnabled ? (UIElement)box : LoginCancel).Focus();
            }
            else if (VersionsOverlay.Visibility == Visibility.Visible) VersionsCloseButton.Focus();
            else if (DetailOverlay.Visibility == Visibility.Visible) DetailScroll.Focus();
        }

        /// <summary>Ctrl+1..7 = pages, Ctrl+F = the page's search or filter box, F5 = refresh the page.</summary>
        private bool HandleShortcut(Key key)
        {
            if (OverlayOpen) return false;

            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                var pages = new[] { NavSearch, NavFavorites, NavPurchases, NavDevice, NavDownloads, NavLog, NavSettings };
                var index = key >= Key.D1 && key <= Key.D9 ? key - Key.D1 : -1;
                if (index >= 0 && index < pages.Length) { pages[index].IsChecked = true; return true; }
                if (key != Key.F) return false;

                var box = NavFavorites.IsChecked == true ? FavoriteFilterBox : NavPurchases.IsChecked == true ? PurchaseFilterBox
                    : NavDownloads.IsChecked == true && _jobs.Count > 0 ? DownloadFilterBox : SearchBox;
                if (box == SearchBox) NavSearch.IsChecked = true;
                Dispatcher.BeginInvoke(new Action(() => { box.Focus(); box.SelectAll(); }), DispatcherPriority.Input);
                return true;
            }

            if (key != Key.F5 || Keyboard.Modifiers != ModifierKeys.None) return false;
            if (NavSearch.IsChecked == true) _ = SearchBox.Text.Trim().Length > 0 ? SearchAsync() : LoadChartsAsync();
            else if (NavFavorites.IsChecked == true) _ = RefreshFavoritesAsync(force: true);
            else if (NavPurchases.IsChecked == true && PurchaseLoadButton.IsEnabled) PurchaseLoad_Click(this, null);
            else if (NavDevice.IsChecked == true) _ = PollDeviceAsync(Poll.User);
            else if (NavDownloads.IsChecked == true) ScanDownloadFolder();
            return true;
        }

        private string SelectedPill(string group) =>
            FindChildren<RadioButton>(this).FirstOrDefault(r => r.GroupName == group && r.IsChecked == true)?.Tag as string ?? "";

        private string SearchPlatform => SelectedPill("SearchPlatform");
        private int SearchLimit => int.TryParse(SelectedPill("SearchLimit"), out var n) ? n : 10;
        private string PurchasePlatform => SelectedPill("PurchasePlatform");

        private static IEnumerable<T> FindChildren<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is T t) yield return t;
                foreach (var nested in FindChildren<T>(child)) yield return nested;
            }
        }

        // =====================================================================
        // Search
        // =====================================================================

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) _ = SearchAsync();
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e) => await SearchAsync();

        private async Task SearchAsync()
        {
            var q = SearchBox.Text.Trim();
            if (q.Length == 0) { SearchBox.Focus(); return; }
            if (!SearchButton.IsEnabled) return;

            var platform = SearchPlatform;
            var lookupCountry = _settings.Country;
            SearchErrorBanner.Visibility = Visibility.Collapsed;
            SearchResultInfo.Visibility = Visibility.Collapsed;

            // A pasted App Store link: use its App ID, and its store country for this lookup.
            var link = StoreLinkPattern.Match(q);
            if (link.Success)
            {
                q = link.Groups["id"].Value;
                if (link.Groups["cc"].Success) lookupCountry = link.Groups["cc"].Value.ToLowerInvariant();
                if (Regex.IsMatch(link.Value + SearchBox.Text, @"[?&](mt=12|platform=mac)", RegexOptions.IgnoreCase)) platform = "macos";
            }

            bool isId = Regex.IsMatch(q, @"^(id)?\d{6,}$", RegexOptions.IgnoreCase);
            bool isBundle = !isId && BundlePattern.IsMatch(q);

            SetSearchBusy(true);
            _searchItems.Clear();
            SearchEmpty.Visibility = ChartPanel.Visibility = Visibility.Collapsed;
            try
            {
                var items = new List<AppItem>();
                if (isId)
                {
                    var id = long.Parse(Regex.Replace(q, @"\D", ""));
                    items.Add(await Itunes.LookupIdAsync(id, lookupCountry, platform) ?? new AppItem { Id = id, Platform = platform });
                    _searchInfo = () => Loc.F("search_info_id", id);
                }
                else if (isBundle)
                {
                    items.Add(await Itunes.LookupBundleAsync(q, _settings.Country, platform) ?? new AppItem { BundleId = q, Platform = platform });
                    _searchInfo = () => Loc.F("search_info_bundle", q);
                }
                else if (!_loggedIn)
                {
                    items = await Itunes.SearchAsync(q, _settings.Country, platform, SearchLimit);
                    var count = items.Count;
                    var country = (_settings.Country ?? "us").ToUpperInvariant();
                    _searchInfo = () => Loc.F("search_info_public", count, q, country);
                }
                else
                {
                    var r = await _tool.Search(_accounts.Active, q, platform, SearchLimit);
                    if (r.Ok)
                    {
                        items = (r.Last("apps")?.Objects("apps") ?? Enumerable.Empty<Dictionary<string, object>>())
                            .Select(a => FromIpaTool(a, platform)).ToList();
                        var count = items.Count;
                        _searchInfo = () => Loc.F("search_info_results", count, q);
                    }
                    else
                    {
                        HandleToolError(r);
                        var fallback = Errors.IsNotLoggedIn(r.Error) ? null : await SearchStoreFallback(q, platform);
                        if (fallback == null)
                        {
                            ShowSearchError(Errors.Friendly(r.Error));
                            return;
                        }

                        items = fallback;
                        var count = items.Count;
                        var country = (_settings.Country ?? "us").ToUpperInvariant();
                        _searchInfo = () => Loc.F("search_info_fallback", count, q, country);
                    }
                }

                SearchLoading.Visibility = Visibility.Collapsed; // what follows only adds details
                foreach (var it in items) _searchItems.Add(it);
                ApplyFavoriteFlags(items);
                ApplyDeviceFlags(items);
                SearchResultInfo.Text = _searchInfo();
                SearchResultInfo.Visibility = Visibility.Visible;

                if (items.Count == 0)
                {
                    Bind(SearchEmptyTitle, "search_noresult_title");
                    Bind(SearchEmptyHint, "search_noresult_hint");
                    SearchEmpty.Visibility = Visibility.Visible;
                }

                await Itunes.EnrichAsync(items, _settings.Country);
                ApplyFavoriteFlags(items); // App IDs are known now for bundle-ID results
                ApplyDeviceFlags(items);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                AppendLog(ex.Message);
                ShowSearchError(Loc.T("err_network"));
            }
            catch (Exception ex)
            {
                ShowSearchError(ex.Message);
            }
            finally
            {
                SetSearchBusy(false);
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_uiReady && SearchBox.Text.Length == 0 && SearchButton.IsEnabled) ShowSearchHome();
        }

        /// <summary>The Search page before a search: the chart, or the plain hint when the chart isn't available.</summary>
        private void ShowSearchHome()
        {
            _searchItems.Clear();
            _searchInfo = null;
            SearchErrorBanner.Visibility = SearchResultInfo.Visibility = Visibility.Collapsed;
            Bind(SearchEmptyTitle, "search_empty_title");
            Bind(SearchEmptyHint, "search_empty_hint");
            ChartPanel.Visibility = _chartItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            SearchEmpty.Visibility = _chartItems.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task LoadChartsAsync()
        {
            var country = _settings.Country;
            var items = await Itunes.TopChartsAsync(country, ChartSize);
            if (country != _settings.Country) return; // changed while loading; a newer call is on its way
            for (int i = 0; i < items.Count; i++) items[i].Rank = i + 1;
            ApplyFavoriteFlags(items);
            ApplyDeviceFlags(items);
            _chartItems.Clear();
            foreach (var item in items) _chartItems.Add(item);
            UpdateChartTitle();
            if (SearchBox.Text.Trim().Length == 0 && _searchItems.Count == 0) ShowSearchHome();
        }

        private void UpdateChartTitle() => ChartTitle.Text = Loc.F("charts_title", (_settings.Country ?? "us").ToUpperInvariant());

        /// <summary>Public App Store search used when `ipatool search` fails; null if it can't help.</summary>
        private async Task<List<AppItem>> SearchStoreFallback(string q, string platform)
        {
            try
            {
                return await Itunes.SearchAsync(q, _settings.Country, platform, SearchLimit);
            }
            catch
            {
                return null;
            }
        }

        private static AppItem FromIpaTool(Dictionary<string, object> a, string platform) => new AppItem
        {
            Id = a.Long("id"),
            BundleId = a.Str("bundleID"),
            Name = a.Str("name"),
            Version = a.Str("version"),
            Price = a.Dbl("price"),
            Platforms = a.Strings("platforms").ToList(),
            PurchaseDate = a.Date("purchaseDate"),
            Platform = platform,
        };

        private void SetSearchBusy(bool busy)
        {
            SearchButton.IsEnabled = !busy;
            SearchSpinner.Visibility = SearchLoading.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowSearchError(string text)
        {
            SearchErrorText.Text = text;
            SearchErrorBanner.Visibility = Visibility.Visible;
            if (_searchItems.Count == 0)
            {
                Bind(SearchEmptyTitle, "search_error_title");
                Bind(SearchEmptyHint, "search_error_hint");
                SearchEmpty.Visibility = Visibility.Visible;
            }
        }

        // =====================================================================
        // Card actions
        // =====================================================================

        private static AppItem ItemOf(object sender) => (sender as FrameworkElement)?.Tag as AppItem;

        private void CopyBundle(AppItem app)
        {
            if (app == null) return;
            var text = app.HasBundle ? app.BundleId : app.Id.ToString();
            try
            {
                Clipboard.SetText(text);
                ShowToast(Loc.F("toast_copied", text), ToastKind.Success);
            }
            catch
            {
                ShowToast(Loc.T("toast_clipboard"), ToastKind.Warning);
            }
        }

        private static string LatestLabel(AppItem app) =>
            app.HasVersion ? Loc.F("latest_version_v", app.Version) : Loc.T("latest_version");

        /// <summary>The one main button of a card; what it does depends on the connected device (AppStatus.Primary).</summary>
        private async void Primary_Click(object sender, RoutedEventArgs e)
        {
            var app = ItemOf(sender);
            if (app == null) return;
            if (app.Job is DownloadJob job && (job.VersionId != null || AppStatus.CompareVersions(job.FileVersion, app.LatestVersion) < 0))
            {
                // The button shows how far an older version is. It must not put the newest one on top of what was chosen.
                ShowToast(Loc.F("toast_in_queue", app.DisplayName), ToastKind.Info, inDownloads: true);
                return;
            }
            switch (app.Primary)
            {
                case PrimaryAction.Install:
                case PrimaryAction.Update: InstallApp(app); break;
                case PrimaryAction.NeedsOs: await OpenVersionsAsync(app); break;
                default: EnqueueDownload(app, null, LatestLabel(app)); break;
            }
        }

        private void CardMenu_Click(object sender, RoutedEventArgs e)
        {
            var app = ItemOf(sender);
            if (app == null) return;

            var items = new List<(string, string, Action)>();
            void Add(string key, string glyph, Action action) => items.Add((key, glyph, action));

            if (app.ShowInstall) Add("card_download", "\uE896", () => EnqueueDownload(app, null, LatestLabel(app)));
            // Rows without a visible "Older versions" button ask for it here.
            if ((sender as Button)?.CommandParameter as string == "versions") Add("card_versions", "\uE81C", () => _ = OpenVersionsAsync(app));
            Add("card_copy_tooltip", "\uE8C8", () => CopyBundle(app));
            if (app.HasStoreUrl) Add("card_store_tooltip", "\uE8A7", () => OpenPath(app.StoreUrl));
            OpenMenu(sender, items.ToArray());
        }

        private static void OpenMenu(object button, params (string Key, string Glyph, Action Do)[] items)
        {
            var menu = new ContextMenu { PlacementTarget = (UIElement)button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var (key, glyph, action) in items)
            {
                var item = new MenuItem { Header = Loc.T(key), Icon = glyph };
                item.Click += (s, a) => action();
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        private async void Versions_Click(object sender, RoutedEventArgs e)
        {
            var app = ItemOf(sender);
            if (app != null) await OpenVersionsAsync(app);
        }

        // =====================================================================
        // App detail
        // =====================================================================

        private void Detail_Click(object sender, RoutedEventArgs e)
        {
            var app = ItemOf(sender);
            if (app != null) _ = ShowDetailAsync(app);
        }

        private async Task ShowDetailAsync(AppItem app)
        {
            var opens = _detailApp != app || DetailOverlay.Visibility != Visibility.Visible;
            _detailApp = app;
            // Opened with what is known, instead of leaving the click without an answer until the store has one.
            var incomplete = opens && !app.HasStoreInfo && app.Id > 0;
            if (incomplete) _detailLookup = app;
            FillDetail(app, opens, loading: _detailLookup == app);
            if (opens) DetailScroll.ScrollToTop();
            OpenOverlay(DetailOverlay, DetailScroll);
            if (!incomplete) return;
            await Itunes.EnrichAsync(new[] { app }, _settings.Country);
            if (_detailLookup == app) _detailLookup = null;
            if (_detailApp == app) FillDetail(app, newShots: true, loading: false);
        }

        private void FillDetail(AppItem app, bool newShots, bool loading)
        {
            DetailName.Text = app.DisplayName;
            DetailSeller.Text = app.Subtitle;
            DetailInitial.Text = app.Initial;
            DetailIcon.ImageSource = !string.IsNullOrEmpty(app.LargeIconUrl) ? Images.FromUrl(app.LargeIconUrl, 256) : app.IconImage;

            ApplyDeviceFlags(new[] { app });
            DetailChips.Children.Clear();
            if (app.HasDeviceBadge)
                AddChip(app.DeviceBadgeText, app.IsOutdatedOnDevice ? "WarningSoftBrush" : "SuccessSoftBrush", app.IsOutdatedOnDevice ? "WarningBrush" : "SuccessBrush");
            if (app.NotListed) AddChip(app.NotListedText, "WarningSoftBrush", "WarningBrush");
            AddChip(app.BundleText, mono: true);
            if (app.HasVersion) AddChip(app.VersionText);
            if (app.HasSize) AddChip(app.SizeText);
            AddChip(app.PriceText, app.IsFree ? "SuccessSoftBrush" : "WarningSoftBrush", app.IsFree ? "SuccessBrush" : "WarningBrush");
            if (app.IsPreorder) AddChip(app.PreorderText, "WarningSoftBrush", "WarningBrush");
            if (app.HasRating) AddChip(app.RatingText);
            if (app.HasMinOs) AddChip(app.MinOsText);
            if (!string.IsNullOrEmpty(app.ContentRating)) AddChip(app.ContentRating);
            if (!string.IsNullOrEmpty(app.Genre)) AddChip(app.Genre);

            DetailStoreButton.Visibility = app.HasStoreUrl ? Visibility.Visible : Visibility.Collapsed;
            DetailFavoriteButton.DataContext = app;
            DetailInstallButton.DataContext = app;
            DetailDownloadButton.Style = (Style)FindResource(app.ShowInstall ? "SecondaryButton" : "PrimaryButton"); // one main button
            DetailUninstallButton.Visibility = app.HasDeviceBadge ? Visibility.Visible : Visibility.Collapsed;
            DetailUninstallButton.IsEnabled = !_uninstalling;
            DetailUninstallText.Text = !app.HasDeviceBadge ? "" : _uninstalling ? Loc.F("detail_uninstalling", app.Device.Kind) : Loc.F("detail_uninstall", app.Device.Kind);
            AutomationProperties.SetName(DetailUninstallButton, DetailUninstallText.Text);
            if (newShots) DetailShots.ItemsSource = app.Screenshots.Select(u => Images.FromUrl(u, 0, 760)).Where(i => i != null).ToList();
            DetailShotsPanel.Visibility = app.HasScreenshots ? Visibility.Visible : Visibility.Collapsed;
            DetailNotesTitle.Text = app.ReleaseNotesTitle;
            DetailNotes.Text = app.ReleaseNotes ?? "";
            DetailNotesPanel.Visibility = app.HasReleaseNotes ? Visibility.Visible : Visibility.Collapsed;
            DetailDesc.Text = app.Description ?? "";
            DetailDescPanel.Visibility = app.HasDescription ? Visibility.Visible : Visibility.Collapsed;
            DetailNoInfo.Visibility = app.HasStoreInfo || loading ? Visibility.Collapsed : Visibility.Visible;
            DetailLoading.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AddChip(string text, string bgKey = null, string fgKey = null, bool mono = false)
        {
            var tb = new TextBlock { Text = text, FontSize = 12 };
            if (mono) tb.FontFamily = (FontFamily)FindResource("MonoFont");
            if (fgKey != null) { tb.SetResourceReference(TextBlock.ForegroundProperty, fgKey); tb.FontWeight = FontWeights.SemiBold; }
            var chip = new Border { Style = (Style)FindResource("Chip"), Child = tb };
            if (bgKey != null) chip.SetResourceReference(Border.BackgroundProperty, bgKey);
            DetailChips.Children.Add(chip);
        }

        private void CloseDetail()
        {
            CloseOverlay(DetailOverlay);
            DetailShots.ItemsSource = null;
            _detailApp = null;
        }

        private void DetailClose_Click(object sender, RoutedEventArgs e) => CloseDetail();

        private void DetailPrimary_Click(object sender, RoutedEventArgs e)
        {
            CloseDetail();
            Primary_Click(sender, e);
        }

        private void DetailDownload_Click(object sender, RoutedEventArgs e)
        {
            var app = _detailApp;
            if (app != null) EnqueueDownload(app, null, LatestLabel(app));
        }

        private async void DetailVersions_Click(object sender, RoutedEventArgs e)
        {
            var app = _detailApp;
            if (app == null) return;
            CloseDetail();
            await OpenVersionsAsync(app);
        }

        private void DetailStore_Click(object sender, RoutedEventArgs e)
        {
            if (_detailApp?.HasStoreUrl == true) OpenPath(_detailApp.StoreUrl);
        }

        private void DetailCopy_Click(object sender, RoutedEventArgs e) => CopyBundle(_detailApp);

        private void DetailFavorite_Click(object sender, RoutedEventArgs e) => ToggleFavorite(_detailApp);

        // =====================================================================
        // Favorites (kept per Apple ID in favorites.json)
        // =====================================================================

        private string FavoriteAccount => FavoritesStore.Key(_accountEmail);

        /// <summary>Rebuilds the Favorites list when the signed-in Apple ID changes (not on a language refresh).</summary>
        private void OnFavoritesAccountChanged()
        {
            var account = FavoriteAccount;
            if (_favoritesLoaded && account == _favoritesAccount) return;
            _favoritesLoaded = true;
            _favoritesAccount = account;
            _favoritesRefreshed = false;
            _favoritesCts?.Cancel();
            SetFavoriteBusy(false);
            LoadFavoriteItems();
            ApplyFavoriteFlags(_searchItems.Concat(_chartItems).Concat(_purchaseItems));
            if (_detailApp != null) ApplyFavoriteFlags(new[] { _detailApp });
            UpdateFavoriteUi();
            if (_uiReady && NavFavorites.IsChecked == true) _ = RefreshFavoritesAsync();
        }

        private void LoadFavoriteItems()
        {
            _favoriteItems.Clear();
            foreach (var entry in _favorites.For(_favoritesAccount)) _favoriteItems.Add(entry.ToAppItem());
            ApplyDeviceFlags(_favoriteItems);
        }

        private void ApplyFavoriteFlags(IEnumerable<AppItem> items)
        {
            var account = FavoriteAccount;
            foreach (var item in items) item.IsFavorite = account != null && _favorites.Contains(account, item);
        }

        private void Favorite_Click(object sender, RoutedEventArgs e) => ToggleFavorite(ItemOf(sender));

        private void ToggleFavorite(AppItem app)
        {
            if (app == null) return;
            var account = FavoriteAccount;
            if (account == null)
            {
                ShowLogin();
                return;
            }
            if (app.Id <= 0 && !app.HasBundle) return;

            var on = _favorites.Toggle(account, app);
            var saved = _favorites.Save();

            if (on)
            {
                if (!_favoriteItems.Contains(app))
                {
                    app.FavoritedAt = DateTime.UtcNow;
                    _favoriteItems.Add(app);
                }
            }
            else
            {
                foreach (var item in _favoriteItems.Where(i => !_favorites.Contains(account, i)).ToList()) _favoriteItems.Remove(item);
            }

            app.IsFavorite = on;
            ApplyFavoriteFlags(_searchItems.Concat(_chartItems).Concat(_purchaseItems).Concat(_favoriteItems));
            if (_detailApp != null) ApplyFavoriteFlags(new[] { _detailApp });
            UpdateFavoriteUi();

            if (!saved) ShowToast(Loc.T("toast_fav_save_failed"), ToastKind.Warning);
            else ShowToast(Loc.F(on ? "toast_fav_added" : "toast_fav_removed", app.DisplayName), on ? ToastKind.Success : ToastKind.Info);
        }

        /// <summary>
        /// Fetches current store info for the favorites (once per account per session, or on Refresh),
        /// marks apps whose version changed since the last refresh, and stores the new snapshot.
        /// </summary>
        private async Task RefreshFavoritesAsync(bool force = false)
        {
            var account = _favoritesAccount;
            if (account == null || (_favoritesRefreshed && !force)) return;
            if (!force && _favoritesCts != null && !_favoritesCts.IsCancellationRequested) return; // already running

            _favoritesCts?.Cancel();
            var cts = _favoritesCts = new CancellationTokenSource();
            if (force) LoadFavoriteItems(); // fresh items, so the lookup runs again

            var items = _favoriteItems.ToList();
            var previous = items.ToDictionary(i => i, i => i.Version);
            foreach (var item in items.Where(i => i.Id > 0)) item.Version = null; // take the store's current version

            SetFavoriteBusy(true);
            try
            {
                await Itunes.EnrichAsync(items, _settings.Country);
            }
            finally
            {
                if (_favoritesCts == cts)
                {
                    _favoritesCts = null;
                    SetFavoriteBusy(false);
                }
            }

            foreach (var item in items)
            {
                var old = previous[item];
                if (string.IsNullOrEmpty(item.Version)) item.Version = old;
                else if (!string.IsNullOrEmpty(old) && old != item.Version) item.PreviousVersion = old;
            }
            if (cts.IsCancellationRequested || account != _favoritesAccount) return;

            foreach (var item in items)
            {
                _favorites.UpdateSnapshot(account, item);
                item.RefreshAll();
            }
            _favorites.Save();
            _favoritesRefreshed = true;
            ApplyFavoriteView();
        }

        private async void FavoriteRefresh_Click(object sender, RoutedEventArgs e) => await RefreshFavoritesAsync(force: true);

        private void SetFavoriteBusy(bool busy)
        {
            if (FavoriteSpinner == null) return;
            FavoriteSpinner.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            FavoriteRefreshIcon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            UpdateFavoriteUi();
        }

        private bool FavoriteMatchesFilter(AppItem app)
        {
            if (app == null) return false;
            return MatchesText(app, FavoriteFilterBox?.Text);
        }

        private void FavoriteFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            CollectionViewSource.GetDefaultView(_favoriteItems).Refresh();
            UpdateFavoriteUi();
        }

        private void FavoriteSort_Checked(object sender, RoutedEventArgs e)
        {
            _favoriteSort = (sender as RadioButton)?.Tag as string ?? "recent";
            ApplyFavoriteView();
        }

        private void ApplyFavoriteView()
        {
            var view = CollectionViewSource.GetDefaultView(_favoriteItems);
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Clear();
                if (_favoriteSort == "name")
                    view.SortDescriptions.Add(new SortDescription(nameof(AppItem.DisplayName), ListSortDirection.Ascending));
                else
                    view.SortDescriptions.Add(new SortDescription(nameof(AppItem.FavoritedAt), ListSortDirection.Descending));
            }
            UpdateFavoriteUi();
        }

        private void UpdateFavoriteUi()
        {
            if (FavoriteEmpty == null) return; // during InitializeComponent

            var account = _favoritesAccount;
            var total = _favorites.Count(account);
            FavoriteBadgeText.Text = total.ToString();
            FavoriteBadge.Visibility = account != null && total > 0 ? Visibility.Visible : Visibility.Collapsed;
            FavoriteSubtitle.Text = account != null ? Loc.F("favorites_subtitle", _accountEmail) : Loc.T("favorites_subtitle_signed_out");
            FavoriteLoginBanner.Visibility = account == null ? Visibility.Visible : Visibility.Collapsed;
            FavoriteRefreshButton.IsEnabled = account != null && total > 0 && FavoriteSpinner.Visibility != Visibility.Visible;

            var any = CollectionViewSource.GetDefaultView(_favoriteItems).Cast<object>().Any();
            FavoriteEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            if (any) return;

            if (account == null) { Bind(FavoriteEmptyTitle, "favorites_signed_out_title"); Bind(FavoriteEmptyHint, "favorites_signed_out_hint"); }
            else if (total == 0) { Bind(FavoriteEmptyTitle, "favorites_empty_title"); Bind(FavoriteEmptyHint, "favorites_empty_hint"); }
            else { Bind(FavoriteEmptyTitle, "favorites_nomatch_title"); Bind(FavoriteEmptyHint, "favorites_nomatch_hint"); }
        }

        private void Shots_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Wheel scrolls the detail page; Shift+wheel scrolls the screenshots sideways.
            if (sender is ScrollViewer sv && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta);
                e.Handled = true;
                return;
            }

            e.Handled = true;
            DetailScroll.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
        }

        private void Overlay_BackgroundClick(object sender, MouseButtonEventArgs e)
        {
            if (sender == DetailOverlay) CloseDetail();
            else if (sender == VersionsOverlay) CloseVersions();
        }

        private void OverlayCard_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        // =====================================================================
        // Versions
        // =====================================================================

        private void SetVersionsInfo(Func<string> text)
        {
            _versionsInfo = text;
            VersionsInfo.Text = text();
        }

        private async Task OpenVersionsAsync(AppItem app)
        {
            if (!_loggedIn) { ShowLogin(); return; }

            _versionsCts?.Cancel();
            _versionsCts = new CancellationTokenSource();
            var ct = _versionsCts.Token;

            _versionsApp = app;
            _versionsAccount = _accounts.Active;
            _versionsDevice = _device;
            _versions.Clear();
            VersionsAppName.Text = $"{app.DisplayName}  ·  {app.BundleText}";
            SetVersionsInfo(() => Loc.T("versions_loading"));
            VersionsSpinner.Visibility = Visibility.Visible;
            VersionsMore.Visibility = VersionsError.Visibility = Visibility.Collapsed;
            var canInstall = _device != null && AppStatus.IsDeviceApp(app);
            VersionsInstallCheck.Visibility = canInstall ? Visibility.Visible : Visibility.Collapsed;
            VersionsInstallCheck.IsChecked = canInstall;
            if (canInstall) VersionsInstallCheck.Content = Loc.F("versions_install", _device.Kind);
            OpenOverlay(VersionsOverlay, canInstall ? (UIElement)VersionsInstallCheck : VersionsCloseButton);

            var r = await _tool.ListVersions(_versionsAccount, app, ct);
            if (ct.IsCancellationRequested) return;
            VersionsSpinner.Visibility = Visibility.Collapsed;

            if (!r.Ok)
            {
                SetVersionsInfo(() => "");
                VersionsErrorText.Text = Errors.Friendly(r.Error);
                VersionsError.Visibility = Visibility.Visible;
                HandleToolError(r);
                return;
            }

            var ids = r.Last("externalVersionIdentifiers")?.Strings("externalVersionIdentifiers").ToList() ?? new List<string>();
            ids.Reverse(); // Apple lists oldest first
            for (int i = 0; i < ids.Count; i++) _versions.Add(new VersionItem { Id = ids[i], IsLatest = i == 0, Installs = VersionsInstallCheck.IsChecked == true });

            if (ids.Count == 0)
            {
                SetVersionsInfo(() => Loc.T("versions_none"));
                return;
            }

            var total = ids.Count;
            SetVersionsInfo(() => Loc.F("versions_count_loading", total));
            VersionsMore.Visibility = total > 6 ? Visibility.Visible : Visibility.Collapsed;
            await LoadVersionDetailsAsync(6, ct);
        }

        private async Task LoadVersionDetailsAsync(int count, CancellationToken ct)
        {
            var app = _versionsApp;
            var todo = _versions.Where(v => v.CanLoad).Take(count).ToList();
            foreach (var v in todo)
            {
                if (ct.IsCancellationRequested) return;
                await LoadVersionDetailAsync(app, v, ct);
            }

            if (!ct.IsCancellationRequested && _versionsApp == app)
            {
                var total = _versions.Count;
                SetVersionsInfo(() => Loc.F("versions_count", total));
                VersionsMore.Visibility = _versions.Any(v => v.CanLoad) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async Task LoadVersionDetailAsync(AppItem app, VersionItem v, CancellationToken ct)
        {
            v.Loading = true;
            var r = await _tool.VersionMetadata(_versionsAccount, app, v.Id, ct);
            v.Loading = false;
            if (r.Cancelled) return;

            var ev = r.Last("displayVersion");
            if (r.Ok && ev != null)
            {
                v.DisplayVersion = ev.Str("displayVersion");
                v.ReleaseDate = ev.Date("releaseDate");
            }
            else
            {
                v.Failed = true;
            }
            v.Loaded = true;
        }

        private async void VersionsMore_Click(object sender, RoutedEventArgs e)
        {
            VersionsMore.IsEnabled = false;
            try { await LoadVersionDetailsAsync(10, _versionsCts?.Token ?? CancellationToken.None); }
            finally { VersionsMore.IsEnabled = true; }
        }

        private async void VersionInfo_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is VersionItem v && v.CanLoad && _versionsApp != null)
                await LoadVersionDetailAsync(_versionsApp, v, _versionsCts?.Token ?? CancellationToken.None);
        }

        private void VersionsRetry_Click(object sender, RoutedEventArgs e)
        {
            VersionsCloseButton.Focus(); // this button disappears now, and the keyboard would land behind the dialog
            _ = OpenVersionsAsync(_versionsApp);
        }

        private void VersionsInstall_Changed(object sender, RoutedEventArgs e)
        {
            foreach (var v in _versions) v.Installs = VersionsInstallCheck.IsChecked == true;
        }

        private void VersionDownload_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.Tag is VersionItem v) || _versionsApp == null) return;
            var id = v.IsLatest ? null : v.Id;
            var label = v.IsLatest ? Loc.F("version_latest_prefix", v.Label) : v.Label;
            if (VersionsInstallCheck.IsChecked != true)
            {
                EnqueueDownload(_versionsApp, id, label);
                return;
            }

            // Another device may be in use by now, and again after the question.
            while (_device != null && _device.Udid != _versionsDevice.Udid)
            {
                var device = _device;
                if (!MayUse(device, _versionsDevice)) return;
                _versionsDevice = device;
            }
            // Without a device any more it says so, and stays open. After a plain download it does, too: some people keep several versions.
            if (InstallApp(_versionsApp, id, label) != null) CloseVersions();
        }

        private void CloseVersions()
        {
            _versionsCts?.Cancel();
            CloseOverlay(VersionsOverlay);
        }

        private void VersionsClose_Click(object sender, RoutedEventArgs e) => CloseVersions();

        // =====================================================================
        // Download queue
        // =====================================================================

        /// <summary>Adds a download, or returns the one already waiting. Null when it can't start (pre-order, signed out).</summary>
        private DownloadJob EnqueueDownload(AppItem app, string versionId, string label, bool install = false)
        {
            if (app.IsPreorder)
            {
                ShowToast(Loc.F("toast_preorder", app.DisplayName, app.PreorderText), ToastKind.Warning);
                return null;
            }

            if (!_loggedIn)
            {
                ShowLogin();
                ShowToast(Loc.T("toast_need_login"), ToastKind.Warning);
                return null;
            }

            // A file that is being installed is not what was asked for when it is an older version.
            var dup = _jobs.Where(j => j.CanCancel && j.App.BundleText == app.BundleText && j.App.Platform == app.Platform && j.VersionId == versionId &&
                !(versionId == null && j.State == JobState.Done && AppStatus.CompareVersions(j.FileVersion, app.LatestVersion) < 0))
                .OrderByDescending(j => j.InstallWhenDone || j.Install != InstallState.None).FirstOrDefault(); // one that installs it already, or it would be installed twice
            if (dup != null)
            {
                if (!install) dup.KeepFile = true;
                // The latest request decides where it goes, until the installation itself has started.
                if (install && IsMeantForAnother(dup))
                {
                    var usable = HasUsableFile(dup);
                    if (usable) QueueInstall(dup, _device);
                    else
                    {
                        // Downloaded with another Apple ID, or deleted. Still the same job: both would write the same file.
                        dup.Target = _device;
                        dup.InstallWhenDone = true;
                        dup.Account = _accountEmail;
                        RetryDownloads(dup);
                    }
                    ShowToast(Loc.F(usable ? "toast_install_queued" : "toast_queued", app.DisplayName), ToastKind.Info, inDownloads: true);
                    return dup;
                }
                if (install && dup.Install != InstallState.Waiting && dup.Install != InstallState.Running)
                {
                    dup.InstallWhenDone = true;
                    dup.Target = _device;
                    SaveQueueSoon(); // neither raises a change, and the saved queue says where it goes
                }
                var stuck = WaitsForSignIn(dup) && !SameEmail(dup.Account, _accountEmail);
                if (stuck)
                {
                    // Asked for again with an Apple ID that can get it now. Not a second job: both would write the same file.
                    dup.Account = _accountEmail;
                    UpdateWaitingJobs();
                    _ = ProcessQueueAsync();
                }
                ShowToast(Loc.F(stuck ? "toast_queued" : "toast_in_queue", app.DisplayName), ToastKind.Info, inDownloads: true);
                return dup;
            }

            var job = new DownloadJob(app, versionId, label) 
            {
                State = JobState.Queued, InstallWhenDone = install, KeepFile = !install, Target = install ? _device : null, DeviceKind = _device?.Kind,
                Account = _accountEmail, // from now on, whichever is in use when its turn comes
            };
            _jobs.Insert(0, job);
            ShowToast(Loc.F("toast_queued", app.DisplayName), ToastKind.Info, inDownloads: true);
            _ = ProcessQueueAsync();
            return job;
        }

        /// <summary>Enough for Apple to forget that there were too many requests.</summary>
        internal static TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(2);
        private const int MaxRetries = 3;
        /// <summary>What is wrong, without the advice to try again: that happens by itself.</summary>
        private static readonly Regex FirstSentence = new Regex(@"^.+?[.。]");

        /// <summary>The next downloads wait, too: without a network they would only fail one after the other.</summary>
        private async Task WaitToRetryAsync(DownloadJob job)
        {
            var end = DateTime.UtcNow + RetryDelay;
            while (!_closing && job.State == JobState.Queued && DateTime.UtcNow < end) await Task.Delay(200); // until it is cancelled, or its time comes
            job.RetryText = null;
        }

        private async Task ProcessQueueAsync()
        {
            if (_queueRunning) return;
            _queueRunning = true;
            try
            {
                while (!_closing)
                {
                    var job = _jobs.LastOrDefault(j => j.State == JobState.Queued && !WaitsForSignIn(j)); // oldest first
                    if (job == null) break;
                    await RunJobAsync(job);
                    if (job.RetryText != null)
                    {
                        await WaitToRetryAsync(job);
                        continue;
                    }
                    if (job.State == JobState.Queued) // it has to wait for a sign-in
                    {
                        if (_batch.Contains(job)) UpdateBatchBanner();
                        ReportWhenIdle();
                        continue;
                    }
                    if (job.State != JobState.Done || !job.InstallWhenDone) JobEnded(job);
                    else if (job.IsIpa) QueueInstall(job, job.Target);
                    else
                    {
                        InstallFailed(job, "dev_err_unsupported", null); // Apple sent a Mac package
                        JobEnded(job);
                    }
                }
            }
            finally
            {
                _queueRunning = false;
                UpdateDownloadBadge();
            }
        }

        private async Task RunJobAsync(DownloadJob job)
        {
            job.WrongAccount = false;
            var account = _accounts.Find(job.Account);
            if (account == null)
            {
                // Never with another one: this can add a license to an Apple ID, which nobody can take back.
                job.State = JobState.Failed;
                job.StatusText = job.Account == null ? Loc.T("err_not_logged_in") : Loc.F("job_account_gone", job.Account);
                ShowToast(Loc.F("toast_download_failed", job.App.DisplayName), ToastKind.Error, inDownloads: true);
                return;
            }

            try
            {
                Directory.CreateDirectory(_settings.DownloadFolder);
            }
            catch (Exception ex)
            {
                job.State = JobState.Failed;
                job.StatusText = Loc.F("job_folder_error", ex.Message);
                ShowToast(Loc.F("toast_download_failed", job.App.DisplayName), ToastKind.Error, inDownloads: true);
                return;
            }

            if (DiskProblem(job.App) is string problem)
            {
                job.State = JobState.Failed;
                job.StatusText = problem;
                ShowToast(Loc.F("toast_download_failed", job.App.DisplayName), ToastKind.Error, inDownloads: true);
                return;
            }

            job.Cts = new CancellationTokenSource();
            job.State = JobState.Running;
            job.Indeterminate = true;
            job.Progress = 0;
            job.StatusText = Loc.T(_settings.AutoPurchase ? "job_connecting_license" : "job_connecting");
            UpdateDownloadBadge();

            // ipatool's own folder is shared with the terminal, which can have signed in to another Apple ID since: the download
            // would take a license for that one, which nobody can take back. Checked once the job runs, because a waiting job
            // can still be given to another Apple ID.
            if (account.IsDefault && await TerminalSignedInAsync(account) is string other)
            {
                job.Indeterminate = false;
                job.State = JobState.Failed;
                job.StatusText = Loc.F("job_default_replaced", job.Account, other);
                ShowToast(Loc.F("toast_download_failed", job.App.DisplayName), ToastKind.Error);
                await CheckDefaultAsync(); // the list follows: the first entry is that Apple ID now
                SaveAccounts();
                UpdateAccountUi();
                return;
            }

            var sw = Stopwatch.StartNew();
            var r = await _tool.Download(account, job.App, _settings.DownloadFolder, _settings.AutoPurchase, job.VersionId,
                line => Dispatcher.BeginInvoke(new Action(() => ApplyProgress(job, line))), job.Cts.Token);
            sw.Stop();

            if (r.Cancelled)
            {
                job.State = JobState.Cancelled;
                job.StatusText = Loc.T("job_cancelled");
                return;
            }

            var done = r.Last("output");
            if (r.Ok && done != null)
            {
                job.OutputPath = WithBundlePrefix(done.Str("output"), job.App);
                job.FileVersion = IpaFileName.Match(Path.GetFileName(job.OutputPath) ?? "") is Match m && m.Success ? m.Groups[3].Value : null;
                UpdateJobDevice(job);
                foreach (var old in _jobs.Where(j => j != job && j.State == JobState.Done && string.Equals(j.OutputPath, job.OutputPath, StringComparison.OrdinalIgnoreCase)))
                {
                    old.Account = job.Account; // its file has just been replaced
                    old.Refused = old.WrongAccount = false;
                }
                job.Refused = false;
                job.Progress = 100;
                job.Indeterminate = false;
                job.State = JobState.Done;
                try { job.SizeBytes = new FileInfo(job.OutputPath).Length; } catch { /* ignore */ }
                var purchased = done.Bool("purchased") == true ? "  ·  " + Loc.T("job_license_acquired") : "";
                job.StatusText = $"{Path.GetFileName(job.OutputPath)}  ·  {Format.Size(job.SizeBytes)}  ·  {Format.Duration(sw.Elapsed)}{purchased}";
                if (!job.InstallWhenDone) ShowToast(Loc.F("toast_downloaded", job.App.DisplayName), ToastKind.Success, inDownloads: true);
            }
            else if (Errors.IsNotLoggedIn(r.Error) && _accounts.All.Contains(account))
            {
                job.State = JobState.Queued;
                job.Indeterminate = true;
                HandleToolError(r);
                UpdateWaitingJobs();
                if (account.Expired) _notifier.Show(Loc.F("toast_session_expired", account.Email));
            }
            else if (Errors.IsTemporary(r.Error) && job.Retries < MaxRetries)
            {
                job.Retries++;
                job.Indeterminate = true;
                job.RetryText = Loc.F("job_retry_at", FirstSentence.Match(Errors.Friendly(r.Error)).Value, DateTime.Now.Add(RetryDelay).ToString("t", Loc.Instance.Culture));
                job.State = JobState.Queued;
                job.StatusText = job.RetryText;
            }
            else
            {
                job.WrongAccount = Errors.IsWrongAccount(r.Error);
                job.State = JobState.Failed;
                job.Indeterminate = false;
                job.StatusText = Errors.Friendly(r.Error ?? Loc.T("job_failed_default"));
                ShowToast(Loc.F("toast_download_failed", job.App.DisplayName), ToastKind.Error, inDownloads: true);
            }
        }

        /// <summary>
        /// ipatool writes the package twice (download, then the signed copy) before deleting the first one, so check
        /// the drive before starting instead of failing at the end. Null when there is room or it can't be told.
        /// </summary>
        private string DiskProblem(AppItem app)
        {
            if (app.SizeBytes <= 0) return null;
            try
            {
                var folder = new DirectoryInfo(Path.GetFullPath(_settings.DownloadFolder));
                var drive = new DriveInfo(folder.Root.FullName);
                // A download that was stopped continues from its .tmp file.
                var partial = app.Id <= 0 ? 0 : folder.GetFiles($"*{app.Id}_*.tmp").Select(f => f.Length).DefaultIfEmpty(0).Max();
                var needed = SpaceNeeded(app.SizeBytes, partial);
                return drive.AvailableFreeSpace >= needed ? null
                    : Loc.F("err_disk", drive.Name, Format.Size(needed), Format.Size(drive.AvailableFreeSpace));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return null; // network folder or drive that doesn't report its space
            }
        }

        internal static long SpaceNeeded(long appSize, long alreadyDownloaded) =>
            Math.Max(0, appSize * 3 / 2 - alreadyDownloaded) + 200L * 1024 * 1024;

        /// <summary>
        /// Downloading by App ID alone makes ipatool name the file "{id}_{version}.ipa"; restore the usual
        /// "{bundle}_{id}_{version}.ipa" so files stay recognisable (and the folder scan can parse them).
        /// </summary>
        private string WithBundlePrefix(string path, AppItem app)
        {
            if (string.IsNullOrEmpty(path) || !app.HasBundle) return path;
            try
            {
                var name = Path.GetFileName(path);
                if (name.StartsWith(app.BundleId + "_", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return path;
                var target = Path.Combine(Path.GetDirectoryName(path), app.BundleId + "_" + name);
                if (File.Exists(target)) File.Delete(target);
                File.Move(path, target);
                return target;
            }
            catch (Exception ex)
            {
                AppendLog("rename failed: " + ex.Message);
                return path;
            }
        }

        private static void ApplyProgress(DownloadJob job, string line)
        {
            if (job.State != JobState.Running) return;
            var m = Percent.Match(line);
            if (!m.Success) return;
            var pct = Math.Min(100, int.Parse(m.Groups[1].Value));
            job.Indeterminate = false;
            job.Progress = pct;
            var detail = Paren.Match(line);
            job.StatusText = detail.Success
                ? Loc.F("job_progress_detail", pct, detail.Groups[1].Value.Trim())
                : Loc.F("job_progress", pct);
        }

        private void UpdateDownloadBadge()
        {
            var active = _jobs.Count(j => j.CanCancel);
            DownloadBadge.Visibility = active > 0 ? Visibility.Visible : Visibility.Collapsed;
            DownloadBadgeText.Text = active.ToString();
            UpdateDownloadUi();
            LinkJobs(_searchItems.Concat(_chartItems).Concat(_purchaseItems).Concat(_favoriteItems));
            if (_detailApp != null) LinkJobs(new[] { _detailApp });
        }

        private ListCollectionView DownloadView => (ListCollectionView)CollectionViewSource.GetDefaultView(_jobs);

        private static bool Contains(string text, string part) => text != null && text.IndexOf(part.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

        private void DownloadFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            DownloadView.Refresh();
            UpdateDownloadUi();
        }

        private void DownloadSort_Checked(object sender, RoutedEventArgs e)
        {
            if (DownloadLargest == null) return; // during InitializeComponent
            var view = DownloadView;
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Clear(); // the list itself is newest first
                if (DownloadLargest.IsChecked == true)
                    foreach (var name in new[] { nameof(DownloadJob.CanCancel), nameof(DownloadJob.SizeBytes) }) // what goes on stays on top
                    {
                        view.SortDescriptions.Add(new SortDescription(name, ListSortDirection.Descending));
                        if (!view.LiveSortingProperties.Contains(name)) view.LiveSortingProperties.Add(name);
                    }
                view.IsLiveSorting = DownloadLargest.IsChecked == true;
            }
        }

        private void UpdateDownloadUi()
        {
            var shown = DownloadView.Cast<DownloadJob>().ToList();
            var files = shown.Where(j => j.CanDelete).GroupBy(j => j.OutputPath, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            DownloadTotal.Text = files.Count == 0 ? "" : Loc.F("downloads_total", files.Count, Format.Size(files.Sum(j => j.SizeBytes)));
            DownloadTools.Visibility = _jobs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            DownloadEmpty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Bind(DownloadEmptyTitle, _jobs.Count == 0 ? "downloads_empty_title" : "purchases_nomatch_title");
            Bind(DownloadEmptyHint, _jobs.Count == 0 ? "downloads_empty_hint" : "favorites_nomatch_hint");

            var failed = _jobs.Count(j => j.State == JobState.Failed);
            DownloadRetryAll.Content = Loc.F("batch_retry", failed);
            DownloadRetryAll.Visibility = failed > 1 && !SummaryShown ? Visibility.Visible : Visibility.Collapsed; // the summary has this button, too
        }

        private void RetryAll_Click(object sender, RoutedEventArgs e)
        {
            if (_loggedIn) RetryDownloads(_jobs.Where(j => j.State == JobState.Failed).ToArray());
            else ShowLogin();
        }

        /// <summary>Lets the cards of these apps show what is happening to them.</summary>
        private void LinkJobs(IEnumerable<AppItem> items)
        {
            string Key(AppItem app) => app.Platform + "|" + app.BundleText;
            var active = new Dictionary<string, DownloadJob>();
            foreach (var job in _jobs.Where(j => j.CanCancel)) active[Key(job.App)] = job; // the oldest one comes last, and runs first
            foreach (var item in items) item.Job = active.TryGetValue(Key(item), out var job) ? job : null;
        }

        private static DownloadJob JobOf(object sender) => (sender as FrameworkElement)?.Tag as DownloadJob;

        private void JobCancel_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job == null) return;
            if (job.State == JobState.Queued) CancelWaiting(job);
            else if (job.Install == InstallState.Waiting)
            {
                job.Install = InstallState.Cancelled;
                job.StatusText = Loc.T("job_install_cancelled");
                JobEnded(job);
            }
            else job.Cts?.Cancel();
        }

        private void JobRetry_Click(object sender, RoutedEventArgs e)
        {
            if (JobOf(sender) is DownloadJob job) RetryWith(job, _accounts.Find(job.Account));
        }

        /// <summary>All of them are queued before the first one starts, because that one can fail at once (no room on the drive).</summary>
        private void RetryDownloads(params DownloadJob[] jobs)
        {
            foreach (var job in jobs)
            {
                if (_accounts.Find(job.Account) == null) job.Account = _accountEmail; // signed out since, and the user asked for it again
                if (job.State == JobState.Done)
                {
                    _dismissedFiles.Remove(job.OutputPath ?? ""); // the file stays, and is listed by itself again
                    job.OutputPath = job.FileVersion = null;
                }
                job.Retries = 0;
                job.Install = InstallState.None;
                job.State = JobState.Queued;
                job.Indeterminate = true;
            }
            UpdateWaitingJobs();
            UpdateDownloadBadge();
            if (SummaryShown) UpdateBatchBanner();
            _ = ProcessQueueAsync();
        }

        private void JobOpen_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job?.OutputPath == null) return;
            if (File.Exists(job.OutputPath)) Process.Start("explorer.exe", $"/select,\"{job.OutputPath}\"");
            else OpenPath(Path.GetDirectoryName(job.OutputPath));
        }

        private void JobRemove_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job == null || !job.CanRemove) return;
            if (job.OutputPath != null) _dismissedFiles.Add(job.OutputPath);
            _jobs.Remove(job);
            ForgetJob(job);
        }

        /// <summary>
        /// Deletes the downloaded file, to the Recycle Bin where the drive has one. Taking it out of the list alone
        /// doesn't last: the folder scan lists it again at the next start.
        /// </summary>
        private void JobDelete_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job == null || !job.CanDelete) return;
            var path = job.OutputPath;
            if (File.Exists(path))
            {
                // Another row can be installing the same file.
                if (_jobs.Any(j => j != job && j.CanCancel && string.Equals(j.OutputPath, path, StringComparison.OrdinalIgnoreCase)))
                {
                    ShowToast(Loc.T("toast_file_in_use"), ToastKind.Info, inDownloads: true);
                    return;
                }
                var recycle = HasRecycleBin(path);
                var name = Path.GetFileName(path);
                long size = 0;
                try { size = new FileInfo(path).Length; } catch (IOException) { /* the question only loses the size */ }
                if (!Ask(Loc.F(recycle ? "delete_file_confirm" : "delete_file_confirm_forever", name, Format.Size(size)), Loc.T("job_delete"), danger: true)) return;
                try
                {
                    if (File.Exists(path))
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            recycle ? Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin : Microsoft.VisualBasic.FileIO.RecycleOption.DeletePermanently);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is OperationCanceledException ||
                                           ex is System.Security.SecurityException)
                {
                    AppendLog(ex.Message);
                    ShowToast(Loc.F("toast_delete_file_failed", name, ex.Message), ToastKind.Error, inDownloads: true);
                    return;
                }
                ShowToast(Loc.F(recycle ? "toast_file_recycled" : "toast_file_deleted", name), ToastKind.Success, inDownloads: true);
            }
            // Every row of that file, also when it was already gone: downloading the same version again wrote the same file,
            // and a row left behind would offer to install what isn't there any more.
            foreach (var same in _jobs.Where(j => j == job || (path != null && !j.CanCancel && string.Equals(j.OutputPath, path, StringComparison.OrdinalIgnoreCase))).ToList())
            {
                _jobs.Remove(same);
                ForgetJob(same);
            }
        }

        /// <summary>Tests delete for good, instead of filling the Recycle Bin of whoever runs them.</summary>
        internal static bool UseRecycleBin { get; set; } = true;

        /// <summary>Only local fixed drives have one: on a USB stick or a network folder Windows deletes for good.</summary>
        private static bool HasRecycleBin(string path)
        {
            if (!UseRecycleBin) return false;
            try
            {
                var root = Path.GetPathRoot(Path.GetFullPath(path));
                return !root.StartsWith(@"\\") && new DriveInfo(root).DriveType == DriveType.Fixed;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException || ex is UnauthorizedAccessException)
            {
                return false; // then the question says the file is gone for good, which is never less than true
            }
        }

        private void ClearFinished_Click(object sender, RoutedEventArgs e)
        {
            // What failed in a batch that is still running stays: nothing has been said about it yet.
            foreach (var j in _jobs.Where(j => !j.CanCancel && !(InBatch(j) && (j.State == JobState.Failed || j.Install == InstallState.Failed))).ToList())
            {
                if (j.OutputPath != null) _dismissedFiles.Add(j.OutputPath);
                _jobs.Remove(j);
                ForgetJob(j);
            }
            if (SummaryShown) CloseBatch(); // the apps it is about are gone from the list
        }

        /// <summary>
        /// The queue lives in memory only, so IPAs from earlier sessions (or copied into the folder by hand)
        /// would never show. List every .ipa in the download folder as a finished job, newest first, and drop
        /// finished jobs whose file is gone.
        /// </summary>
        private void ScanDownloadFolder()
        {
            FileInfo[] files;
            try
            {
                var dir = new DirectoryInfo(_settings.DownloadFolder);
                files = dir.Exists
                    ? dir.GetFiles().Where(f => f.Extension.Equals(".ipa", StringComparison.OrdinalIgnoreCase) ||
                                                f.Extension.Equals(".pkg", StringComparison.OrdinalIgnoreCase)).ToArray()
                    : new FileInfo[0];
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("job_folder_error", ex.Message));
                return;
            }

            foreach (var stale in _jobs.Where(j => j.State == JobState.Done && !j.CanCancel && j.OutputPath != null && !File.Exists(j.OutputPath)).ToList())
            {
                _jobs.Remove(stale);
                ForgetJob(stale);
            }

            var known = new HashSet<string>(_jobs.Where(j => j.OutputPath != null).Select(j => j.OutputPath), StringComparer.OrdinalIgnoreCase);
            var added = new List<AppItem>();
            foreach (var f in files.OrderBy(f => f.LastWriteTime))
            {
                if (known.Contains(f.FullName) || _dismissedFiles.Contains(f.FullName)) continue;
                if (File.Exists(f.FullName + ".tmp")) continue; // ipatool is still writing it, or was stopped while it did

                var job = JobFromFile(f);
                var app = job.App;

                // Session jobs sit on top; files from disk go below them, newest first.
                var firstOld = _jobs.Select((j, i) => new { j, i })
                    .FirstOrDefault(x => x.j.State == JobState.Done && x.j.OutputPath != null &&
                                         File.Exists(x.j.OutputPath) && File.GetLastWriteTime(x.j.OutputPath) < f.LastWriteTime);
                if (firstOld != null) _jobs.Insert(firstOld.i, job);
                else _jobs.Add(job);
                if (app.Id > 0) added.Add(app);
            }

            if (added.Count > 0) _ = EnrichScannedAsync(added);
        }

        /// <summary>A finished job for a file on disk; the name says which app and version it is when ipatool or this app made it.</summary>
        private DownloadJob JobFromFile(FileInfo f)
        {
            var app = new AppItem();
            string version = null;
            var m = IpaFileName.Match(f.Name);
            if (m.Success)
            {
                app.BundleId = m.Groups[1].Value;
                app.Id = long.TryParse(m.Groups[2].Value, out var id) ? id : 0;
                version = m.Groups[3].Value;
            }
            else app.Name = Path.GetFileNameWithoutExtension(f.Name);

            var job = new DownloadJob(app, null, version != null ? "v" + version : Format.Size(f.Length))
            {
                OutputPath = f.FullName,
                SizeBytes = f.Length,
                KeepFile = true,
                FileVersion = version,
                Progress = 100,
                Indeterminate = false,
                State = JobState.Done,
                StatusText = $"{f.Name}  ·  {Format.Size(f.Length)}  ·  {f.LastWriteTime.ToString("g", Loc.Instance.Culture)}",
            };
            UpdateJobDevice(job);
            return job;
        }

        private async Task EnrichScannedAsync(List<AppItem> items)
        {
            await Itunes.EnrichAsync(items, _settings.Country);
            foreach (var a in items)
            {
                a.SetIcon(a.IconUrl ?? a.LargeIconUrl);
                a.RefreshAll();
            }
            if (DownloadFilterBox.Text.Length > 0) DownloadFilter_TextChanged(null, null); // the names are known only now
        }

        private void OpenDownloadFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(_settings.DownloadFolder);
                OpenPath(_settings.DownloadFolder);
            }
            catch (Exception ex)
            {
                ShowToast(Loc.F("toast_open_failed", ex.Message), ToastKind.Error);
            }
        }

        // =====================================================================
        // Settings
        // =====================================================================

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            var path = FolderPicker.Pick(this, _settings.DownloadFolder, Loc.T("folder_dialog_title"));
            if (string.IsNullOrEmpty(path)) return;
            _settings.DownloadFolder = path;
            _settings.Save();
            ApplySettingsToUi();
            ApplyLanguageTexts();
            ShowToast(Loc.F("toast_folder_set", path), ToastKind.Success);
        }

        private void SettingsCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_applyingSettings || !IsLoaded) return;
            _settings.AutoPurchase = AutoPurchaseCheck.IsChecked == true;
            _settings.AutoUpdate = AutoUpdateCheck.IsChecked == true;
            _settings.DeleteAfterInstall = DeleteAfterCheck.IsChecked == true;
            _settings.Save();
        }

        // One option, two effects: a Start menu shortcut (Windows Search finds the app) and ipatool on the
        // user PATH (terminals and AI agents run it by name). The disk and registry are the source of truth,
        // since the user can delete the shortcut or edit PATH by hand; the box is ticked only when both are there.
        private static bool ToolOnPath()
        {
            try { return UserPath.Contains(AppPaths.BinDir) && StartMenuShortcut.Exists; }
            catch { return false; }
        }

        /// <summary>The exe is portable: repoint the Start menu shortcut if it was moved since the last run.</summary>
        private void RefreshStartMenuShortcut()
        {
            if (AppPaths.IsCustomRoot) return;
            try
            {
                if (StartMenuShortcut.Refresh()) AppendLog(Loc.F("log_shortcut_added", StartMenuShortcut.LinkPath));
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("log_path_error", ex.Message));
            }
        }

        /// <summary>The `ipatool-gui` command next to ipatool, at every start: the exe is portable, and may be a newer one.</summary>
        private void DeployCliCommand()
        {
            try { CliCommand.Deploy(Assembly.GetExecutingAssembly().Location); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { AppendLog(Loc.F("log_cli_failed", ex.Message)); }
        }

        private void AddToPath_Changed(object sender, RoutedEventArgs e)
        {
            if (_applyingSettings || !IsLoaded) return;
            SetToolOnPath(AddToPathCheck.IsChecked == true, quiet: false);
        }

        /// <summary>
        /// Adds or removes the Start menu shortcut and ipatool's folder in the user PATH. <paramref name="quiet"/>
        /// (first run) only shows a toast for a conflict or an error, so the install toast stays visible.
        /// </summary>
        private void SetToolOnPath(bool add, bool quiet)
        {
            try
            {
                if (add)
                {
                    StartMenuShortcut.Create();
                    AppendLog(Loc.F("log_shortcut_added", StartMenuShortcut.LinkPath));
                    UserPath.Add(AppPaths.BinDir);
                    AppendLog(Loc.F("log_path_added", AppPaths.BinDir));
                    var other = UserPath.FindOther("ipatool.exe", AppPaths.BinDir);
                    if (other != null)
                    {
                        AppendLog(Loc.F("log_path_conflict", other));
                        ShowToast(Loc.F("toast_path_conflict", other), ToastKind.Warning);
                    }
                    else if (!quiet) ShowToast(Loc.T("toast_path_added"), ToastKind.Success);
                }
                else
                {
                    StartMenuShortcut.Remove();
                    AppendLog(Loc.F("log_shortcut_removed", StartMenuShortcut.LinkPath));
                    UserPath.Remove(AppPaths.BinDir);
                    AppendLog(Loc.F("log_path_removed", AppPaths.BinDir));
                    if (!quiet) ShowToast(Loc.T("toast_path_removed"), ToastKind.Success);
                }
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("log_path_error", ex.Message));
                ShowToast(Loc.F("toast_path_failed", ex.Message), ToastKind.Error);
            }

            _applyingSettings = true;
            try { AddToPathCheck.IsChecked = ToolOnPath(); }
            finally { _applyingSettings = false; }
        }

        private bool _syncingCountry;

        /// <summary>Fills both App Store country pickers (search filters and Settings) and selects the saved one.</summary>
        private void InitCountryPickers()
        {
            _syncingCountry = true;
            try
            {
                foreach (var box in new[] { SearchCountryBox, CountryBox })
                {
                    var stores = Itunes.Stores(_settings.Country);
                    box.ItemsSource = stores;
                    box.SelectedItem = stores.FirstOrDefault(s => s.Value == _settings.Country);
                }
            }
            finally { _syncingCountry = false; }
        }

        /// <summary>Shared by both pickers: saves the country, mirrors it to the other picker, and re-runs the search from the search bar.</summary>
        private void CountryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingCountry || !(((ComboBox)sender).SelectedItem is StoreCountry store) || store.Value == _settings.Country) return;

            _settings.Country = store.Value;
            _settings.Save();
            if (_accounts.Active is Account account)
            {
                account.Country = store.Value;
                SaveAccounts();
            }
            ShowToast(Loc.F("toast_country", store.Code), ToastKind.Success);

            var other = sender == SearchCountryBox ? CountryBox : SearchCountryBox;
            _syncingCountry = true;
            try { other.SelectedItem = ((IEnumerable<StoreCountry>)other.ItemsSource).FirstOrDefault(s => s.Value == store.Value); }
            finally { _syncingCountry = false; }

            if (sender == SearchCountryBox && SearchBox.Text.Trim().Length > 0) _ = SearchAsync();
            _ = LoadChartsAsync();
        }

        private void CopyPassphrase_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(_settings.GetPassphrase());
                ShowToast(Loc.T("toast_pass_copied"), ToastKind.Success);
            }
            catch
            {
                ShowToast(Loc.T("toast_clipboard"), ToastKind.Warning);
            }
        }

        private void ShowPassphraseEdit_Click(object sender, RoutedEventArgs e)
        {
            PassphraseEditPanel.Visibility = PassphraseEditPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            // The menu it was chosen from gives the keyboard back when it closes, which is after this.
            if (PassphraseEditPanel.Visibility == Visibility.Visible) Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => PassphraseBox.Focus()));
        }

        private async void SavePassphrase_Click(object sender, RoutedEventArgs e)
        {
            var p = PassphraseBox.Password;
            if (string.IsNullOrEmpty(p)) { PassphraseBox.Focus(); return; }
            // It is for the session in ipatool's own folder. A wrong one must not replace the one that opens it now.
            var r = await _tool.AuthInfo(_accounts.Default ?? new Account(), p);
            if (EmailIn(r) == null)
            {
                ShowToast(Loc.T("toast_pass_bad"), ToastKind.Warning);
                return;
            }
            _settings.SetPassphrase(p);
            PassphraseBox.Clear();
            PassphraseEditPanel.Visibility = Visibility.Collapsed;
            await RefreshAccountsAsync();
            if (_accounts.Default is Account first && first != _accounts.Active) Use(first);
            ShowToast(Loc.T("toast_pass_ok"), ToastKind.Success);
        }

        private async void ResetSession_Click(object sender, RoutedEventArgs e)
        {
            if (_tool.RunningCount > 0 || _jobs.Any(j => j.State == JobState.Running))
            {
                ShowToast(Loc.T("toast_running_wait"), ToastKind.Warning);
                return;
            }

            if (!Ask(Loc.F("reset_confirm", Math.Max(1, _accounts.All.Count), AppPaths.IpaToolStateDir), Loc.T("reset_title"), danger: true)) return;

            try
            {
                CancelQueued(j => true);
                if (Directory.Exists(AppPaths.IpaToolStateDir)) Directory.Delete(AppPaths.IpaToolStateDir, true);
                if (Directory.Exists(AppPaths.AccountsDir)) Directory.Delete(AppPaths.AccountsDir, true);
                PurchaseCache.DeleteAll(AppPaths.PurchasesDir); // the account may already be unknown here
                _accounts.Clear();
                Use(null);
                ShowToast(Loc.T("toast_reset"), ToastKind.Success);
            }
            catch (Exception ex)
            {
                ShowToast(Loc.F("toast_delete_failed", ex.Message), ToastKind.Error);
            }
        }

        // =====================================================================
        // Log
        // =====================================================================

        private void AppendLog(string line)
        {
            if (LogBox.Text.Length > 400_000) LogBox.Text = LogBox.Text.Substring(LogBox.Text.Length - 200_000);
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
            if (PageLog.Visibility == Visibility.Visible) LogBox.ScrollToEnd();
        }

        private void CopyLog_Click(object sender, RoutedEventArgs e)
        {
            if (CopyLog(PublicLog())) ShowToast(Loc.T("toast_log_copied"), ToastKind.Success);
        }

        private void ClearLog_Click(object sender, RoutedEventArgs e) => LogBox.Clear();

        /// <summary>The log ends up in public bug reports, so whatever leaves the app through a button is without personal data.</summary>
        private string PublicLog() => Feedback.Redact(LogBox.Text, _accounts.All.Select(a => a.Email), _accounts.All.Select(a => a.Name));

        private bool CopyLog(string log)
        {
            try
            {
                SetClipboard(log);
                return true;
            }
            catch
            {
                ShowToast(Loc.T("toast_clipboard"), ToastKind.Warning);
                return false;
            }
        }

        /// <summary>Opens the form with the versions filled in. The log is too long for a link, so it waits in the clipboard.</summary>
        private void ReportBug_Click(object sender, RoutedEventArgs e)
        {
            var log = Feedback.Tail(PublicLog());
            if (log.Length > 0 && CopyLog(log)) ShowToast(Loc.T("toast_report"), ToastKind.Success);
            var device = _device == null ? null : $"{DeviceModels.Name(_device.ProductType)}, {_device.OsName} {_device.OsVersion}";
            OpenPath(Feedback.BugUrl(AppVersion, Updater.InstalledVersion(), Feedback.WindowsVersion(), device));
        }

        private void SuggestIdea_Click(object sender, RoutedEventArgs e) => OpenPath(Feedback.IdeaUrl);

        // =====================================================================
        // Helpers
        // =====================================================================

        /// <param name="inDownloads">There is more about it on the Downloads page, so a button leads there.</param>
        private void ShowToast(string text, ToastKind kind = ToastKind.Info, bool inDownloads = false)
        {
            ToastText.Text = text;
            var button = inDownloads && NavDownloads.IsChecked != true && LoginOverlay.Visibility != Visibility.Visible && SetupOverlay.Visibility != Visibility.Visible;
            ToastView.Visibility = button ? Visibility.Visible : Visibility.Collapsed;
            // Without a button the mouse goes through it, to whatever it covers. With one it does so for a moment, because it can
            // appear under the mouse, and the second click of a double click isn't meant for it.
            Toast.IsHitTestVisible = false;
            _toastReady.Stop();
            if (button) _toastReady.Start();
            _mouseAtToast = Mouse.GetPosition(this);
            PlaceToast();
            switch (kind)
            {
                case ToastKind.Success: ToastIcon.Text = ""; ToastIcon.Foreground = Brush("#7CE0A8"); break;
                case ToastKind.Warning: ToastIcon.Text = ""; ToastIcon.Foreground = Brush("#FFC85C"); break;
                case ToastKind.Error: ToastIcon.Text = ""; ToastIcon.Foreground = Brush("#FF8A8F"); break;
                default: ToastIcon.Text = ""; ToastIcon.Foreground = Brush("#9DB0FF"); break;
            }

            Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
            _toastTimer.Stop();
            _toastTimer.Interval = TimeSpan.FromSeconds(Math.Max(kind == ToastKind.Error ? 6 : 4, Math.Min(12, 2 + text.Length / 15.0))); // time to read it
            _toastTimer.Start();
            if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
                UIElementAutomationPeer.CreatePeerForElement(ToastText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        /// <summary>Above the bar for the ticked apps, which has buttons in the same corner.</summary>
        private void PlaceToast() => Toast.Margin = new Thickness(24, 24, 24, NavPurchases.IsChecked == true && SelectionBar.Visibility == Visibility.Visible ? 96 : 24);

        /// <summary>Stays as long as somebody points at it. A mouse that was there before doesn't count.</summary>
        private void Toast_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.GetPosition(this) != _mouseAtToast) _toastTimer.Stop();
        }

        private void HideToastButton()
        {
            ToastView.Visibility = Visibility.Collapsed;
            Toast.IsHitTestVisible = false;
        }

        private void Toast_MouseLeave(object sender, MouseEventArgs e)
        {
            if (Toast.IsHitTestVisible) _toastTimer.Start();
        }

        private void ToastView_Click(object sender, RoutedEventArgs e)
        {
            CloseDetail();
            CloseVersions();
            NavDownloads.IsChecked = true;
            NavDownloads.Focus(); // the button disappears
            HideToastButton();
            _toastTimer.Start(); // it had stopped while the mouse was there
        }

        /// <summary>Tests answer the questions themselves: a dialog would wait for a click forever.</summary>
        internal static Func<string, bool> Answer { get; set; }

        /// <param name="action">What the button for "yes" says.</param>
        /// <param name="danger">Something gets lost.</param>
        private bool Ask(string question, string action, bool danger = false) =>
            Answer?.Invoke(question) ?? new ConfirmDialog(question, action, danger) { Owner = this }.ShowDialog() == true;

        private static SolidColorBrush Brush(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        /// <summary>Tests look at what would be opened and copied, and leave the browser and the clipboard of the user alone.</summary>
        internal static Action<string> Launch { get; set; } = target => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        internal static Action<string> SetClipboard { get; set; } = Clipboard.SetText;

        private void OpenPath(string target)
        {
            try
            {
                Launch(target);
            }
            catch (Exception ex)
            {
                ShowToast(Loc.F("toast_open_failed", ex.Message), ToastKind.Error);
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            var running = _jobs.Where(j => j.CanCancel).ToList();
            if (running.Count > 0 && !Ask(Loc.F("close_confirm", running.Count), Loc.T("close_action"), danger: true))
            {
                e.Cancel = true;
                return;
            }

            SaveQueueNow(); // before the downloads are stopped: the next start offers to continue them
            _closing = true;
            _deviceTimer.Stop();
            foreach (var j in running) j.Cts?.Cancel();
            _loginCts?.Cancel();
            _versionsCts?.Cancel();
            _purchasesCts?.Cancel();
            Task.WaitAll(_links.Values.Select(l => Task.Run(() => l.Dispose())).ToArray()); // at most a second
        }
    }
}
