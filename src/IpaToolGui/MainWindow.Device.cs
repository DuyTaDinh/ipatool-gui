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
    /// <summary>The iPhone page: finding the device over USB, comparing apps with it, and the install queue.</summary>
    public partial class MainWindow
    {
        private readonly DeviceTools _deviceTools = new DeviceTools(AppPaths.DeviceToolsDir);
        private DispatcherTimer _deviceTimer;
        private DeviceStatus _deviceStatus = DeviceStatus.NoDevice;
        /// <summary>The devices that were plugged in when their state was last read.</summary>
        private string _pluggedIn;
        /// <summary>The device, only while it is ready to use.</summary>
        private DeviceInfo _device;
        /// <summary>User apps on the device by bundle ID; null until the list has been read.</summary>
        private Dictionary<string, DeviceApp> _deviceApps;
        private DateTime _deviceAppsAt;
        private int _deviceAppsFailures;
        /// <summary>Counts finished installs, to notice one that ended while the app list was being read.</summary>
        private int _installsDone;
        private string _deviceDetail;
        private bool _devicePolling;
        private bool _deviceToolsBusy;
        private bool _installing;
        private Notifier _notifier;

        /// <summary>Jobs started together ("Update all", several selected apps); reported once all of them have ended.</summary>
        private List<DownloadJob> _batch = new List<DownloadJob>();
        private readonly List<DownloadJob> _sinceIdle = new List<DownloadJob>();

        private void InitDevice()
        {
            _notifier = new Notifier(this);
            Closed += (s, e) => _notifier.Dispose();
            _deviceTools.Output += line => Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));
            _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _deviceTimer.Tick += async (s, e) => { if (WindowState != WindowState.Minimized) await PollDeviceAsync(); };
        }

        // ------------------------------------------------------------------ detection

        /// <summary>Asking Apple's driver for the device list is cheap; the tools only run when the answer changed.</summary>
        private async Task PollDeviceAsync(bool force = false)
        {
            if (_devicePolling || _deviceToolsBusy) return;
            _devicePolling = true;
            try
            {
                var usb = (await Usbmux.ListAsync())?.Where(d => d.IsUsb).Select(d => d.Udid).ToList();
                if (usb == null || usb.Count == 0)
                {
                    SetDevice(usb == null ? DeviceStatus.NoDriver : DeviceStatus.NoDevice, null, null);
                    return;
                }

                if (!_deviceTools.IsInstalled)
                {
                    SetDevice(DeviceStatus.ToolsMissing, null, null);
                    return;
                }

                if (force) _deviceAppsFailures = 0;
                else if (_device != null && usb.Contains(_device.Udid))
                {
                    if (_deviceApps == null && _deviceAppsFailures < 3) await LoadDeviceAppsAsync();
                    return;
                }
                // Refused or unreadable: don't ask again every 3 seconds, or the iPhone keeps showing the Trust prompt.
                var pluggedIn = string.Join(" ", usb);
                if (!force && _deviceStatus == DeviceStatus.Error && pluggedIn == _pluggedIn) return;
                _pluggedIn = pluggedIn;

                // Stay with the current device; otherwise take the first one that is ready, or explain what the first one needs.
                (DeviceStatus Status, DeviceInfo Info, string Detail)? found = null;
                foreach (var udid in usb.OrderByDescending(u => u == _device?.Udid))
                {
                    var answer = await _deviceTools.GetInfoAsync(udid);
                    if (found == null || answer.Status == DeviceStatus.Ready) found = answer;
                    if (answer.Status == DeviceStatus.Ready) break;
                }
                var (status, info, detail) = found.Value;
                if (status == DeviceStatus.NotTrusted && (detail ?? "").IndexOf("denied", StringComparison.OrdinalIgnoreCase) >= 0) status = DeviceStatus.Error;
                SetDevice(status, info, detail);
                if (status == DeviceStatus.Ready) await LoadDeviceAppsAsync();
            }
            catch (Exception ex)
            {
                // Runs on a timer: report it once and wait for "Check again" instead of failing every 3 seconds.
                AppendLog(Loc.F("log_device_failed", ex));
                SetDevice(DeviceStatus.Error, null, ex.Message);
            }
            finally
            {
                _devicePolling = false;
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
            _device != null && !_installing && DateTime.UtcNow - _deviceAppsAt > TimeSpan.FromMinutes(1) ? PollDeviceAsync(force: true) : Task.CompletedTask;

        private void SetDevice(DeviceStatus status, DeviceInfo info, string detail)
        {
            var changed = status != _deviceStatus || info?.Udid != _device?.Udid;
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
            foreach (var item in items) item.SetDevice(_device, AppStatus.Find(item, _deviceApps));
        }

        private void UpdateJobDevice(DownloadJob job)
        {
            job.DeviceKind = _device?.Kind;
            job.OnDevice = job.FileVersion != null && AppStatus.Find(job.App, _deviceApps)?.Version == job.FileVersion;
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
                DeviceName.Text = string.IsNullOrWhiteSpace(_device.Name) ? _device.Kind : _device.Name;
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
            Bind(DeviceGuideTitle, key + "_title");
            Bind(DeviceGuideText, key + "_text");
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
        }

        private void TileMissing_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabMissing);
        private void TileInstalled_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabInstalled);
        private void TileUpdates_Click(object sender, RoutedEventArgs e) => ShowPurchaseTab(PurchaseTabUpdates);

        private async void DeviceRefresh_Click(object sender, RoutedEventArgs e)
        {
            DeviceRefresh.IsEnabled = DeviceRetry.IsEnabled = false;
            try { await PollDeviceAsync(force: true); }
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
            await PollDeviceAsync(force: true);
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
                if (job.CanInstall) jobs.Add(job);
            }
            StartBatch(jobs);
            foreach (var job in jobs) QueueInstall(job, _device);
            UpdateBatchBanner();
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

            var local = versionId == null ? LocalFile(app) : null;
            if (local != null)
            {
                QueueInstall(local, _device);
                ShowToast(Loc.F("toast_install_queued", app.DisplayName), ToastKind.Info);
                return local;
            }
            return EnqueueDownload(app, versionId, label ?? LatestLabel(app), install: true);
        }

        private DownloadJob LocalFile(AppItem app) => string.IsNullOrEmpty(app.LatestVersion) ? null : _jobs.FirstOrDefault(j =>
            j.CanInstall && j.FileVersion == app.LatestVersion && File.Exists(j.OutputPath) &&
            (app.Id > 0 ? j.App.Id == app.Id : app.HasBundle && j.App.BundleId == app.BundleId));

        private void InstallMany(List<AppItem> apps)
        {
            if (apps.Count == 0 || !RequireDevice()) return;
            StartBatch(apps.Select(a => InstallApp(a)).Where(j => j != null).ToList());
            UpdateBatchBanner(); // all of them can have failed already: no disk space, say
            NavDownloads.IsChecked = true;
        }

        private void QueueInstall(DownloadJob job, DeviceInfo target)
        {
            job.Target = target;
            job.Indeterminate = true;
            job.Install = InstallState.Waiting;
            job.StatusText = Loc.F("job_install_waiting", target.Kind);
            UpdateDownloadBadge();
            _ = ProcessInstallsAsync();
        }

        /// <summary>One app at a time: a device installs sequentially anyway, and progress stays readable.</summary>
        private async Task ProcessInstallsAsync()
        {
            if (_installing) return;
            _installing = true;
            try
            {
                while (!_closing && _jobs.LastOrDefault(j => j.Install == InstallState.Waiting) is DownloadJob job)
                {
                    await RunInstallAsync(job);
                    JobEnded(job);
                }
            }
            finally
            {
                _installing = false;
            }
            if (!_closing) await PollDeviceAsync(force: true); // storage, and what a cancelled install left behind
        }

        private async Task RunInstallAsync(DownloadJob job)
        {
            var device = job.Target;
            if (_device?.Udid != device.Udid)
            {
                InstallFailed(job, "dev_err_gone", null);
                return;
            }

            job.Cts = new CancellationTokenSource();
            job.Progress = 0;
            job.Indeterminate = true;
            job.Install = InstallState.Running;
            job.StatusText = Loc.F("job_install_copying", device.Kind);

            var installed = AppStatus.Find(job.App, _deviceApps) != null;
            var copied = false;
            var r = await _deviceTools.InstallAsync(device.Udid, job.OutputPath, installed, pct => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (job.Install != InstallState.Running || pct < 0) return;
                copied = true;
                job.Indeterminate = false;
                job.Progress = pct;
                job.StatusText = Loc.F("job_install_progress", device.Kind, pct);
            })), job.Cts.Token);

            if (r.Cancelled)
            {
                job.Install = InstallState.Cancelled;
                // After the copy the device works on its own, and stopping the tool doesn't stop it.
                job.StatusText = copied ? Loc.F("job_install_cancelled_late", device.Kind) : Loc.T("job_install_cancelled");
            }
            else if (!r.Ok)
            {
                InstallFailed(job, r.ErrorKey, r.Detail);
            }
            else
            {
                job.Install = InstallState.Done;
                job.StatusText = $"{Path.GetFileName(job.OutputPath)}  ·  {Loc.F("job_installed", device.Name ?? device.Kind)}";
                _installsDone++;
                if (!InBatch(job)) ShowToast(Loc.F("toast_installed_on", job.App.DisplayName, device.Kind), ToastKind.Success);
                if (_device?.Udid == device.Udid) await NoteInstalledAsync(job);
            }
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
            job.StatusText = Loc.F(key, job.Target.Kind) + (string.IsNullOrEmpty(detail) ? "" : Environment.NewLine + Loc.F("err_details", detail));
            if (!InBatch(job)) ShowToast(Loc.F("toast_install_failed", job.App.DisplayName), ToastKind.Error);
        }

        private void JobInstall_Click(object sender, RoutedEventArgs e)
        {
            var job = JobOf(sender);
            if (job != null && job.CanInstall && RequireDevice()) QueueInstall(job, _device);
        }

        // ------------------------------------------------------------------ summary and notification

        private void StartBatch(List<DownloadJob> jobs)
        {
            _batch = _batch.Where(j => j.CanCancel).Concat(jobs).Distinct().ToList();
            BatchBanner.Visibility = Visibility.Collapsed;
        }

        /// <summary>Called when a job has nothing left to do, whatever the outcome.</summary>
        private void JobEnded(DownloadJob job)
        {
            if (_closing) return;
            UpdateDownloadBadge();
            if (!_sinceIdle.Contains(job)) _sinceIdle.Add(job);
            if (InBatch(job)) UpdateBatchBanner();
            if (_jobs.Any(j => j.CanCancel)) return;

            var ok = _sinceIdle.Count(j => j.Succeeded);
            var install = _sinceIdle.Any(j => j.InstallWhenDone || j.Install != InstallState.None);
            var total = _sinceIdle.Count(j => j.State != JobState.Cancelled && j.Install != InstallState.Cancelled); // the user knows about those
            _sinceIdle.Clear();
            if (total > 0) _notifier.Show(Loc.F(install ? "notify_installed" : "notify_downloaded", ok, total));
        }

        /// <summary>Its result is part of a summary, so it gets no message of its own.</summary>
        private bool InBatch(DownloadJob job) => _batch.Count >= 2 && _batch.Contains(job);

        /// <summary>Shows the summary once every job of the batch has ended.</summary>
        private void UpdateBatchBanner()
        {
            if (_batch.Count < 2 || _batch.Any(j => j.CanCancel)) return;
            var failed = _batch.Where(j => !j.Succeeded).ToList();
            var reasons = failed.GroupBy(j => j.StatusText.Split('\n')[0].Trim()).OrderByDescending(g => g.Count())
                .Select(g => "•  " + string.Join(", ", g.Take(4).Select(j => j.App.DisplayName)) + (g.Count() > 4 ? "…" : "") + ": " + g.Key);
            BatchText.Text = string.Join(Environment.NewLine, new[] { Loc.F("batch_done", _batch.Count - failed.Count, _batch.Count) }.Concat(reasons));
            BatchRetry.Content = Loc.F("batch_retry", failed.Count);
            BatchRetry.Visibility = failed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            BatchBanner.Visibility = Visibility.Visible;
        }

        private void BatchRetry_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireDevice()) return;
            var failed = _batch.Where(j => !j.Succeeded && !j.CanCancel).ToList(); // not the ones retried from their own row
            StartBatch(failed);
            foreach (var job in failed)
            {
                job.Target = _device;
                if (job.State == JobState.Done) QueueInstall(job, _device);
                else RetryDownload(job);
            }
            UpdateBatchBanner();
        }

        /// <summary>A job that left the list can't be retried, so the summary must not offer it.</summary>
        private void ForgetJob(DownloadJob job)
        {
            if (job.Succeeded || !_batch.Remove(job)) return;
            if (_batch.All(j => j.Succeeded)) BatchBanner.Visibility = Visibility.Collapsed;
            else if (BatchBanner.Visibility == Visibility.Visible) UpdateBatchBanner();
        }

        private void BatchClose_Click(object sender, RoutedEventArgs e) => BatchBanner.Visibility = Visibility.Collapsed;
    }
}
