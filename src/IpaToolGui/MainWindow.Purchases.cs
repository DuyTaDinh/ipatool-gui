using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using IpaToolGui.Models;
using IpaToolGui.Services;

namespace IpaToolGui
{
    /// <summary>Owned apps: the whole list (cached per Apple ID), text filter, device tabs and multi-select.</summary>
    public partial class MainWindow
    {
        private readonly ObservableCollection<AppItem> _purchaseItems = new ObservableCollection<AppItem>();
        private ICollectionView PurchaseView => CollectionViewSource.GetDefaultView(_purchaseItems);
        /// <summary>Apple ID + platform the list was loaded for; null when nothing is loaded.</summary>
        private string _purchasesKey;
        private DateTime? _purchasesUpdated;
        /// <summary>The last load ended with an error: opening the page tries again.</summary>
        private bool _purchasesFailed;
        private string _purchaseTab = "all";
        private CancellationTokenSource _purchasesCts;

        private void InitPurchases()
        {
            PurchaseResults.ItemsSource = _purchaseItems;
            PurchaseView.Filter = o => o is AppItem app && InTab(app, _purchaseTab) && MatchesText(app, PurchaseFilterBox.Text);
        }

        /// <summary>Shows the cached list at once, then refreshes it. Does nothing when this list is loaded or loading.</summary>
        private async Task ShowPurchasesAsync()
        {
            var key = _accountEmail != null ? FavoritesStore.Key(_accountEmail) + "|" + PurchasePlatform : null;
            if (key == _purchasesKey)
            {
                if (_loggedIn && _purchasesFailed) await LoadPurchasesAsync();
                return;
            }

            _purchasesKey = key;
            _purchasesCts?.Cancel();
            var cached = key == null ? null : PurchaseCache.Load(AppPaths.PurchasesDir, _accountEmail, PurchasePlatform);
            SetPurchases(cached?.Apps.Select(e => e.ToAppItem()) ?? Enumerable.Empty<AppItem>(), cached?.SavedAt);
            _purchasesFailed = key != null; // until it is loaded: signing in again tries it
            if (_loggedIn) await LoadPurchasesAsync();
        }

        private void SetPurchases(IEnumerable<AppItem> items, DateTime? updated)
        {
            var selected = new HashSet<long>(_purchaseItems.Where(i => i.IsSelected && i.Id > 0).Select(i => i.Id));
            var list = items.ToList();
            foreach (var i in list) i.IsSelected = selected.Contains(i.Id);
            _purchaseItems.Clear();
            AddPurchases(list);
            _purchasesUpdated = updated;
            UpdatePurchaseUi();
        }

        private void AddPurchases(List<AppItem> items)
        {
            ApplyFavoriteFlags(items);
            ApplyDeviceFlags(items);
            foreach (var i in items)
            {
                // Not the check box's Click: ticking it with the keyboard or a screen reader must count too.
                i.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(AppItem.IsSelected)) UpdateSelectionBar(); };
                _purchaseItems.Add(i);
            }
        }

        private async Task LoadPurchasesAsync()
        {
            if (!_loggedIn) { ShowLogin(); return; }

            _purchasesCts?.Cancel();
            var cts = _purchasesCts = new CancellationTokenSource();
            var platform = PurchasePlatform;
            var account = _accounts.Active;
            var country = _settings.Country;
            var cached = _purchaseItems.Select(PurchaseEntry.From).ToList();
            var fresh = new List<AppItem>();

            _purchasesFailed = false;
            PurchaseLoadButton.IsEnabled = false;
            PurchaseSpinner.Visibility = Visibility.Visible;
            PurchaseErrorBanner.Visibility = Visibility.Collapsed;
            UpdatePurchaseEmpty();
            try
            {
                for (int page = 1; ; page++)
                {
                    var r = await _tool.ListPurchases(account, page, IpaTool.MaxPurchasePageSize, platform, cts.Token);
                    if (cts.IsCancellationRequested) return;
                    if (!r.Ok)
                    {
                        _purchasesFailed = true;
                        PurchaseErrorText.Text = Errors.Friendly(r.Error);
                        PurchaseErrorBanner.Visibility = Visibility.Visible;
                        HandleToolError(r);
                        return;
                    }

                    var ev = r.Last("apps");
                    var items = (ev?.Objects("apps") ?? Enumerable.Empty<Dictionary<string, object>>())
                        .Select(a => FromIpaTool(a, platform == "iphone" || platform == "ipad" ? "" : platform)).ToList();
                    foreach (var app in items) TagPlatform(app);
                    var total = (int)(ev?.Long("totalCount") ?? 0);
                    fresh.AddRange(items);
                    // ipatool downloads the whole library again for every page. The newest apps come first, so when the
                    // first page and the total haven't changed, the rest hasn't either.
                    if (page == 1 && total > items.Count && cached.Count == total && items.Select(a => a.Id).SequenceEqual(cached.Take(items.Count).Select(c => c.Id)))
                        fresh.AddRange(cached.Skip(items.Count).Select(c => c.ToAppItem()));
                    if (cached.Count == 0) AddPurchases(items); // nothing on screen yet: show pages as they arrive
                    PurchaseInfoText.Text = Loc.F("purchases_loading", fresh.Count, Math.Max(total, fresh.Count));
                    UpdatePurchaseEmpty();
                    if (items.Count == 0 || fresh.Count >= total) break;
                }

                PurchaseCache.Merge(fresh, cached);
                if (cached.Count > 0) SetPurchases(fresh, DateTime.UtcNow);
                _purchasesUpdated = DateTime.UtcNow;
                UpdatePurchaseUi();

                await Itunes.EnrichAsync(fresh, country);
                if (cts.IsCancellationRequested) return;
                foreach (var app in fresh) app.Version = app.LatestVersion;
                ApplyDeviceFlags(fresh);
                foreach (var app in fresh) app.RefreshAll();
                UpdatePurchaseUi();
                SavePurchases(account.Email, platform, fresh);
            }
            finally
            {
                if (_purchasesCts == cts)
                {
                    PurchaseSpinner.Visibility = Visibility.Collapsed;
                    PurchaseLoadButton.IsEnabled = true;
                    UpdatePurchaseUi();
                }
            }
        }

        /// <summary>
        /// "All" also lists apps for other platforms. Tagged with theirs, a Mac or Vision Pro app is looked up and
        /// downloaded as one, instead of failing because no iPhone version exists.
        /// </summary>
        private static void TagPlatform(AppItem app)
        {
            if (app.Platform.Length == 0 && app.Platforms.Count > 0 && !AppStatus.IsDeviceApp(app)) app.Platform = app.Platforms[0];
        }

        private void SavePurchases(string account, string platform, List<AppItem> items)
        {
            try { PurchaseCache.Save(AppPaths.PurchasesDir, account, platform, items); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppendLog(Loc.F("log_purchases_cache_failed", ex.Message));
            }
        }

        // ------------------------------------------------------------------ filter and tabs

        private static bool InTab(AppItem app, string tab)
        {
            switch (tab)
            {
                case "missing": return app.OnDevice == null && AppStatus.RunsOn(app, app.Device);
                case "installed": return app.OnDevice != null;
                case "updates": return app.Primary == PrimaryAction.Update;
                default: return true;
            }
        }

        private static bool MatchesText(AppItem app, string text)
        {
            var q = (text ?? "").Trim();
            return q.Length == 0 || new[] { app.DisplayName, app.BundleId, app.Seller, app.Id > 0 ? app.Id.ToString() : null }
                .Any(s => !string.IsNullOrEmpty(s) && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private int CountInTab(string tab) => _purchaseItems.Count(i => InTab(i, tab));

        /// <summary>Tabs need to know what is on the device, so without that only "All" makes sense.</summary>
        private void UpdatePurchaseUi()
        {
            if (PurchaseEmpty == null) return; // during InitializeComponent

            var compare = _deviceApps != null && _purchaseItems.Any(AppStatus.IsDeviceApp);
            if (!compare && _purchaseTab != "all") PurchaseTabAll.IsChecked = true;
            PurchaseTabs.Visibility = compare ? Visibility.Visible : Visibility.Collapsed;
            if (compare)
            {
                PurchaseTabAll.Content = $"{Loc.T("tab_all")}  {_purchaseItems.Count}";
                PurchaseTabMissing.Content = $"{Loc.F("tab_missing", _device.Kind)}  {CountInTab("missing")}";
                PurchaseTabInstalled.Content = $"{Loc.F("tab_installed", _device.Kind)}  {CountInTab("installed")}";
                PurchaseTabUpdates.Content = $"{Loc.T("tab_updates")}  {CountInTab("updates")}";
            }

            var updates = CountInTab("updates");
            UpdateAllButton.Visibility = updates > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateAllButton.Content = Loc.F("update_all", updates);

            if (PurchaseSpinner.Visibility != Visibility.Visible)
                PurchaseInfoText.Text = _purchasesUpdated.HasValue
                    ? Loc.F("purchases_count", _purchaseItems.Count, _purchasesUpdated.Value.ToLocalTime().ToString("g", Loc.Instance.Culture))
                    : "";

            PurchaseView.Refresh();
            UpdatePurchaseEmpty();
            UpdateSelectionBar();
            UpdateDeviceTiles();
        }

        private void UpdatePurchaseEmpty()
        {
            var failed = _purchaseItems.Count == 0 && PurchaseErrorBanner.Visibility == Visibility.Visible; // the banner says it all
            var empty = PurchaseView.IsEmpty && !(_loggedIn && failed);
            PurchaseEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (!empty) return;

            string key;
            if (!_loggedIn) key = "purchases_signed_out";
            else if (_purchaseItems.Count > 0) key = "purchases_nomatch";
            else if (PurchaseSpinner.Visibility == Visibility.Visible) key = "purchases_first_load";
            else key = "purchases_none";
            Bind(PurchaseEmptyTitle, key + "_title");
            Bind(PurchaseEmptyHint, key + "_hint");
            PurchaseSignIn.Visibility = _loggedIn ? Visibility.Collapsed : Visibility.Visible;
        }

        private void PurchaseTab_Checked(object sender, RoutedEventArgs e)
        {
            _purchaseTab = (sender as FrameworkElement)?.Tag as string ?? "all";
            if (_uiReady) { PurchaseView.Refresh(); UpdatePurchaseEmpty(); }
        }

        private void PurchaseFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_uiReady) return;
            PurchaseView.Refresh();
            UpdatePurchaseEmpty();
        }

        private void PurchasePlatform_Checked(object sender, RoutedEventArgs e)
        {
            if (_uiReady && _accountEmail != null && NavPurchases.IsChecked == true) _ = ShowPurchasesAsync();
        }

        private async void PurchaseLoad_Click(object sender, RoutedEventArgs e)
        {
            if (_loggedIn && _purchasesKey == null) await ShowPurchasesAsync();
            else await LoadPurchasesAsync();
        }

        private void ShowPurchaseTab(RadioButton tab)
        {
            PurchaseFilterBox.Text = "";
            NavPurchases.IsChecked = true;
            if (PurchaseTabs.Visibility == Visibility.Visible) tab.IsChecked = true;
        }

        // ------------------------------------------------------------------ selection

        private List<AppItem> Selected => _purchaseItems.Where(i => i.IsSelected).ToList();

        private void UpdateSelectionBar()
        {
            var selected = Selected;
            SelectionBar.Visibility = selected.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            PlaceToast();
            if (selected.Count == 0) return;

            var installable = selected.Count(CanPutOnDevice);
            SelectionText.Text = Loc.F("selection_count", selected.Count);
            SelectionNames.Text = string.Join(", ", selected.Take(4).Select(i => i.DisplayName)) + (selected.Count > 4 ? "…" : "");
            SelectionInstall.Visibility = installable > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (installable > 0) SelectionInstall.Content = Loc.F("selection_install", _device.Kind, installable);
            SelectionDownload.Content = Loc.F("selection_download", selected.Count);
        }

        private void ClearSelection()
        {
            foreach (var i in Selected) i.IsSelected = false;
            UpdateSelectionBar();
        }

        private void SelectionClear_Click(object sender, RoutedEventArgs e) => ClearSelection();

        private void SelectionDownload_Click(object sender, RoutedEventArgs e)
        {
            var apps = Selected;
            ClearSelection();
            foreach (var app in apps) EnqueueDownload(app, null, LatestLabel(app));
        }

        private void SelectionInstall_Click(object sender, RoutedEventArgs e)
        {
            var apps = Selected.Where(CanPutOnDevice).ToList();
            ClearSelection();
            InstallMany(apps);
        }

        private void UpdateAll_Click(object sender, RoutedEventArgs e) =>
            InstallMany(_purchaseItems.Where(i => i.Primary == PrimaryAction.Update).ToList());
    }
}
