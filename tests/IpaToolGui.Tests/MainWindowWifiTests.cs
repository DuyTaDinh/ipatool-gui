using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The same window without the cable: phone A comes and goes on Wi-Fi.</summary>
    public partial class MainWindowTests
    {
        /// <summary>Phone A with "Use it over Wi-Fi" ticked. The cable is in at first.</summary>
        private sealed class OnWifi : IDisposable
        {
            private readonly IDisposable _announced;
            public FakePhone Phone { get; } = new FakePhone();

            public OnWifi()
            {
                _announced = Phone.Announce(PhoneA);
                Driver.Phones = new[] { PhoneA };
                Tick(true);
                Until(() => Phone.WifiOn && Saved().Count == 1 && Named<CheckBox>("DeviceWifi").IsEnabled, "Wi-Fi is on", () => Named<TextBlock>("ToastText").Text);
            }

            public void Dispose()
            {
                Do(() => Invoke("DeviceWifiStop_Click", null, null));
                _announced.Dispose();
                Phone.Dispose();
            }
        }

        private static List<WifiDevice> Saved() => ((AppSettings)Field("_settings")).WifiDevices;

        private static void Tick(bool on)
        {
            Open("NavDevice");
            Do(() => Named<CheckBox>("DeviceWifi").IsChecked = on);
            Click("DeviceWifi");
        }

        private static void PullTheCable()
        {
            Driver.Phones = new string[0];
            Look();
        }

        private static void OnTheCard(string link) => Until(() => Named<Border>("DeviceCard").Visibility == System.Windows.Visibility.Visible && Named<TextBlock>("DeviceLink").Text == link,
            "the phone is on " + link, () => Named<TextBlock>("DeviceGuideTitle").Text + " / " + Named<TextBlock>("DeviceLink").Text);

        private static string[] Installed()
        {
            Until(() => !Flag("_installing"), "the queue has ended", AllJobs);
            return File.Exists(InstallLog) ? File.ReadAllLines(InstallLog) : new string[0];
        }

        [TestMethod]
        public void Wifi_works_without_the_cable()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new OnWifi())
            {
                Assert.AreEqual("USB", Text("DeviceLink"));
                StringAssert.Contains(File.ReadAllText(Path.Combine(Data, "settings.json")), PhoneA);
                PullTheCable();
                OnTheCard("Wi-Fi");
                Until(() => Owned.Count(a => a.OnDevice != null) == 2, "its apps are known");
                Until(() => Saved().Single().Address == "127.0.0.1", "the address is remembered");
                Install("Beta", "Zeta");
                StringAssert.StartsWith(Summary(), "2 of 2 ");
                var installed = Installed();
                Assert.AreEqual(2, installed.Length);
                Assert.IsTrue(installed.All(l => l.StartsWith(PhoneA) && l.EndsWith(" wifi")), string.Join(" | ", installed));

                Plug(PhoneA);
                OnTheCard("USB");
                Install("Theta");
                Until(() => Jobs.Any(j => j.App.Name == "Theta" && j.Install == InstallState.Done), "Theta is installed", AllJobs);
                Assert.IsFalse(Installed().Last().EndsWith(" wifi"), "the cable wins");
            }
        }

        [TestMethod]
        public void Wifi_apps_wait_until_the_phone_is_back()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var wifi = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Beta", "Zeta", "Theta");
                    Until(() => Jobs.Count(j => j.Install == InstallState.Waiting) == 2 && Jobs.Any(j => j.Install == InstallState.Running), "one is copied, two wait", AllJobs);
                    wifi.Phone.Present = false;
                    Until(() => Jobs.Count(j => j.Install == InstallState.Failed) == 1 && Jobs.Count(j => j.StatusText.StartsWith("Waiting for your iPhone.")) == 2,
                        "one was interrupted, the others wait", AllJobs);
                }
                StringAssert.StartsWith(Get(() => Jobs.Single(j => j.Install == InstallState.Failed).StatusText), "The connection to your iPhone was lost.");
                Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Looking for Demo’s iPhone over Wi-Fi" && Flag("_installing") == false, "it is looked for");
                StringAssert.Contains(Summary(), "Waiting for your iPhone.");
                Assert.AreEqual(0, Installed().Length);

                wifi.Phone.Present = true;
                Look("User");
                Until(() => Jobs.Count(j => j.Install == InstallState.Done) == 2, "they go on by themselves", AllJobs);
                OnTheCard("Wi-Fi");
                Until(() => Named<TextBlock>("BatchText").Text.StartsWith("2 of 3 "), "the summary follows", () => Named<TextBlock>("BatchText").Text);
                Click("BatchRetry");
                Until(() => Jobs.All(j => j.Install == InstallState.Done), "the interrupted one works the second time", AllJobs);
                Assert.IsTrue(Installed().All(l => l.EndsWith(" wifi")));
            }
        }

        [TestMethod]
        public void Wifi_that_drops_does_not_touch_an_install_over_the_cable()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var wifi = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                Plug(PhoneA);
                OnTheCard("USB");
                using (new Hold("hold-copy"))
                {
                    Install("Zeta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running), "it is being copied", AllJobs);
                    wifi.Phone.Present = false;
                    Until(() => ((WifiLink)Field("_wifi")).Device == null, "the Wi-Fi connection is gone");
                    Look();
                }
                Until(() => Job("Zeta").Install == InstallState.Done, "it is installed anyway", AllJobs);
                Assert.IsFalse(Installed().Single().EndsWith(" wifi"));
            }
        }

        [TestMethod]
        public void Wifi_takes_over_when_the_cable_is_pulled()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new OnWifi())
            {
                using (new Hold("hold-copy"))
                {
                    Install("Zeta", "Theta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                    PullTheCable();
                    OnTheCard("Wi-Fi");
                }
                Until(() => Jobs.All(j => j.Install == InstallState.Done), "both are installed", AllJobs);
                Assert.IsTrue(Installed().Last().EndsWith(" wifi"), "the second one went over Wi-Fi");
            }
        }

        [TestMethod]
        public void Wifi_phone_steps_back_for_another_one_on_the_cable_unless_it_is_busy()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Zeta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running), "it is being copied", AllJobs);
                    Plug(PhoneB);
                    Assert.AreEqual("Demo’s iPhone", Text("DeviceName"), "apps are on their way to it");
                }
                Until(() => Job("Zeta").Install == InstallState.Done, "it is installed", AllJobs);
                StringAssert.StartsWith(Installed().Single(), PhoneA);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "the one on the cable is used now");
                Assert.AreEqual("USB", Text("DeviceLink"));
                Assert.IsFalse(Get(() => Named<CheckBox>("DeviceWifi").IsChecked == true), "this one doesn't use Wi-Fi");
                PullTheCable();
                Until(() => Named<TextBlock>("DeviceName").Text == "Demo’s iPhone", "and the first one again");
                OnTheCard("Wi-Fi");
                Plug(LockedPhone);
                Assert.AreEqual("Demo’s iPhone", Text("DeviceName"), "a phone that waits for Trust doesn't push out one that works");
            }
        }

        [TestMethod]
        public void Wifi_can_be_turned_off_again()
        {
            using (var wifi = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                wifi.Phone.Present = false;
                Until(() => Named<Button>("DeviceWifiStop").IsVisible, "it is looked for", () => Named<TextBlock>("DeviceGuideTitle").Text);
                Drop(Ipa("one.ipa"));
                Assert.AreEqual(0, Get(() => Jobs.Count()), "there is no phone to install on");
                Open("NavDevice");
                Click("DeviceWifiStop");
                Assert.AreEqual(0, Saved().Count);
                Assert.AreEqual("Connect your iPhone or iPad", Text("DeviceGuideTitle"));
                Assert.IsFalse(Visible("DeviceSearching"));
                Assert.IsTrue(wifi.Phone.WifiOn, "the phone's own setting is left alone");

                wifi.Phone.Present = true;
                Look("User");
                Assert.IsFalse(Visible("DeviceCard"), "it isn't used over Wi-Fi any more");
                Plug(PhoneA);
                Assert.IsFalse(Get(() => Named<CheckBox>("DeviceWifi").IsChecked == true));
            }
        }

        [TestMethod]
        public void Wifi_that_can_not_be_turned_on_says_so()
        {
            Tick(true); // nothing is known about this phone, so there is no pair record
            Until(() => Named<TextBlock>("ToastText").Text.StartsWith("Couldn't turn on Wi-Fi."), "it says so", () => Named<TextBlock>("ToastText").Text);
            Until(() => Named<CheckBox>("DeviceWifi").IsEnabled, "it can be tried again");
            Assert.IsFalse(Get(() => Named<CheckBox>("DeviceWifi").IsChecked == true));
            Assert.AreEqual(0, Saved().Count);
        }

        [TestMethod]
        public void Wifi_install_that_finishes_without_the_PC_is_noticed()
        {
            using (var wifi = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                Install("Epsilon"); // the connection breaks after the copy
                Until(() => Jobs.Any() && Job("Epsilon").Install == InstallState.Failed, "the install failed", AllJobs);
                StringAssert.StartsWith(Get(() => Job("Epsilon").StatusText), "The connection was lost while your iPhone was installing.");
                wifi.Phone.Present = false;
                Until(() => Named<Border>("DeviceGuide").IsVisible || Named<TextBlock>("DeviceGuideTitle").Text.StartsWith("Looking"), "the phone is away");
                File.WriteAllText(Path.Combine(Data, "phone-" + PhoneA + ".txt"), "com.example.epsilon|Epsilon|1.0\n");
                wifi.Phone.Present = true;
                Look("User");
                Until(() => Job("Epsilon").Install == InstallState.Done, "the app sees that it is there", AllJobs);
            }
        }
    }
}
