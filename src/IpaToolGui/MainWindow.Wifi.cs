using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using IpaToolGui.Models;
using IpaToolGui.Services;

namespace IpaToolGui
{
    /// <summary>
    /// Using a device without the cable. The user turns it on once per device, with the cable in. From then on the app
    /// looks for the device while no cable is in, and apps that are meant for it wait until it is back.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>One for every device that uses it, by UDID. Whoever only uses the cable has nothing listening and nothing searching.</summary>
        private readonly ConcurrentDictionary<string, WifiLink> _links = new ConcurrentDictionary<string, WifiLink>();
        /// <summary>How the device is connected, only meaningful while there is one, or one that can't be read.</summary>
        private bool _deviceOnUsb = true;
        /// <summary>The cable connection on which the device's Wi-Fi setting was looked at.</summary>
        private string _wifiCheckedOn;
        private bool _wifiBusy;

        private bool UsesWifi(string udid) => _settings.WifiDevices.Any(d => d.Udid == udid);

        private WifiLink LinkOf(string udid) => _links.TryGetValue(udid, out var link) ? link : null;

        /// <summary>
        /// Adds the devices that are on Wi-Fi to those on a cable. One is only looked for when it is needed: no cable leads to a
        /// device that works, or apps are waiting for it. Never while its own cable is in.
        /// </summary>
        private void AddWifiDevices(List<UsbDevice> here)
        {
            var plugged = here.Select(d => d.Udid).ToList();
            var works = _device != null && _deviceOnUsb && plugged.Contains(_device.Udid);
            foreach (var saved in _settings.WifiDevices)
            {
                var udid = saved.Udid;
                var link = LinkOf(udid);
                if (link == null)
                {
                    link = _links[udid] = new WifiLink(udid, saved.Address);
                    link.Changed += () => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ContinueInstalls(); // the next look at the devices can take a while
                        _ = PollDeviceAsync();
                    }));
                    link.Failed += reason => Dispatcher.BeginInvoke(new Action(() => AppendLog(Loc.F("log_wifi", reason))));
                }
                link.Search(!plugged.Contains(udid) && (!works || IsAwaited(udid)));
                if (!plugged.Contains(udid) && link.Device is UsbDevice found) here.Add(found);
            }
        }

        private void SetConnection(bool usb)
        {
            if (_deviceOnUsb == usb) return;
            _deviceOnUsb = usb;
            UpdateDeviceUi();
        }

        /// <summary>The device in use is on this connection now. It may have been on another one until a moment ago.</summary>
        private void NoteConnection(UsbDevice connection, DeviceInfo info)
        {
            SetConnection(connection.IsUsb);
            var saved = _settings.WifiDevices.Find(d => d.Udid == connection.Udid);
            if (saved == null) return;
            if (connection.IsUsb)
            {
                if (_wifiCheckedOn == connection.Connection) return;
                _wifiCheckedOn = connection.Connection;
                PreferOnWifi(saved);
                _ = KeepWifiOnAsync(connection);
            }
            else if (LinkOf(saved.Udid)?.Address is string address && (address != saved.Address || info.Name != saved.Name))
            {
                saved.Address = address;
                saved.Name = info.Name;
                _settings.Save();
            }
        }

        /// <summary>With several devices on Wi-Fi the first one is used: the one that was on the cable last.</summary>
        private void PreferOnWifi(WifiDevice device)
        {
            _settings.WifiDevices.Remove(device);
            _settings.WifiDevices.Insert(0, device);
            _settings.Save();
        }

        /// <summary>Apple Devices has the same setting and can turn it off, so it is looked at every time the cable is in.</summary>
        private async Task KeepWifiOnAsync(UsbDevice device)
        {
            if (await WifiLink.EnableAsync(device) is string problem) AppendLog(Loc.F("log_wifi", problem));
        }

        private async void DeviceWifi_Click(object sender, RoutedEventArgs e)
        {
            var device = _device;
            if (device == null || _wifiBusy) return;
            if (DeviceWifi.IsChecked != true)
            {
                ForgetWifi(device.Udid);
                return;
            }

            _wifiBusy = true;
            DeviceWifi.IsEnabled = false;
            try
            {
                var cable = (await Usbmux.ListAsync())?.Find(d => d.IsUsb && d.Udid == device.Udid);
                var problem = cable == null ? "no cable" : await WifiLink.EnableAsync(cable);
                if (problem == null)
                {
                    _wifiCheckedOn = cable.Connection;
                    PreferOnWifi(_settings.WifiDevices.Find(d => d.Udid == device.Udid) ?? new WifiDevice { Udid = device.Udid, Name = device.Name, Kind = device.Kind });
                    ShowToast(Loc.T("dev_wifi_on"), ToastKind.Success);
                }
                else
                {
                    AppendLog(Loc.F("log_wifi", problem));
                    ShowToast(Loc.F("dev_wifi_failed", device.Kind), ToastKind.Error);
                }
            }
            finally
            {
                _wifiBusy = false;
                UpdateDeviceUi();
            }
        }

        private void DeviceWifiStop_Click(object sender, RoutedEventArgs e) => ForgetWifi(_settings.WifiDevices.Select(d => d.Udid).ToArray());

        /// <summary>Back to the cable only. The setting on the device stays: iTunes or another program may be using it.</summary>
        private void ForgetWifi(params string[] udids)
        {
            _settings.WifiDevices.RemoveAll(d => udids.Contains(d.Udid));
            _settings.Save();
            foreach (var udid in udids)
                if (_links.TryRemove(udid, out var link)) _ = Task.Run(() => link.Dispose()); // it waits for its thread
            UpdateDeviceUi();
            ContinueInstalls(); // what was waiting for it has no reason to wait any more
            _ = PollDeviceAsync();
        }

        // ------------------------------------------------------------------ waiting for a device

        /// <summary>
        /// Checked again before every installation: the link knows at once that a device is gone, the page a little later.
        /// </summary>
        private bool IsHere(string udid) => _device?.Udid == udid && (_deviceOnUsb || LinkOf(udid)?.Device != null);

        /// <summary>
        /// On Wi-Fi a device comes and goes, so its apps wait for it. They also wait for one that is plugged in while another
        /// one is in use. Otherwise a device that is only used on a cable was unplugged by somebody, and its apps fail with that reason.
        /// </summary>
        private bool IsPaused(DownloadJob job) => job.Install == InstallState.Waiting && !IsHere(job.Target.Udid) &&
            (UsesWifi(job.Target.Udid) || (_device != null && _plugged.Contains(job.Target.Udid)));

        /// <summary>Apps wait for this device, so it is the one to use as soon as it is there.</summary>
        private bool IsAwaited(string udid) => _jobs.Any(j => j.Target?.Udid == udid && IsPaused(j));

        /// <summary>Starts what waited for the device that is here now.</summary>
        private void ContinueInstalls()
        {
            if (_closing) return;
            UpdateWaitingInstalls();
            if (NextInstall() != null) _ = ProcessInstallsAsync();
        }

        /// <summary>It waits for a device that is away, and can go to the one that is here.</summary>
        private bool IsMeantForAnother(DownloadJob job) => IsPaused(job) && _device != null && job.Target.Udid != _device.Udid;

        private void UpdateWaitingInstalls()
        {
            var changed = false;
            foreach (var job in _jobs.Where(j => j.Install == InstallState.Waiting))
            {
                var text = Loc.F(IsPaused(job) ? "job_install_paused" : "job_install_waiting", job.Target.Kind);
                if (job.StatusText == text) continue;
                job.StatusText = text;
                changed = true;
            }
            if (changed && SummaryShown) UpdateBatchBanner();
        }
    }
}
