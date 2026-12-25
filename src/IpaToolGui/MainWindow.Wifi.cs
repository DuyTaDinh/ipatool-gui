using System;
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
        /// <summary>Null until a device uses it: whoever only uses the cable has nothing listening and nothing searching.</summary>
        private WifiLink _wifi;
        /// <summary>How the device is connected, only meaningful while there is one.</summary>
        private bool _deviceOnUsb = true;
        /// <summary>The cable connection on which the device's Wi-Fi setting was looked at.</summary>
        private string _wifiCheckedOn;
        private bool _wifiBusy;

        private bool UsesWifi(string udid) => _settings.WifiDevices.Any(d => d.Udid == udid);

        /// <summary>
        /// Adds the device that is on Wi-Fi to those on a cable. A search only runs while there is no cable: a device that is
        /// plugged in is the one to use, and two heartbeats from one PC get in each other's way.
        /// </summary>
        private void AddWifiDevice(List<UsbDevice> here)
        {
            if (_settings.WifiDevices.Count == 0) return;
            if (_wifi == null)
            {
                _wifi = new WifiLink();
                _wifi.Changed += () => Dispatcher.BeginInvoke(new Action(() => _ = PollDeviceAsync()));
                _wifi.Failed += reason => Dispatcher.BeginInvoke(new Action(() => AppendLog(Loc.F("log_wifi", reason))));
                _deviceTools.Route = _wifi.RouteAsync;
            }

            var awaited = _settings.WifiDevices.OrderByDescending(d => _jobs.Any(j => j.Install == InstallState.Waiting && j.Target.Udid == d.Udid));
            _wifi.Search(here.Count == 0 ? awaited : Enumerable.Empty<WifiDevice>());
            if (_wifi.Device is UsbDevice found && UsesWifi(found.Udid) && here.All(d => d.Udid != found.Udid)) here.Add(found);
        }

        /// <summary>The device in use is on this connection now. It may have been on another one until a moment ago.</summary>
        private void NoteConnection(UsbDevice connection, DeviceInfo info)
        {
            if (_deviceOnUsb != connection.IsUsb)
            {
                _deviceOnUsb = connection.IsUsb;
                UpdateDeviceUi();
            }

            var saved = _settings.WifiDevices.Find(d => d.Udid == connection.Udid);
            if (saved == null) return;
            if (connection.IsUsb)
            {
                if (_wifiCheckedOn == connection.Connection) return;
                _wifiCheckedOn = connection.Connection;
                _ = KeepWifiOnAsync(connection);
            }
            else if (_wifi.AddressOf(saved.Udid) is string address && (address != saved.Address || info.Name != saved.Name))
            {
                saved.Address = address;
                saved.Name = info.Name;
                _settings.Save();
            }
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
                    if (!UsesWifi(device.Udid)) _settings.WifiDevices.Add(new WifiDevice { Udid = device.Udid, Name = device.Name, Kind = device.Kind });
                    _settings.Save();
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
            foreach (var udid in udids) _wifi?.Forget(udid);
            UpdateDeviceUi();
            _ = ProcessInstallsAsync(); // what was waiting for it has no reason to wait any more
        }

        // ------------------------------------------------------------------ waiting for a device

        /// <summary>
        /// Checked again before every installation: the link knows at once that a device is gone, the page a little later.
        /// </summary>
        private bool IsHere(string udid) => _device?.Udid == udid && (_deviceOnUsb || _wifi?.Device?.Udid == udid);

        /// <summary>
        /// On Wi-Fi a device comes and goes, so its apps wait for it. One that is only used on a cable was unplugged by
        /// somebody, and its apps fail with that reason.
        /// </summary>
        private bool IsPaused(DownloadJob job) => job.Install == InstallState.Waiting && UsesWifi(job.Target.Udid) && !IsHere(job.Target.Udid);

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
