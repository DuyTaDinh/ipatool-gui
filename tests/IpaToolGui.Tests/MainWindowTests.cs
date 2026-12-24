using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The flows that are easy to break: comparing with the phone, installing several apps, and pulling the cable.</summary>
    [TestClass]
    public class MainWindowTests
    {
        private const string PhoneA = "00008120-000A1B2C3D4E5F60";
        private const string PhoneB = "00008120-00000000000000BB";
        private const string LockedPhone = "00008120-000000000000C0C0";
        private const string RefusedPhone = "00008120-000000000000D0D0";

        // App IDs that don't exist, so the store lookup can't change versions or requirements.
        private const string Apps = @"
99000000101|com.example.alpha|Alpha|2.0|1.0
99000000102|com.example.beta|Beta|1.0
99000000103|com.example.gamma|Gamma|1.0||download-fails
99000000104|com.example.delta|Delta|1.0||too-new
99000000105|com.example.epsilon|Epsilon|1.0||unplugged
99000000106|com.example.zeta|Zeta|1.0
99000000107|com.example.eta|Eta|1.0|1.0
99000000108|com.example.theta|Theta|1.0";

        private static IEnumerable<AppItem> Owned => (IEnumerable<AppItem>)Named<ItemsControl>("PurchaseResults").ItemsSource;
        private static IEnumerable<DownloadJob> Jobs => (IEnumerable<DownloadJob>)Named<ItemsControl>("DownloadList").ItemsSource;
        private static AppItem App(string name) => Owned.Single(a => a.Name == name);
        private static DownloadJob Job(string name) => Jobs.First(j => j.App.Name == name || j.App.BundleId == "com.example." + name.ToLowerInvariant());
        private static string Show(DownloadJob j) => j.App.DisplayName + ": " + j.State + "/" + j.Install + " " + j.StatusText;
        private static string AllJobs() => string.Join(" | ", Jobs.Select(Show));

        [TestInitialize]
        public void Open_owned_apps_with_phone_A()
        {
            Driver.Phones = new[] { PhoneA };
            Start(Apps);
            Until(() => Named<TextBlock>("AccountEmail").Text == "demo@example.com", "signed in");
            Until(() => Named<TextBlock>("DeviceName").Text == "Demo’s iPhone" && Named<Border>("DeviceCard").Visibility == System.Windows.Visibility.Visible, "phone A is ready",
                () => Named<TextBlock>("DeviceGuideTitle").Text);
            Open("NavPurchases");
            Until(() => Owned.Count() == 8 && Named<Button>("PurchaseLoadButton").IsEnabled, "8 owned apps are loaded", () => Named<TextBlock>("PurchaseInfoText").Text);
            // The phone forgets what earlier tests installed. Not while the app reads it: the file would be in use.
            Until(() =>
            {
                if (Polling || Flag("_installing")) return false;
                foreach (var f in Directory.GetFiles(Data, "phone-*.txt")) File.Delete(f);
                Poll("User");
                return true;
            }, "the phone is asked again");
            Until(() => !Polling && Named<Border>("PurchaseTabs").IsVisible && Owned.Count(a => a.OnDevice != null) == 2, "only Alpha and Eta are on the phone");
        }

        [TestCleanup]
        public void Clear_the_queue()
        {
            Until(() => Jobs.All(j => !j.CanCancel), "the queue is empty", AllJobs, 30);
            Do(() =>
            {
                Named<RadioButton>("NavDownloads").IsChecked = true;
                Invoke("ClearFinished_Click", null, null);
                foreach (var a in Owned) a.IsSelected = false;
            });
            foreach (var f in Directory.GetFiles(Downloads)) File.Delete(f);
            NoCrashes();
        }

        /// <summary>For the few actions that need a dialog or a mouse in real life.</summary>
        private static void Invoke(string method, params object[] args) =>
            typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Window, args);

        private static void Poll(string kind) =>
            Invoke("PollDeviceAsync", Enum.Parse(typeof(MainWindow).GetNestedType("Poll", BindingFlags.NonPublic), kind));

        private static bool Flag(string field) => (bool)typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Window);

        private static bool Polling => Flag("_devicePolling");

        /// <summary>Makes the app look at the connected phones now, instead of within 3 seconds.</summary>
        private static void Look(string kind = "Timer")
        {
            Until(() =>
            {
                if (Polling) return false;
                Poll(kind);
                return true;
            }, "the app looks at the phones");
            Until(() => !Polling, "it has looked");
        }

        private static int Refusals() => Get(() => Named<TextBox>("LogBox").Text).Split(new[] { "User denied pairing" }, StringSplitOptions.None).Length - 1;

        /// <summary>Until this is disposed, downloads ("hold-download") or copies to the phone ("hold-copy") don't finish.</summary>
        private sealed class Hold : IDisposable
        {
            private readonly string _file;

            public Hold(string what)
            {
                _file = Path.Combine(Data, what);
                File.WriteAllText(_file, "");
            }

            public void Dispose() => File.Delete(_file);
        }

        private static void Install(params string[] names)
        {
            Open("NavPurchases");
            Do(() => { foreach (var n in names) App(n).IsSelected = true; });
            Click("SelectionInstall");
        }

        [TestMethod]
        public void Owned_apps_are_compared_with_the_phone()
        {
            Assert.AreEqual(PrimaryAction.Update, Get(() => App("Alpha").Primary));
            Assert.AreEqual(PrimaryAction.Install, Get(() => App("Beta").Primary));
            Assert.AreEqual(PrimaryAction.Installed, Get(() => App("Eta").Primary));
            StringAssert.EndsWith(Get(() => (string)Named<RadioButton>("PurchaseTabMissing").Content), "6");
            StringAssert.EndsWith(Get(() => (string)Named<RadioButton>("PurchaseTabUpdates").Content), "1");
            Assert.AreEqual("Update all (1)", Get(() => (string)Named<Button>("UpdateAllButton").Content));
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(Data, "purchases"), "*.json", SearchOption.AllDirectories).Length, "the list is cached");
        }

        [TestMethod]
        public void A_batch_reports_what_failed_and_retries_only_that()
        {
            Install("Beta", "Gamma", "Delta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            var summary = Text("BatchText").Split('\n').Select(l => l.Trim()).ToList();
            StringAssert.StartsWith(summary[0], "1 of 3 ");
            Assert.IsTrue(summary.Contains("•  Gamma: The app is temporarily unavailable on the App Store."), Text("BatchText"));
            Assert.IsTrue(summary.Any(l => l.StartsWith("•  Delta: This version of the app needs a newer system")), Text("BatchText"));
            Assert.AreEqual("Retry failed (2)", Get(() => (string)Named<Button>("BatchRetry").Content));
            Assert.AreEqual(InstallState.Done, Get(() => Job("Beta").Install));
            Assert.AreEqual(JobState.Failed, Get(() => Job("Gamma").State));
            StringAssert.StartsWith(Get(() => Job("Delta").StatusText), "This version of the app needs a newer system");
            Assert.AreEqual(PrimaryAction.Installed, Get(() => App("Beta").Primary), "the card knows the app is on the phone now");
            Assert.IsFalse(Get(() => Job("Beta").OfferInstall), "it is there already");
            Assert.IsTrue(Get(() => Job("Delta").OfferInstall));

            var before = File.ReadAllLines(InstallLog).Length;
            Click("BatchRetry");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the second summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "0 of 2 ");
            Assert.AreEqual(before, File.ReadAllLines(InstallLog).Length, "Beta is not installed again");

            Do(() => Invoke("ClearFinished_Click", null, null));
            Assert.IsFalse(Visible("BatchBanner"), "nothing is left to retry");
        }

        [TestMethod]
        public void Pulling_the_cable_during_an_install_is_a_failure()
        {
            Install("Epsilon");
            Until(() => Jobs.Any() && Job("Epsilon").Install == InstallState.Failed, "the install failed", AllJobs);
            StringAssert.StartsWith(Get(() => Job("Epsilon").StatusText), "The iPhone was disconnected");
            Assert.AreEqual(PrimaryAction.Install, Get(() => App("Epsilon").Primary));
        }

        [TestMethod]
        public void A_queued_app_never_goes_to_another_phone()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new Hold("hold-copy"))
            {
                Install("Zeta", "Theta");
                Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                Driver.Phones = new[] { PhoneB };
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "phone B is ready");
            }
            Until(() => Jobs.All(j => !j.CanCancel), "both have ended", AllJobs);
            Assert.AreEqual(1, Get(() => Jobs.Count(j => j.Install == InstallState.Failed)), Get(AllJobs));
            Assert.IsFalse(File.Exists(InstallLog) && File.ReadAllText(InstallLog).Contains(PhoneB), "something was installed on phone B");
        }

        [TestMethod]
        public void Cancelling_an_install_keeps_the_file()
        {
            using (new Hold("hold-copy"))
            {
                Install("Zeta");
                Until(() => Jobs.Any() && Job("Zeta").Install == InstallState.Running, "Zeta is being copied", AllJobs);
                Do(() => Job("Zeta").Cts.Cancel());
                Until(() => Job("Zeta").Install == InstallState.Cancelled, "the install is cancelled", AllJobs);
            }
            Assert.IsTrue(File.Exists(Get(() => Job("Zeta").OutputPath)));
            Assert.IsTrue(Get(() => Job("Zeta").CanInstall), "it can be installed later");
        }

        private static string Ipa(string name, string behaviour = "")
        {
            var path = Path.Combine(Downloads, name);
            File.WriteAllText(path, behaviour);
            return path;
        }

        [TestMethod]
        public void A_cancelled_install_does_not_count_as_installed()
        {
            using (new Hold("hold-copy"))
            {
                Do(() => Invoke("InstallFiles", new object[] { new[] { Ipa("one.ipa"), Ipa("two.ipa") } }));
                Until(() => Jobs.Any(j => j.Install == InstallState.Running), "the first file is being copied", AllJobs);
                // Whichever is still waiting gets cancelled from its row.
                Do(() =>
                {
                    var waiting = Jobs.Single(j => j.Install == InstallState.Waiting);
                    Invoke("JobCancel_Click", new Button { Tag = waiting }, null);
                });
            }
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "1 of 2 ");
            Assert.AreEqual("Retry failed (1)", Get(() => (string)Named<Button>("BatchRetry").Content));
        }

        [TestMethod]
        public void A_later_single_install_does_not_bring_back_an_old_summary()
        {
            Install("Beta", "Theta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            Click("BatchClose");
            Do(() => Invoke("InstallFiles", new object[] { new[] { Ipa("three.ipa") } }));
            Until(() => Job("three").Install == InstallState.Done, "the file is installed", AllJobs);
            Assert.IsFalse(Visible("BatchBanner"));
        }

        [TestMethod]
        public void A_file_that_is_still_being_written_is_not_listed()
        {
            Ipa("com.example.busy_99000000999_1.0.ipa");
            File.WriteAllText(Path.Combine(Downloads, "com.example.busy_99000000999_1.0.ipa.tmp"), "");
            Ipa("com.example.ready_99000000998_1.0.ipa");
            Open("NavSettings");
            Open("NavDownloads");
            Assert.AreEqual(1, Get(() => Jobs.Count(j => j.App.Id == 99000000998)));
            Assert.AreEqual(0, Get(() => Jobs.Count(j => j.App.Id == 99000000999)));
        }

        [TestMethod]
        public void A_dropped_file_is_installed_and_a_second_phone_does_not_take_over()
        {
            Driver.Phones = new[] { PhoneB, PhoneA };
            var ipa = Ipa("của tôi.ipa");
            Do(() => Invoke("InstallFiles", new object[] { new[] { ipa } }));
            Until(() => Job("của tôi").Install == InstallState.Done, "the dropped file is installed", AllJobs);
            StringAssert.StartsWith(File.ReadAllLines(InstallLog).Last(), PhoneA);

            // The name doesn't say which version it is, but it is clear where it went.
            Assert.IsFalse(Get(() => Job("của tôi").OfferInstall));
            Driver.Phones = new[] { PhoneB };
            Until(() => Job("của tôi").OfferInstall, "it can be installed on phone B");
        }

        [TestMethod]
        public void A_second_install_of_a_file_that_fails_can_be_tried_again()
        {
            var ipa = Ipa("four.ipa");
            Do(() => Invoke("InstallFiles", new object[] { new[] { ipa } }));
            Until(() => Job("four").Install == InstallState.Done, "the file is installed", AllJobs);
            Assert.IsFalse(Get(() => Job("four").OfferInstall));
            File.WriteAllText(ipa, "too-new");
            Do(() => Invoke("InstallFiles", new object[] { new[] { ipa } }));
            Until(() => Job("four").Install == InstallState.Failed, "the phone refuses it now", AllJobs);
            Assert.IsTrue(Get(() => Job("four").OfferInstall));
        }

        [TestMethod]
        public void Asking_again_with_another_phone_during_the_download_installs_it_there()
        {
            using (new Hold("hold-download"))
            {
                Install("Theta");
                Until(() => Jobs.Any() && Job("Theta").State == JobState.Running, "Theta is being downloaded", AllJobs);
                Driver.Phones = new[] { PhoneB };
                Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "phone B is ready");
                Install("Theta");
            }
            Until(() => Job("Theta").Install == InstallState.Done, "Theta is installed", AllJobs);
            Assert.AreEqual(1, Get(() => Jobs.Count()), "it was downloaded once");
            StringAssert.StartsWith(File.ReadAllLines(InstallLog).Last(), PhoneB);
        }

        [TestMethod]
        public void A_phone_that_waits_for_trust_does_not_hide_a_ready_one()
        {
            Driver.Phones = new string[0];
            Until(() => !Named<Border>("DeviceCard").IsVisible && Named<TextBlock>("DeviceGuideTitle").Text == "Connect your iPhone or iPad", "the phone is gone");
            Driver.Phones = new[] { LockedPhone, PhoneA };
            Until(() => Get(() => App("Alpha").Primary) == PrimaryAction.Update, "the ready phone is used");
            Driver.Phones = new[] { RefusedPhone, LockedPhone };
            Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Unlock the device and tap Trust", "the page asks for Trust, although the other one was refused");
            var refusals = Refusals();
            Driver.Phones = new[] { RefusedPhone };
            Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Couldn't read the device", "the page says that it was refused");
            Look();
            Assert.AreEqual(refusals, Refusals(), "it is asked once, not every 3 seconds");
        }

        [TestMethod]
        public void A_refused_phone_is_asked_again_after_it_was_unplugged()
        {
            var before = Refusals();
            foreach (var phones in new[] { new[] { RefusedPhone }, new[] { RefusedPhone, PhoneA }, new[] { PhoneA }, new[] { RefusedPhone, PhoneA } })
            {
                Driver.Phones = phones;
                Look();
            }
            Assert.AreEqual(before + 1, Refusals(), "it is left alone while another phone is in use");
            Driver.Phones = new[] { RefusedPhone };
            Look();
            Assert.AreEqual(before + 2, Refusals(), "it was unplugged in between");
        }

        [DataTestMethod]
        [DataRow("hold-download")]
        [DataRow("hold-copy")]
        public void Checking_again_while_apps_are_on_their_way_keeps_the_phone(string stage)
        {
            using (new Hold(stage))
            {
                Install("Beta", "Theta");
                Until(() => Jobs.Any(j => stage == "hold-copy" ? j.Install == InstallState.Running : j.State == JobState.Running), "the first app is on its way", AllJobs);
                Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", "1"); // the phone doesn't answer just now
                try { Look("User"); }
                finally { Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null); }
            }
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "2 of 2 ");
            Do(() => Invoke("ClearFinished_Click", null, null));
            Assert.IsFalse(Visible("BatchBanner"), "the summary goes with the apps it is about");
        }

        [TestMethod]
        public void One_failed_answer_does_not_drop_a_working_phone()
        {
            Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", "1");
            try
            {
                Do(() => Poll("Refresh"));
                Until(() => !Polling, "the phone was asked");
                Assert.AreEqual(PrimaryAction.Update, Get(() => App("Alpha").Primary));
                StringAssert.Contains(Get(() => Named<TextBox>("LogBox").Text), "Pairing dialog response pending");
                Do(() => Poll("User"));
                Until(() => App("Alpha").Primary == PrimaryAction.Download, "asking on purpose shows the real state");
            }
            finally { Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null); }
        }

        [TestMethod]
        public void Apps_added_to_a_running_batch_do_not_hide_an_earlier_failure()
        {
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Gamma");
                Until(() => Jobs.Any() && Job("Gamma").State == JobState.Failed && Job("Beta").Install == InstallState.Running, "Gamma failed while Beta is being copied", AllJobs);
                Install("Zeta", "Theta");
            }
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "3 of 4 ");
            StringAssert.Contains(Text("BatchText"), "Gamma");
        }

        private static void InstallFromRow(string name) => Do(() =>
        {
            Named<TextBlock>("ToastText").Text = "";
            Invoke("JobInstall_Click", new Button { Tag = Job(name) }, null);
        });

        [TestMethod]
        public void An_app_tried_again_from_its_row_reports_itself_and_corrects_the_summary()
        {
            Install("Beta", "Delta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "1 of 2 ");
            File.WriteAllText(Get(() => Job("Delta").OutputPath), ""); // now the phone accepts it
            InstallFromRow("Delta");
            Until(() => Job("Delta").Install == InstallState.Done && !Flag("_installing"), "Delta is installed", AllJobs);
            Assert.AreEqual("“Delta” is now on your iPhone.", Text("ToastText"));
            Assert.AreEqual("2 of 2 apps are now on the device.", Text("BatchText"));
            Assert.IsFalse(Visible("BatchRetry"));
        }

        [TestMethod]
        public void The_end_of_a_batch_is_announced_on_other_pages()
        {
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Delta");
                Open("NavPurchases");
            }
            Until(() => Named<TextBlock>("ToastText").Text == "1 of 2 apps are now on the device.", "a message says how it went", () => Named<TextBlock>("ToastText").Text);
        }

        [TestMethod]
        public void A_closed_summary_stays_closed()
        {
            Install("Beta", "Delta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            Click("BatchClose");
            InstallFromRow("Delta");
            Until(() => Job("Delta").Install == InstallState.Failed && !Flag("_installing"), "the phone refuses it again", AllJobs);
            Assert.AreEqual("“Delta” wasn't installed. See Downloads for the reason.", Text("ToastText"));
            Assert.IsFalse(Visible("BatchBanner"));
        }

        [TestMethod]
        public void A_retry_that_fails_at_once_does_not_bring_the_summary_back_early()
        {
            Install("Gamma", "Delta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            var gamma = Get(() => Job("Gamma").App);
            var size = gamma.SizeBytes;
            gamma.SizeBytes = 1L << 60; // no drive has room for it
            try
            {
                using (new Hold("hold-copy"))
                {
                    Click("BatchRetry");
                    Until(() => Job("Delta").Install == InstallState.Running, "Delta is being copied", AllJobs);
                    Assert.AreEqual(JobState.Failed, Get(() => Job("Gamma").State));
                    Assert.IsFalse(Visible("BatchBanner"), "Delta hasn't ended yet");
                }
                Until(() => Named<Border>("BatchBanner").IsVisible, "the second summary is shown", AllJobs);
                Assert.AreEqual("Retry failed (2)", Get(() => (string)Named<Button>("BatchRetry").Content));
            }
            finally { gamma.SizeBytes = size; }
        }

        [TestMethod]
        public void The_summary_never_offers_a_job_that_left_the_list()
        {
            Install("Delta", "Epsilon", "Beta");
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            Assert.AreEqual("Retry failed (2)", Get(() => (string)Named<Button>("BatchRetry").Content));

            File.Delete(Get(() => Job("Delta").OutputPath)); // the user tidies up in Explorer
            Open("NavSettings");
            Open("NavDownloads");
            Assert.AreEqual("Retry failed (1)", Get(() => (string)Named<Button>("BatchRetry").Content));
            Assert.IsFalse(Text("BatchText").Contains("Delta"));
            Do(() => Invoke("JobRemove_Click", new Button { Tag = Job("Epsilon") }, null));
            Assert.IsFalse(Visible("BatchBanner"));
        }

        [TestMethod]
        public void Refreshing_an_unchanged_list_asks_for_the_first_page_only()
        {
            int Calls() => Get(() => Named<TextBox>("LogBox").Text).Split(new[] { "ipatool list-purchases" }, StringSplitOptions.None).Length - 1;
            void Refresh(int expected)
            {
                Click("PurchaseLoadButton");
                Until(() => Named<Button>("PurchaseLoadButton").IsEnabled && Owned.Count() == expected, expected + " apps are loaded", () => Named<TextBlock>("PurchaseInfoText").Text, 40);
            }

            Environment.SetEnvironmentVariable("FAKE_PURCHASES", "150");
            try
            {
                Refresh(158);
                var before = Calls();
                Refresh(158);
                Assert.AreEqual(before + 1, Calls());
            }
            finally
            {
                Environment.SetEnvironmentVariable("FAKE_PURCHASES", null);
            }
            Refresh(8); // apps can also disappear
        }

        [TestMethod]
        public void Without_a_phone_the_page_says_what_to_do()
        {
            Driver.Phones = new string[0];
            Open("NavDevice");
            Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Connect your iPhone or iPad" && Named<Border>("DeviceGuide").IsVisible, "the guide is shown");
            Assert.AreEqual(PrimaryAction.Download, Get(() => App("Beta").Primary));
            Open("NavPurchases");
            Assert.IsFalse(Visible("PurchaseTabs"));
            Assert.IsFalse(Visible("UpdateAllButton"));
        }
    }
}
