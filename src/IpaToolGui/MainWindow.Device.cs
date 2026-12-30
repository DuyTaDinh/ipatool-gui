using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.Win32;

namespace IpaToolGui
{
    /// <summary>The iPhone page: finding the device, comparing apps with it, and the install queue.</summary>
    public partial class MainWindow
    {
        private readonly DeviceTools _deviceTools = new DeviceTools(AppPaths.DeviceToolsDir);
        private DispatcherTimer _deviceTimer;
        private DeviceStatus _deviceStatus = DeviceStatus.NoDevice;
        /// <summary>Connections of devices that said no or couldn't be read, with the reason. Left alone until they are plugged in again.</summary>
        private readonly Dictionary<string, string> _refused = new Dictionary<string, string>();
        /// <summary>The other ones on a cable, at the last look.</summary>
        private List<string> _plugged = new List<string>();
        /// <summary>The device, only while it is ready to use.</summary>
        private DeviceInfo _device;
        /// <summary>User apps on the device by bundle ID; null until the list has been read.</summary>
        private Dictionary<string, DeviceApp> _deviceApps;
        private DateTime _deviceAppsAt;
        private int _deviceAppsFailures;
        /// <summary>Counts finished installs, to notice one that ended while the app list was being read.</summary>
        private int _installsDone;
        private string _deviceDetail;
        private Task _poll = Task.CompletedTask;
        private bool _checkAgain;
        private bool _deviceToolsBusy;
        private bool _installing;
        private Notifier _notifier;

        /// <summary>
        /// Jobs started together ("Update all", several selected apps). The batch is running until its summary is on
        /// screen; after that the list only serves "Retry failed".
        /// </summary>
        private List<DownloadJob> _batch = new List<DownloadJob>();
        private readonly List<DownloadJob> _sinceIdle = new List<DownloadJob>();

        private void InitDevice()
        {
            _notifier = new Notifier(this);
            Closed += (s, e) => _notifier.Dispose();
            _deviceTools.Output += line => Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));
            _deviceTools.Route = udid => LinkOf(udid)?.RouteAsync();
            _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _deviceTimer.Tick += async (s, e) =>
            {
                if (WindowState != WindowState.Minimized || _jobs.Any(j => j.Install == InstallState.Waiting)) await PollDeviceAsync();
            };
        }

        // ------------------------------------------------------------------ detection

        private enum Poll
        {
            /// <summary>Every few seconds: notices devices that come and go.</summary>
            Timer,
            /// <summary>The app wants fresh values. A device that works stays, whatever happens.</summary>
            Refresh,
            /// <summary>"Check again": forgets what is known and asks everything anew.</summary>
            User,
        }

        /// <summary>One at a time: "Check again" waits for its turn, the others leave it to the one that is running.</summary>
        private async Task PollDeviceAsync(Poll kind = Poll.Timer)
        {
            if (kind == Poll.User)
            {
                if (_checkAgain) return;
                _checkAgain = true;
                while (!_poll.IsCompleted) await Task.WhenAny(_poll);
                _checkAgain = false;
            }
            if (_closing || _deviceToolsBusy || !_poll.IsCompleted) return;
            await (_poll = ReadDevicesAsync(kind));
            ContinueInstalls();
        }

        /// <summary>Asking Apple's driver for the device list is cheap; the tools only run when something may have changed.</summary>
        private async Task ReadDevicesAsync(Poll kind)
        {
            if (kind == Poll.User)
            {
                _deviceTimer.Start();
                foreach (var link in _links.Values) link.Hurry();
            }
            try
            {
                var here = (await Usbmux.ListAsync())?.Where(d => d.IsUsb).ToList();
                _plugged = here?.Where(d => !_refused.ContainsKey(d.Connection)).Select(d => d.Udid).ToList() ?? new List<string>();
                if (here != null) AddWifiDevices(here);
                if (here == null || here.Count == 0)
                {
                    _refused.Clear();
                    SetDevice(here == null ? DeviceStatus.NoDriver : DeviceStatus.NoDevice, null, null);
                    return;
                }

                if (!_deviceTools.IsInstalled)
                {
                    SetDevice(DeviceStatus.ToolsMissing, null, null);
                    return;
                }

                foreach (var gone in _refused.Keys.Except(here.Select(d => d.Connection)).ToList()) _refused.Remove(gone);

                // Apps are on their way to this one, so another device doesn't take its place.
                bool IsBusy(string udid) => udid == _device?.Udid && _jobs.Any(j => IsUnderWay(j) && j.Target?.Udid == udid);
                // After that comes the one that apps wait for. Otherwise a cable says which device is wanted now, more than one
                // that happens to be on Wi-Fi.
                int Rank(UsbDevice d) => IsBusy(d.Udid) ? 8 : (IsAwaited(d.Udid) ? 4 : 0) + (d.IsUsb ? 2 : d.Udid == _settings.WifiDevices.FirstOrDefault()?.Udid ? 1 : 0);

                var current = here.Find(d => d.Udid == _device?.Udid);
                if (kind != Poll.User && current != null && !here.Any(d => Rank(d) > Rank(current) && !_refused.ContainsKey(d.Connection)))
                {
                    NoteConnection(current, _device);

                    if (kind == Poll.Refresh)
                    {
                        // One failed answer (the phone is busy or locked) is no reason to give up a working device.
                        var (state, fresh, problem) = await _deviceTools.GetInfoAsync(_device.Udid);
                        if (state == DeviceStatus.Ready) SetDevice(state, fresh, null);
                        else AppendLog(Loc.F("log_device_failed", problem));
                        await LoadDeviceAppsAsync();
                    }
                    else if (_deviceApps == null && _deviceAppsFailures < 3) await LoadDeviceAppsAsync();
                    return;
                }

                if (kind == Poll.User)
                {
                    _refused.Clear();
                    _deviceAppsFailures = 0;
                }

                (DeviceStatus Status, DeviceInfo Info, string Detail)? found = null;
                UsbDevice foundOn = null;
                foreach (var candidate in here.OrderByDescending(Rank).ThenByDescending(d => d == current).ToList())
                {
                    if (candidate == current && kind != Poll.User) return; // the better one isn't ready, and this one still works
                    if (!_refused.TryGetValue(candidate.Connection, out var detail))
                    {
                        var udid = candidate.Udid;
                        var busy = IsBusy(udid);
                        var answer = await _deviceTools.GetInfoAsync(udid);
                        if (candidate != current && current != null && IsBusy(current.Udid)) return; // somebody has just started to install on that one
                        if (!candidate.IsUsb && LinkOf(udid)?.Device?.Connection != candidate.Connection) continue; // gone meanwhile
                        if (answer.Status != DeviceStatus.Ready && (busy || IsBusy(udid)))
                        {
                            // Apps are on their way to this phone, or were when it was asked. Giving it up would make the next ones fail.
                            AppendLog(Loc.F("log_device_failed", answer.Detail));
                            return;
                        }
                        if (answer.Status != DeviceStatus.Error)
                        {
                            if (found == null || answer.Status > found.Value.Status)
                            {
                                found = answer;
                                foundOn = candidate;
                            }
                            if (answer.Status == DeviceStatus.Ready) break;
                            continue;
                        }
                        detail = answer.Detail ?? "";
                        if (candidate.IsUsb || detail != _deviceDetail) AppendLog(Loc.F("log_device_failed", detail));
                        // Asking every 3 seconds would keep showing the Trust prompt that was just refused. Over Wi-Fi there is no
                        // prompt, and the next answer can be a good one.
                        if (candidate.IsUsb) _refused[candidate.Connection] = detail;
                    }
                    if (found != null) continue;
                    found = (DeviceStatus.Error, null, detail);
                    foundOn = candidate;
                }

                if (found == null) found = (DeviceStatus.NoDevice, null, null);
                if (found.Value.Status == DeviceStatus.Ready) NoteConnection(foundOn, found.Value.Info);
                else if (foundOn != null) SetConnection(foundOn.IsUsb);
                SetDevice(found.Value.Status, found.Value.Info, found.Value.Detail);
                if (_device != null) await LoadDeviceAppsAsync();
            }
            catch (Exception ex)
            {
                // Not foreseen, so don't repeat it every 3 seconds: "Check again" starts the timer again.
                _deviceTimer.Stop();
                AppendLog(Loc.F("log_device_failed", ex));
                SetDevice(DeviceStatus.Error, null, ex.Message);
            }
        }

        private async Task LoadDeviceAppsAsync()
        {
            var udid = _device?.Udid;
            if (udid == null) return;
            List<DeviceApp> apps;
            int installs;
            do
            {
                installs = _installsDone;
                apps = await _deviceTools.ListAppsAsync(udid);
                if (_device?.Udid != udid) return; // unplugged meanwhile
            } while (installs != _installsDone); // the list may be from before that install

            // A failed read keeps the list that was already known.
            if (apps != null) _deviceApps = AppStatus.Index(apps);
            _deviceAppsFailures = apps != null ? 0 : _deviceAppsFailures + 1;
            _deviceAppsAt = DateTime.UtcNow;
            RefreshDeviceFlags();
        }

        /// <summary>Apps and storage also change on the device itself, so a page that shows them re-reads old values.</summary>
        private Task RefreshDeviceAsync() =>
            _device != null && !_installing && DateTime.UtcNow - _deviceAppsAt > TimeSpan.FromMinutes(1) ? PollDeviceAsync(Poll.Refresh) : Task.CompletedTask;

        private void SetDevice(DeviceStatus status, DeviceInfo info, string detail)
        {
            var changed = status != _deviceStatus || detail != _deviceDetail || info?.Udid != _device?.Udid;
            var before = _device?.Udid;
            _deviceStatus = status;
            _deviceDetail = detail;
            _device = status == DeviceStatus.Ready ? info : null;
            if (_device?.Udid != before)
            {
                _deviceApps = null; // never show one phone's apps as another's
                _deviceAppsFailures = 0;
            }
            if (changed || info != null) RefreshDeviceFlags();
        }

        /// <summary>Everything that depends on the device: card buttons, tabs, job buttons and the iPhone page.</summary>
        private void RefreshDeviceFlags()
        {
            ApplyDeviceFlags(_searchItems.Concat(_chartItems).Concat(_purchaseItems).Concat(_favoriteItems));
            if (_detailApp != null && DetailOverlay.Visibility == Visibility.Visible) _ = ShowDetailAsync(_detailApp); // its chips are built in code
            foreach (var job in _jobs) UpdateJobDevice(job);
            UpdatePurchaseUi();
            UpdateDeviceUi();
        }

        private void ApplyDeviceFlags(IEnumerable<AppItem> items)
        {
            var list = items.ToList();
            foreach (var item in list) item.SetDevice(_device, AppStatus.Find(item, _deviceApps));
            LinkJobs(list);
        }

        private void UpdateJobDevice(DownloadJob job)
        {
            job.DeviceKind = _device?.Kind;
            // A file whose name doesn't say its version counts as present on the device it was installed on.
            job.OnDevice = job.FileVersion != null
                ? AppStatus.Find(job.App, _deviceApps)?.Version == job.FileVersion
                : job.Install == InstallState.Done && _device != null && job.Target?.Udid == _device.Udid;
            if (!job.MayStillFinish || !job.OnDevice || job.Install != InstallState.Failed || job.Target.Udid != _device?.Udid) return;
            job.MayStillFinish = false;
            Installed(job); // the connection broke while the device was installing it, and it has finished alone
            if (_batch.Contains(job)) UpdateBatchBanner();
        }

        private static bool CanPutOnDevice(AppItem app) => app.Primary == PrimaryAction.Install || app.Primary == PrimaryAction.Update;

        // ------------------------------------------------------------------ page

        private void UpdateDeviceUi()
        {
            if (DeviceCard == null) return; // during InitializeComponent

            var ready = _device != null;
            DeviceCard.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            DeviceTiles.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            DeviceGuide.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
            DeviceDot.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;

            if (ready)
            {
                _searchSince = null; // the next time it goes away, the card starts with "Looking for" again
                DeviceSearching.Visibility = DeviceGuideTips.Visibility = DeviceAwaiting.Visibility = Visibility.Collapsed;
                NoteSeen(_device.Udid);
                DeviceName.Text = string.IsNullOrWhiteSpace(_device.Name) ? _device.Kind : _device.Name;
                DeviceLink.Text = _deviceOnUsb ? "USB" : "Wi-Fi";
                if (!_wifiBusy)
                {
                    DeviceWifi.IsChecked = UsesWifi(_device.Udid);
                    DeviceWifi.IsEnabled = !_installing || !UsesWifi(_device.Udid); // turning it off now could break the installation
                }
                DeviceWifiHint.Text = Loc.F("dev_wifi_hint", _device.Kind);
                var parts = new List<string> { DeviceModels.Name(_device.ProductType), $"{_device.OsName} {_device.OsVersion}" };
                if (_deviceApps != null) parts.Add(Loc.F("dev_apps", _deviceApps.Count));
                else if (_deviceAppsFailures > 0) parts.Add(Loc.T("dev_apps_unknown"));
                DeviceMeta.Text = string.Join("  ·  ", parts);
                DeviceDiskPanel.Visibility = _device.DiskTotal > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (_device.DiskTotal > 0)
                {
                    DeviceDisk.Value = 100.0 * (_device.DiskTotal - _device.DiskFree) / _device.DiskTotal;
                    DeviceDiskText.Text = Loc.F("dev_disk", Format.Size(_device.DiskFree), Format.Size(_device.DiskTotal));
                }
                UpdateDeviceTiles();
                return;
            }

            string key;
            switch (_deviceStatus)
            {
                case DeviceStatus.NoDriver: key = "dev_nodriver"; break;
                case DeviceStatus.ToolsMissing: key = "dev_tools"; break;
                case DeviceStatus.NotTrusted: key = "dev_trust"; break;
                case DeviceStatus.Error: key = "dev_error"; break;
                default: key = "dev_none"; break;
            }
            var searching = _deviceStatus == DeviceStatus.NoDevice && _settings.WifiDevices.Count > 0;
            if (searching) UpdateSearchCard();
            else
            {
                _searchSince = null;
                DeviceGuideIcon.Text = "\uE8EA";
                Bind(DeviceGuideTitle, key + "_title");
                Bind(DeviceGuideText, _deviceStatus == DeviceStatus.Error && !_deviceOnUsb ? "dev_error_wifi_text" : key + "_text");
                DeviceSearching.Visibility = DeviceGuideTips.Visibility = DeviceAwaiting.Visibility = Visibility.Collapsed;
            }
            DeviceWifiStop.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
            DeviceGuideDetail.Text = _deviceDetail ?? "";
            DeviceGuideDetail.Visibility = _deviceStatus == DeviceStatus.Error && !string.IsNullOrEmpty(_deviceDetail) ? Visibility.Visible : Visibility.Collapsed;
            DeviceStoreButton.Visibility = _deviceStatus == DeviceStatus.NoDriver ? Visibility.Visible : Visibility.Collapsed;
            DeviceToolsButton.Visibility = _deviceStatus == DeviceStatus.ToolsMissing ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateDeviceTiles()
        {
            if (DeviceTiles == null || _device == null) return;
            var known = _deviceApps != null && _purchaseItems.Count > 0;
            string Count(string tab) => known ? CountInTab(tab).ToString() : "–";
            TileMissingCount.Text = Count("missing");
            TileInstalledCount.Text = Count("installed");
            TileUpdatesCount.Text = Count("updates");
            TileMissingTitle.Text = Loc.F("tab_missing", _device.Kind);
            TileInstalledTitle.Text = Loc.F("tab_installed", _device.Kind);
            void Name(DependencyObject tile, string count, string title) => System.Windows.Automation.AutomationProperties.SetName(tile, count + " " + title);
            Name(TileMissing, TileMissingCount.Text, TileMissingTitle.Text);
            Name(TileInstalled, TileInstalledCount.Text, TileInstalledTitle.Text);
            Name(TileUpdates, TileUpdatesCount.Text, Loc.T("tab_updates"));

            // Installing a file is rare. When there are updates, they are what the page is opened for.
            var updates = known ? CountInTab("updates") : 0;
            DeviceUpdateAll.Visibility = updates > 0 ? Visibility.Visible : Visibility.Collapsed;
            DeviceUpdateAll.Content = Loc.F("update_all", updates);
            DevicePick.Style = (Style)FindResource(updates > 0 ? "SecondaryButton" : "PrimaryButton");
        }

        private void TileMissing_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabMissing);
        private void TileInstalled_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabInstalled);
        private void TileUpdates_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabUpdates);

        private async void DeviceRefresh_Click(object sender, RoutedEventArgs e)
        {
            if (_searchSince != null) _searchSince = DateTime.UtcNow; // looking again, on purpose: the card says so
            DeviceRefresh.IsEnabled = DeviceRetry.IsEnabled = false;
            try { await PollDeviceAsync(Poll.User); }
            finally { DeviceRefresh.IsEnabled = DeviceRetry.IsEnabled = true; }
        }

        private void DeviceStore_Click(object sender, RoutedEventArgs e) => OpenPath(DeviceTools.AppleDevicesStoreUrl);

        private async void DeviceTools_Click(object sender, RoutedEventArgs e)
        {
            _deviceToolsBusy = true;
            DeviceToolsButton.IsEnabled = false;
            DeviceToolsProgress.Visibility = Visibility.Visible;
            DeviceToolsProgress.IsIndeterminate = true;
            try
            {
                await _deviceTools.InstallPackageAsync(new Progress<double>(p =>
                {
                    DeviceToolsProgress.IsIndeterminate = p < 0;
                    if (p >= 0) DeviceToolsProgress.Value = p * 100;
                }));
                ShowToast(Loc.T("toast_dev_tools_ready"), ToastKind.Success);
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("log_dev_tools_failed", ex));
                ShowToast(Loc.F("toast_dev_tools_failed", ex.Message), ToastKind.Error);
            }
            finally
            {
                _deviceToolsBusy = false;
                DeviceToolsButton.IsEnabled = true;
                DeviceToolsProgress.Visibility = Visibility.Collapsed;
            }
            await PollDeviceAsync(Poll.User);
        }

        // ------------------------------------------------------------------ install IPA files

        private void DevicePick_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "IPA (*.ipa)|*.ipa", Multiselect = true };
            if (dlg.ShowDialog(this) == true) InstallFiles(dlg.FileNames);
        }

        private static string[] DroppedIpas(DragEventArgs e) =>
            (e.Data.GetData(DataFormats.FileDrop) as string[] ?? new string[0])
            .Where(f => f.EndsWith(".ipa", StringComparison.OrdinalIgnoreCase)).ToArray();

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return; // text dragged into a box keeps working
            e.Effects = DroppedIpas(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            InstallFiles(DroppedIpas(e));
        }

        private void InstallFiles(IReadOnlyCollection<string> files)
        {
            if (files.Count == 0) return;
            if (!RequireDevice()) return;

            var jobs = new List<DownloadJob>();
            foreach (var file in files)
            {
                var job = _jobs.FirstOrDefault(j => string.Equals(j.OutputPath, file, StringComparison.OrdinalIgnoreCase));
                if (job == null)
                {
                    job = JobFromFile(new FileInfo(file));
                    _jobs.Insert(0, job);
                    if (job.App.Id > 0) _ = EnrichScannedAsync(new List<AppItem> { job.App });
                }
                if (!job.CanInstall && !IsMeantForAnother(job)) continue;
                jobs.Add(job);
                ReplaceFailed(job);
            }
            StartBatch(jobs);
            foreach (var job in jobs) QueueInstall(job, _device);
            NavDownloads.IsChecked = true;
        }

        private bool RequireDevice()
        {
            if (_device != null) return true;
            NavDevice.IsChecked = true; // this page says what is missing
            var unplugged = _deviceStatus == DeviceStatus.NoDriver || _deviceStatus == DeviceStatus.NoDevice;
            ShowToast(Loc.T(unplugged ? "toast_no_device" : "toast_device_not_ready"), ToastKind.Warning);
            return false;
        }

        // ------------------------------------------------------------------ download and install

        /// <summary>Puts the app on the device, reusing an IPA of the same version that is already on this PC.</summary>
        private DownloadJob InstallApp(AppItem app, string versionId = null, string label = null)
        {
            if (!RequireDevice()) return null;

            var job = versionId == null ? LocalFile(app) : null;
            if (job != null)
            {
                QueueInstall(job, _device);
                ShowToast(Loc.F("toast_install_queued", app.DisplayName), ToastKind.Info, inDownloads: true);
            }
            else job = EnqueueDownload(app, versionId, label ?? LatestLabel(app), install: true);

            if (job != null) ReplaceFailed(job);
            return job;
        }

        /// <summary>
        /// App Store files only work for the Apple ID that downloaded them. For a file from an earlier session that is
        /// unknown until the device refuses it; after that the app is downloaded again.
        /// </summary>
        private DownloadJob LocalFile(AppItem app) => string.IsNullOrEmpty(app.LatestVersion) ? null : _jobs.FirstOrDefault(j =>
            j.CanInstall && j.FileVersion == app.LatestVersion && AppStatus.IsDeviceApp(j.App) &&
            (app.Id > 0 ? j.App.Id == app.Id : app.HasBundle && j.App.BundleId == app.BundleId) && HasUsableFile(j));

        private bool HasUsableFile(DownloadJob job) => File.Exists(job.OutputPath) &&
            (_accountEmail == null || (job.Account != null ? SameEmail(job.Account, _accountEmail) : !job.Refused));

        private void InstallMany(List<AppItem> apps)
        {
            if (apps.Count == 0 || !RequireDevice()) return;
            StartBatch(apps.Select(a => InstallApp(a)).Where(j => j != null).ToList());
            NavDownloads.IsChecked = true;
            UpdateBatchBanner(); // all of them can have failed already: no disk space, say
        }

        private void QueueInstall(DownloadJob job, DeviceInfo target)
        {
            job.Target = target;
            job.Indeterminate = true;
            job.Install = InstallState.Waiting;
            job.MayStillFinish = false;
            job.StatusText = Loc.F(IsPaused(job) ? "job_install_paused" : "job_install_waiting", target.Kind);
            if (IsPaused(job)) LinkOf(target.Udid)?.Hurry();
            UpdateJobDevice(job); // installed before or not: if it fails this time, it can be tried again
            UpdateDownloadBadge();
            if (SummaryShown) UpdateBatchBanner();
            _ = ProcessInstallsAsync();
        }

        /// <summary>The oldest one that can start: its device is here, or won't come back by itself.</summary>
        private DownloadJob NextInstall() => _jobs.LastOrDefault(j => j.Install == InstallState.Waiting && !IsPaused(j));

        /// <summary>One app at a time: a device installs sequentially anyway, and progress stays readable.</summary>
        private async Task ProcessInstallsAsync()
        {
            if (_installing) return;
            _installing = true;
            UpdateDeviceUi();
            try
            {
                while (!_closing && NextInstall() is DownloadJob job)
                {
                    var udid = job.Target.Udid;
                    if (UsesWifi(udid) && _deviceOnUsb && (await Usbmux.ListAsync())?.Any(d => d.IsUsb && d.Udid == udid) == false)
                    {
                        SetConnection(false); // the cable is out, and the page hasn't noticed yet
                        continue;
                    }
                    if (job.Install != InstallState.Waiting || IsPaused(job)) continue; // cancelled, or its device went away meanwhile

                    var broke = await RunInstallAsync(job);
                    JobEnded(job);
                    // Over Wi-Fi a device can leave without a word. Then the next ones wait for it instead of failing one after the other.
                    if (broke && !_deviceOnUsb && IsHere(udid) && (await _deviceTools.GetInfoAsync(udid)).Status != DeviceStatus.Ready) LinkOf(udid)?.Drop();
                    // After reporting it, because this can take a while.
                    if (job.Install == InstallState.Done && _device?.Udid == job.Target.Udid) await NoteInstalledAsync(job);
                    if (job.Install == InstallState.Done) DeleteInstalledFile(job);
                }
            }
            finally
            {
                _installing = false;
            }
            if (_closing) return;
            UpdateDeviceUi();
            UpdateWaitingInstalls();
            if (_batch.Any(IsPaused)) UpdateBatchBanner();
            ReportWhenIdle();
            await PollDeviceAsync(Poll.Refresh); // storage, and what a cancelled install left behind
        }

        /// <summary>True when it failed because the connection broke.</summary>
        private async Task<bool> RunInstallAsync(DownloadJob job)
        {
            var device = job.Target;
            if (_device?.Udid != device.Udid)
            {
                InstallFailed(job, "dev_err_gone", null);
                return true;
            }

            job.Cts = new CancellationTokenSource();
            job.Progress = 0;
            job.Indeterminate = true;
            job.Install = InstallState.Running;
            job.StatusText = Loc.F("job_install_copying", device.Kind);

            var known = _deviceApps != null;
            var installed = AppStatus.Find(job.App, _deviceApps);
            var copied = false;
            var r = await _deviceTools.InstallAsync(device.Udid, job.OutputPath, installed != null, pct => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (job.Install != InstallState.Running || pct < 0) return;
                copied = true;
                job.Indeterminate = false;
                job.Progress = pct;
                job.StatusText = Loc.F("job_install_progress", device.Kind, pct);
            })), job.Cts.Token, pct => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (job.Install != InstallState.Running || copied) return;
                job.Indeterminate = false;
                job.Progress = pct;
                job.StatusText = Loc.F("job_install_copying_pct", device.Kind, pct);
            })));

            if (r.Cancelled)
            {
                job.Install = InstallState.Cancelled;
                // After the copy the device works on its own, and stopping the tool doesn't stop it.
                job.StatusText = copied ? Loc.F("job_install_cancelled_late", device.Kind) : Loc.T("job_install_cancelled");
            }
            else if (!r.Ok)
            {
                job.Refused = job.WrongAccount = r.ErrorKey == "dev_err_verify";
                var late = copied && r.ErrorKey == "dev_err_gone"; // the device has the whole file and goes on without us
                job.MayStillFinish = late && known && installed?.Version != job.FileVersion;
                InstallFailed(job, late ? "dev_err_gone_late" : r.ErrorKey, r.Detail);
            }
            else
            {
                Installed(job);
                _installsDone++;
                UpdateJobDevice(job);
                if (!InBatch(job)) ShowToast(Loc.F("toast_installed_on", job.App.DisplayName, device.Kind), ToastKind.Success, inDownloads: true);
            }
            return !r.Cancelled && !r.Ok && r.ErrorKey == "dev_err_gone";
        }

        /// <summary>When that is wanted, and only a file that this app downloaded for the installation.</summary>
        private void DeleteInstalledFile(DownloadJob job)
        {
            var path = job.OutputPath;
            if (!_settings.DeleteAfterInstall || !job.InstallWhenDone || job.KeepFile || path == null) return;
            if (_jobs.Any(j => j != job && string.Equals(j.OutputPath, path, StringComparison.OrdinalIgnoreCase))) return; // it was there before, or goes to another device
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppendLog(ex.Message);
                return;
            }
            job.OutputPath = null;
            job.SizeBytes = 0;
            job.StatusText = Loc.F("job_installed", job.Target.Name ?? job.Target.Kind) + "  ·  " + Loc.T("job_file_deleted");
            UpdateDownloadUi();
        }

        private static void Installed(DownloadJob job)
        {
            job.Install = InstallState.Done;
            job.StatusText = $"{Path.GetFileName(job.OutputPath)}  ·  {Loc.F("job_installed", job.Target.Name ?? job.Target.Kind)}";
        }

        /// <summary>Records the new version without re-reading the whole list, unless the file doesn't say what it contains.</summary>
        private async Task NoteInstalledAsync(DownloadJob job)
        {
            if (_deviceApps == null || !job.App.HasBundle || string.IsNullOrEmpty(job.FileVersion))
            {
                await LoadDeviceAppsAsync();
                return;
            }
            _deviceApps[job.App.BundleId] = new DeviceApp { BundleId = job.App.BundleId, Name = job.App.Name, Version = job.FileVersion };
            RefreshDeviceFlags();
        }

        private void InstallFailed(DownloadJob job, string key, string detail)
        {
            job.Install = InstallState.Failed;
            if (detail?.Length > 300) detail = detail.Substring(0, 300) + "…"; // iOS can return a whole paragraph; the log has all of it
            job.StatusText = Loc.F(key, job.Target.Kind) + (string.IsNullOrEmpty(detail) ? "" : Environment.NewLine + Loc.F("err_details", detail));
            if (!InBatch(job)) ShowToast(Loc.F("toast_install_failed", job.App.DisplayName), ToastKind.Error, inDownloads: true);
        }

        private void JobInstall_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job == null || !job.CanInstall || !RequireDevice()) return;
            var device = _device;
            if (MayUse(device, job)) QueueInstall(job, device);
        }

        /// <summary>
        /// When a cable slips, the app goes on with another device that is plugged in. What was meant for the first one
        /// doesn't go there without asking. _device can change while the question is open, so callers keep the one it was about.
        /// </summary>
        private bool MayUse(DeviceInfo device, params DownloadJob[] jobs)
        {
            var other = jobs.FirstOrDefault(j => !j.Succeeded && j.Target != null && j.Target.Udid != device.Udid)?.Target;
            return other == null || MayUse(device, other);
        }

        private bool MayUse(DeviceInfo device, DeviceInfo insteadOf)
        {
            string Name(DeviceInfo d) => string.IsNullOrWhiteSpace(d.Name) ? d.Kind : $"{d.Name} ({DeviceModels.Name(d.ProductType)})";

            return Ask(Loc.F("other_device_confirm", Name(insteadOf), Name(device)), Loc.F("card_install", device.Kind));
        }

        // ------------------------------------------------------------------ uninstalling

        private bool _uninstalling;

        /// <summary>Downloads that install this app on this device when they are done, and installations of it that wait.</summary>
        private List<DownloadJob> InstallsOf(string bundleId, string udid) => _jobs.Where(j => j.Target?.Udid == udid &&
            string.Equals(j.App.BundleId, bundleId, StringComparison.OrdinalIgnoreCase) &&
            (j.Install == InstallState.Waiting || (j.InstallWhenDone && j.Install == InstallState.None && j.State != JobState.Failed && j.State != JobState.Cancelled))).ToList();

        private async void DetailUninstall_Click(object sender, RoutedEventArgs e)
        {
            var app = _detailApp;
            var device = _device;
            var installed = AppStatus.Find(app, _deviceApps);
            if (app == null || device == null || installed == null || _uninstalling) return;
            // The device does one thing at a time, and an installation may be about to put this very app back.
            if (_installing)
            {
                ShowToast(Loc.F("toast_uninstall_wait", device.Kind), ToastKind.Info);
                return;
            }
            var name = string.IsNullOrWhiteSpace(device.Name) ? device.Kind : device.Name;
            if (!Ask(Loc.F("uninstall_confirm", app.DisplayName, name), Loc.F("detail_uninstall", device.Kind), danger: true)) return;
            if (_installing || _uninstalling || _device?.Udid != device.Udid) return; // changed while the question was open

            _uninstalling = true;
            _installing = true; // installations wait, and the page doesn't re-read the device halfway
            UpdateDeviceUi();
            if (_detailApp == app) FillDetail(app, newShots: false, loading: false);
            DeviceResult r;
            try
            {
                r = await _deviceTools.UninstallAsync(device.Udid, installed.BundleId);
            }
            finally
            {
                _installing = false;
                _uninstalling = false;
            }
            if (_closing) return;

            if (r.Ok)
            {
                _installsDone++; // a list read that started before this would still show the app
                if (_device?.Udid == device.Udid) _deviceApps?.Remove(installed.BundleId);
                // What was on its way to this device would put the app right back. The downloads go on: their files stay useful.
                var pending = InstallsOf(installed.BundleId, device.Udid);
                foreach (var job in pending)
                {
                    job.InstallWhenDone = false;
                    if (job.Install != InstallState.Waiting) continue;
                    job.Install = InstallState.Cancelled;
                    job.StatusText = Loc.T("job_install_cancelled");
                    JobEnded(job);
                }
                if (pending.Count > 0) SaveQueueSoon(); // the saved queue mustn't install it after a restart either
                ShowToast(Loc.F(pending.Count > 0 ? "toast_uninstalled_pending" : "toast_uninstalled", app.DisplayName, device.Kind), ToastKind.Success);
            }
            else if (!r.Cancelled) ShowToast(Loc.F("toast_uninstall_failed", app.DisplayName, Loc.F(r.ErrorKey, device.Kind)), ToastKind.Error);
            RefreshDeviceFlags(); // also the detail panel, whose button was waiting
            if (NextInstall() != null) _ = ProcessInstallsAsync(); // queued meanwhile
            else await PollDeviceAsync(Poll.Refresh); // storage
        }

        // ------------------------------------------------------------------ summary and notification

        private bool SummaryShown => BatchBanner.Visibility == Visibility.Visible;

        /// <summary>What is started while a batch is running joins it, so that one summary reports everything.</summary>
        private void StartBatch(List<DownloadJob> jobs)
        {
            if (jobs.Count == 0) return;
            if (SummaryShown) CloseBatch();
            _batch = _batch.Union(jobs).ToList();
        }

        private void CloseBatch()
        {
            _batch.Clear();
            BatchBanner.Visibility = Visibility.Collapsed;
            UpdateDownloadUi();
        }

        /// <summary>Called when a job has nothing left to do, whatever the outcome.</summary>
        private void JobEnded(DownloadJob job)
        {
            if (_closing) return;
            UpdateDownloadBadge();
            if (!_sinceIdle.Contains(job)) _sinceIdle.Add(job);
            if (_batch.Contains(job)) UpdateBatchBanner();
            ReportWhenIdle();
        }

        /// <summary>Waiting for a sign-in or for a device that is away can take days.</summary>
        private bool WaitsForUser(DownloadJob job) => WaitsForSignIn(job) || IsPaused(job);

        /// <summary>Something goes on without the user.</summary>
        private bool IsUnderWay(DownloadJob job) => job.CanCancel && !WaitsForUser(job);

        private void ReportWhenIdle()
        {
            if (_jobs.Any(IsUnderWay)) return;

            var text = EndedText(_sinceIdle);
            _sinceIdle.Clear();
            if (text.Length > 0) _notifier.Show(text);
        }

        /// <summary>One line for installations and one for plain downloads. Cancelled ones don't count: the user knows about them.</summary>
        internal static string EndedText(IEnumerable<DownloadJob> jobs)
        {
            var ended = jobs.Where(j => !j.IsCancelled)
                .ToLookup(j => j.InstallWhenDone || j.Install != InstallState.None);
            return string.Join(Environment.NewLine, new[] { true, false }.Where(installs => ended[installs].Any())
                .Select(installs => Loc.F(installs ? "notify_installed" : "notify_downloaded", ended[installs].Count(j => j.Succeeded), ended[installs].Count())));
        }

        /// <summary>The result of its installation will be in the summary, so there is no message about it now.</summary>
        private bool InBatch(DownloadJob job) => !SummaryShown && _batch.Count >= 2 && _batch.Contains(job);

        /// <summary>What "Retry failed" starts again: not what was cancelled, nor what is being tried again from its own row.</summary>
        private DownloadJob[] Retryable => _batch.Where(j => !j.Succeeded && !j.CanCancel && !j.IsCancelled).ToArray();

        /// <summary>Shows the summary once every job of the batch has ended, and keeps it right when some are tried again one by one.</summary>
        private void UpdateBatchBanner()
        {
            if (_batch.Any(IsUnderWay) && !SummaryShown) return;
            if (_batch.Count < 2)
            {
                _batch.Clear(); // a single job has reported itself
                return;
            }

            var failed = _batch.Where(j => !j.Succeeded && !j.CanCancel).ToList();
            var result = Loc.F("batch_done", _batch.Count(j => j.Succeeded), _batch.Count);
            var reasons = failed.Concat(_batch.Where(WaitsForUser)).GroupBy(j => j.StatusText.Split('\n')[0].Trim()).OrderByDescending(g => g.Count())
                .Select(g => "•  " + string.Join(", ", g.Take(4).Select(j => j.App.DisplayName)) + (g.Count() > 4 ? "…" : "") + ": " + g.Key);
            BatchText.Text = string.Join(Environment.NewLine, new[] { result }.Concat(reasons));
            var retry = Retryable.Length;
            BatchRetry.Content = Loc.F("batch_retry", retry);
            BatchRetry.Visibility = retry > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!SummaryShown && NavDownloads.IsChecked != true) ShowToast(result, failed.Count > 0 ? ToastKind.Warning : ToastKind.Success, inDownloads: true);
            BatchBanner.Visibility = Visibility.Visible;
            UpdateDownloadUi();
            if (_batch.All(j => j.Succeeded)) _batch.Clear();
        }

        private void BatchRetry_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireDevice()) return;
            var device = _device;
            var failed = Retryable;
            if (!MayUse(device, failed)) return;
            StartBatch(failed.ToList());
            foreach (var job in failed) job.Target = device;
            foreach (var job in failed.Where(j => j.State == JobState.Done)) QueueInstall(job, device);
            RetryDownloads(failed.Where(j => j.State != JobState.Done).ToArray());
        }

        /// <summary>A new attempt takes the place of the app's failed one, so that the summary counts every app once.</summary>
        private void ReplaceFailed(DownloadJob job)
        {
            if (!job.App.HasBundle && job.App.Id <= 0) return; // a file that doesn't say which app it is
            var old = _batch.FindIndex(j => j != job && !j.Succeeded && !j.CanCancel && j.App.BundleText == job.App.BundleText);
            if (old < 0) return;
            if (_batch.Contains(job)) _batch.RemoveAt(old);
            else _batch[old] = job;
            if (!SummaryShown) return;
            if (_batch.Count < 2) CloseBatch();
            else UpdateBatchBanner();
        }

        /// <summary>A job that left the list can't be retried, so the summary must not offer it.</summary>
        private void ForgetJob(DownloadJob job)
        {
            if (job.Succeeded || !_batch.Remove(job) || !SummaryShown) return;
            if (_batch.Count < 2 || _batch.All(j => j.Succeeded)) CloseBatch(); // one job has its own buttons
            else UpdateBatchBanner();
        }

        private void BatchClose_Click(object sender, RoutedEventArgs e) => CloseBatch();
    }
}
