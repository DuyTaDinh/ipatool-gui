using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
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
        /// <summary>A phone with "Use it over Wi-Fi" ticked. The cable is in at first.</summary>
        private sealed class OnWifi : IDisposable
        {
            private readonly IDisposable _announced;
            public FakePhone Phone { get; } = new FakePhone();

            public OnWifi(string udid = PhoneA)
            {
                _announced = Phone.Announce(udid);
                Plug(udid);
                Until(() => ((DeviceInfo)Field("_device"))?.Udid == udid, "it is in use");
                Tick(true);
                Until(() => Phone.WifiOn && Saved().FirstOrDefault()?.Udid == udid && Named<CheckBox>("DeviceWifi").IsEnabled, "Wi-Fi is on", () => Named<TextBlock>("ToastText").Text);
            }

            public void Dispose()
            {
                Do(() => Invoke("DeviceWifiStop_Click", null, null));
                _announced.Dispose();
                Phone.Dispose();
            }
        }

        private static WifiLink Link(string udid) => (WifiLink)Invoke("LinkOf", udid);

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
                Until(() => Saved().Single().Address?.StartsWith("127.0.0.") == true, "the address is remembered");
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
        public void Wifi_card_says_calmly_that_the_phone_is_away_and_when_it_looks_again()
        {
            var patience = MainWindow.SearchPatience;
            string Card() => Named<TextBlock>("DeviceGuideTitle").Text + " / " + Named<TextBlock>("DeviceGuideText").Text;
            bool Shown(string name) => Named<FrameworkElement>(name).Visibility == Visibility.Visible;
            using (var wifi = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Beta", "Zeta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running), "one is copied", AllJobs);
                    wifi.Phone.Present = false;
                    Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Looking for Demo’s iPhone over Wi-Fi", "it is looked for", Card);
                }
                // The broken installation can show its error for a moment; then the card settles on looking.
                Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Looking for Demo’s iPhone over Wi-Fi" && Shown("DeviceSearching") &&
                            Named<TextBlock>("DeviceGuideText").Text.StartsWith("Last seen "), "a moving bar, and when it was here", Card);

                try
                {
                    MainWindow.SearchPatience = TimeSpan.Zero;
                    Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Demo’s iPhone isn't on this network right now", "it says so, calmly", Card);
                    Assert.IsFalse(Get(() => Shown("DeviceSearching")), "no bar that moves for ever");
                    Assert.IsTrue(Get(() => Shown("DeviceGuideTips")), "what helps");
                    Until(() => System.Text.RegularExpressions.Regex.IsMatch(Named<TextBlock>("DeviceGuideText").Text, @"^Checking again in \d+ s\. Plug it in to use it right away\.$"),
                        "when it looks again", Card);
                    Until(() => Shown("DeviceAwaiting") && Named<TextBlock>("DeviceAwaitingText").Text == "Apps waiting for it: 1. They install when it's back.",
                        "the app that waits", () => Named<TextBlock>("DeviceAwaitingText").Text);

                    // Not undone without the cable, so it asks first.
                    var asked = Get(() => Questions.Count);
                    Answer = false;
                    Open("NavDevice");
                    Click("DeviceWifiStop");
                    Assert.AreEqual(asked + 1, Get(() => Questions.Count));
                    StringAssert.StartsWith(Get(() => Questions.Last()), "Stop using Demo’s iPhone over Wi-Fi?");
                    Assert.AreEqual(1, Saved().Count, "nothing was forgotten");
                }
                finally
                {
                    MainWindow.SearchPatience = patience;
                    Answer = true;
                }

                wifi.Phone.Present = true;
                Look("User");
                Until(() => Jobs.Single(j => j.App.Name == "Zeta").Install == InstallState.Done, "the app that waited goes on", AllJobs);
                Until(() => !Shown("DeviceAwaiting") && !Flag("_installing"), "nothing waits any more");

                // Back, then away once more: the card starts with "Looking for" again, not with what it said last time.
                OnTheCard("Wi-Fi");
                wifi.Phone.Present = false;
                Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Looking for Demo’s iPhone over Wi-Fi", "it is looked for again", Card);
                StringAssert.StartsWith(Text("DeviceGuideText"), "Last seen ");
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
                    Until(() => Link(PhoneA).Device == null, "the Wi-Fi connection is gone");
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
                using (new Hold("cable-pulled")) // only read when a tool starts, or has finished copying
                {
                    using (new Hold("hold-copy"))
                    {
                        File.Delete(Path.Combine(Data, "cable-pulled"));
                        Install("Zeta", "Theta");
                        Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                        File.WriteAllText(Path.Combine(Data, "cable-pulled"), "");
                        Driver.Phones = new string[0]; // the app hasn't looked yet when the first one fails
                    }
                    Until(() => Jobs.Any(j => j.Install == InstallState.Failed) && Jobs.Any(j => j.Install == InstallState.Done), "one is interrupted, the other one isn't", AllJobs);
                    Assert.IsTrue(Installed().Single().EndsWith(" wifi"), "it went over Wi-Fi");
                }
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
        public void Wifi_phone_that_leaves_without_a_word_costs_one_app_and_not_all()
        {
            using (new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("no-answer")) // the heartbeat goes on, as it does for up to half a minute
                {
                    Drop(Ipa("one.ipa"), Ipa("two.ipa"), Ipa("three.ipa"));
                    Until(() => !Flag("_installing") && Jobs.Count(j => j.StatusText.StartsWith("Waiting for your iPhone.")) == 2, "the others wait", AllJobs);
                    Assert.AreEqual(1, Get(() => Jobs.Count(j => j.Install == InstallState.Failed)), Get(AllJobs));
                    Open("NavDevice");
                    Until(() => Named<TextBlock>("DeviceGuideText").Text.StartsWith("Unlock it. The app keeps trying"), "the page doesn't talk about a cable", () => Named<TextBlock>("DeviceGuideText").Text);
                }
                Until(() => Jobs.Count(j => j.Install == InstallState.Done) == 2, "they go on by themselves", AllJobs);
            }
        }

        /// <summary>Two files for phone A, which leaves the Wi-Fi while the first one is being copied. The second one waits for it.</summary>
        private static string[] OneAppWaits(OnWifi a)
        {
            var files = new[] { Ipa("one.ipa"), Ipa("two.ipa") };
            using (new Hold("hold-copy"))
            {
                Drop(files);
                Until(() => Jobs.Any(j => j.Install == InstallState.Running), "one is being copied", AllJobs);
                a.Phone.Present = false;
                Until(() => !Flag("_installing") && Jobs.Count(j => j.StatusText.StartsWith("Waiting for your iPhone.")) == 1, "the other one waits", AllJobs);
            }
            return files;
        }

        [TestMethod]
        public void Wifi_with_two_phones_uses_the_one_that_apps_wait_for()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new OnWifi(PhoneB))
            using (var a = new OnWifi())
            {
                PullTheCable();
                Until(() => Link(PhoneA)?.Device != null && Link(PhoneB)?.Device != null, "both are connected");
                Look();
                Assert.AreEqual("Demo’s iPhone", Text("DeviceName"), "the one that was on the cable last");
                OneAppWaits(a);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "the other phone is used meanwhile");
                Assert.AreEqual(0, Installed().Length, "nothing goes to the other phone");

                a.Phone.Present = true;
                Until(() => Jobs.Any(j => j.Install == InstallState.Done), "the first phone is found again although the other one is connected", AllJobs);
                StringAssert.StartsWith(Installed().Single(), PhoneA);
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Wifi_apps_go_on_although_another_phone_is_plugged_in(bool byCable)
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var a = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                OneAppWaits(a);
                Plug(PhoneB);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "another one is used");
                Assert.AreEqual(0, Installed().Length);

                if (byCable) Driver.Phones = new[] { PhoneB, PhoneA };
                else a.Phone.Present = true;
                Until(() => Jobs.Any(j => j.Install == InstallState.Done), "the app is installed on the phone that it was meant for", AllJobs);
                Assert.IsTrue(Installed().Single().StartsWith(PhoneA) && Installed().Single().EndsWith(" wifi") != byCable, Installed().Single());
                if (!byCable) Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "after that the one on the cable is used again");
            }
        }

        [TestMethod]
        public void Wifi_app_that_waits_can_go_to_the_phone_that_is_here()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var a = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                var files = OneAppWaits(a);
                Plug(PhoneB);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "another one is used");
                Drop(files);
                Until(() => Jobs.All(j => j.Install == InstallState.Done), "both are installed there", AllJobs);
                Assert.IsTrue(Installed().Length == 2 && Installed().All(l => l.StartsWith(PhoneB)), string.Join(" | ", Installed()));
            }
        }

        [TestMethod]
        public void Wifi_owned_app_that_waits_can_go_to_the_phone_that_is_here()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var a = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Zeta", "Theta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                    a.Phone.Present = false;
                    Until(() => !Flag("_installing") && Jobs.Count(j => j.Install == InstallState.Failed) == 1, "one was interrupted", AllJobs);
                }
                var waits = Get(() => Jobs.Single(j => j.Install == InstallState.Waiting));
                Plug(PhoneB);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone" && Owned.Any(o => o.Primary == PrimaryAction.Install), "another one is used");
                InstallCard(waits.App.Name);
                Until(() => waits.Install == InstallState.Done, "it went to that phone", AllJobs);
                StringAssert.StartsWith(Installed().Single(), PhoneB);
            }
        }

        [TestMethod]
        public void Wifi_takes_over_before_the_page_has_noticed_that_the_cable_is_out()
        {
            using (new OnWifi())
            {
                var timer = (System.Windows.Threading.DispatcherTimer)Field("_deviceTimer");
                Do(timer.Stop); // it also rests while the window is minimized
                try
                {
                    using (new Hold("hold-download"))
                    {
                        Install("Zeta");
                        Until(() => Jobs.Any(j => j.State == JobState.Running), "it is being downloaded", AllJobs);
                        Until(() => !Polling, "nobody looks");
                        File.WriteAllText(Path.Combine(Data, "cable-pulled"), "");
                        Driver.Phones = new string[0];
                    }
                    Until(() => Job("Zeta").Install == InstallState.Done, "it went over Wi-Fi", AllJobs);
                    Assert.IsTrue(Installed().Last().EndsWith(" wifi"));
                }
                finally
                {
                    File.Delete(Path.Combine(Data, "cable-pulled"));
                    Do(timer.Start);
                }
            }
        }

        [TestMethod]
        public void Wifi_can_not_be_turned_off_while_it_is_used()
        {
            using (new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Zeta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running), "it is being copied", AllJobs);
                    Plug(PhoneA);
                    OnTheCard("USB");
                    Assert.IsFalse(Get(() => Named<CheckBox>("DeviceWifi").IsEnabled), "the app that is being copied still goes over Wi-Fi");
                }
                Until(() => Job("Zeta").Install == InstallState.Done && !Flag("_installing"), "it is installed", AllJobs);
                Until(() => Named<CheckBox>("DeviceWifi").IsEnabled, "now it can");
            }
        }

        [TestMethod]
        public void Wifi_phone_that_comes_back_does_not_cost_the_apps_of_the_one_on_the_cable()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var a = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                OneAppWaits(a);
                Plug(PhoneB);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "another one is used");
                using (new Hold("hold-download"))
                {
                    InstallCard("Zeta"); // for phone B
                    Until(() => Jobs.Any(j => j.State == JobState.Running), "it is being downloaded", AllJobs);
                    // Phone A takes over, as it does when phone B only waits for a sign-in.
                    using (new Hold("hold-copy"))
                    {
                        Do(() => Jobs.Single(j => j.State == JobState.Running).Target = new DeviceInfo { Udid = "none", ProductType = "iPhone15,4" });
                        a.Phone.Present = true;
                        Until(() => Named<TextBlock>("DeviceName").Text == "Demo’s iPhone" && Jobs.Any(j => j.Install == InstallState.Running), "phone A is used", AllJobs);
                        Do(() => Jobs.Single(j => j.State == JobState.Running).Target = new DeviceInfo { Udid = PhoneB, ProductType = "iPhone15,4" });
                        File.Delete(Path.Combine(Data, "hold-download"));
                        Until(() => Jobs.Any(j => j.App.Name == "Zeta" && j.Install == InstallState.Waiting), "the download is finished", AllJobs);
                    }
                }
                Until(() => Jobs.All(j => !j.CanCancel), "all have ended", AllJobs);
                Assert.AreEqual(InstallState.Done, Get(() => Job("Zeta").Install), Get(AllJobs));
                Assert.IsTrue(Installed()[0].StartsWith(PhoneA) && Installed()[1].StartsWith(PhoneB), string.Join(" | ", Installed()));
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Wifi_app_that_waits_is_downloaded_again_when_its_file_is_no_use_for_the_other_phone(bool deleted)
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (var a = new OnWifi())
            {
                PullTheCable();
                OnTheCard("Wi-Fi");
                using (new Hold("hold-copy"))
                {
                    Install("Zeta", "Theta");
                    Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                    a.Phone.Present = false;
                    Until(() => !Flag("_installing") && Jobs.Count(j => j.Install == InstallState.Failed) == 1, "one was interrupted", AllJobs);
                }
                var waits = Get(() => Jobs.Single(j => j.Install == InstallState.Waiting));
                if (deleted) File.Delete(waits.OutputPath);
                else Do(() => waits.Account = "somebody@example.com");
                Plug(PhoneB);
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone" && Owned.Any(o => o.Primary == PrimaryAction.Install), "another one is used");
                InstallCard(waits.App.Name);
                Assert.AreEqual(JobState.Queued == waits.State || JobState.Running == waits.State, true, "it is downloaded again");
                Until(() => waits.Install == InstallState.Done, "it went to that phone", AllJobs);
                Assert.AreEqual("demo@example.com", waits.Account);
                StringAssert.StartsWith(Installed().Single(), PhoneB);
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
