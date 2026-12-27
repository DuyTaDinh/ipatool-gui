using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The flows that are easy to break: comparing with the phone, installing several apps, and pulling the cable.</summary>
    [TestClass]
    public partial class MainWindowTests
    {
        internal const string PhoneA = "00008120-000A1B2C3D4E5F60";
        internal const string PhoneB = "00008120-00000000000000BB";
        internal const string LockedPhone = "00008120-000000000000C0C0";
        internal const string RefusedPhone = "00008120-000000000000D0D0";
        private const string UnreadablePhone = "00008120-000000000000E0E0";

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

        internal static IEnumerable<AppItem> Owned => (IEnumerable<AppItem>)Named<ItemsControl>("PurchaseResults").ItemsSource;
        internal static IEnumerable<DownloadJob> Jobs => (IEnumerable<DownloadJob>)Named<ItemsControl>("DownloadList").ItemsSource;
        private static AppItem App(string name) => Owned.Single(a => a.Name == name);
        private static DownloadJob Job(string name) => Jobs.First(j => j.App.Name == name || j.App.BundleId == "com.example." + name.ToLowerInvariant());
        private static string Show(DownloadJob j) => j.App.DisplayName + ": " + j.State + "/" + j.Install + " " + j.StatusText;
        private static string AllJobs() => string.Join(" | ", Jobs.Select(Show));

        [TestInitialize]
        public void Open_owned_apps_with_phone_A()
        {
            Start(Apps);
            Until(() => Named<TextBlock>("AccountEmail").Text == "demo@example.com", "signed in");
            Plug(PhoneA);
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
        internal static object Invoke(string method, params object[] args) =>
            typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Window, args);

        internal static void Poll(string kind) =>
            Invoke("PollDeviceAsync", Enum.Parse(typeof(MainWindow).GetNestedType("Poll", BindingFlags.NonPublic), kind));

        internal static object Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Window);
        internal static bool Flag(string name) => (bool)Field(name);
        internal static bool Polling => !((Task)Field("_poll")).IsCompleted;

        private static void StartLooking(string kind) => Until(() =>
        {
            if (Polling) return false;
            Poll(kind);
            return true;
        }, "the app looks at the phones");

        /// <summary>Makes the app look at the connected phones now, instead of within 3 seconds.</summary>
        internal static void Look(string kind = "Timer")
        {
            StartLooking(kind);
            Until(() => !Polling, "it has looked");
        }

        /// <summary>Connects these phones and nothing else, and makes the app notice it at once.</summary>
        private static void Plug(params string[] phones)
        {
            Driver.Phones = phones;
            Look();
        }

        /// <summary>Until this is disposed, the phone doesn't say anything useful about itself. Installing still works.</summary>
        private sealed class SilentPhone : IDisposable
        {
            public SilentPhone() => Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", "1");
            public void Dispose() => Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null);
        }

        private static int Refusals() => Get(() => Named<TextBox>("LogBox").Text).Split(new[] { "User denied pairing" }, StringSplitOptions.None).Length - 1;

        /// <summary>Until this is disposed, one step doesn't finish: "hold-download", "hold-copy", "hold-info" or "hold-list".</summary>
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

        /// <summary>The main button of an app card, or a version from the list of older ones.</summary>
        private static void InstallCard(string name, string versionId = null) => Do(() => Invoke("InstallApp", App(name), versionId, null));

        private static void Drop(params string[] files) => Do(() => Invoke("InstallFiles", new object[] { files }));

        private static string Summary()
        {
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            return Text("BatchText");
        }

        private static string RetryLabel => Get(() => (string)Named<Button>("BatchRetry").Content);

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
            StringAssert.StartsWith(Get(() => Job("Epsilon").StatusText), "The connection was lost while your iPhone was installing.");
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
                Plug(PhoneB);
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
            Assert.IsFalse(Visible("BatchRetry"), "the user didn't want it");
        }

        [TestMethod]
        public void Retry_failed_leaves_out_what_was_cancelled()
        {
            DownloadJob cancelled;
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Gamma", "Theta");
                Until(() => Jobs.Any() && Job("Gamma").State == JobState.Failed && Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting),
                    "one failed, one is being copied and one waits", AllJobs);
                cancelled = Get(() => Jobs.Single(j => j.Install == InstallState.Waiting));
                Do(() => Invoke("JobCancel_Click", new Button { Tag = cancelled }, null));
            }
            var summary = Summary();
            StringAssert.StartsWith(summary, "1 of 3 ");
            StringAssert.Contains(summary, cancelled.App.DisplayName, "it isn't kept secret");
            Assert.AreEqual("Retry failed (1)", RetryLabel);
            Click("BatchRetry");
            Until(() => Jobs.All(j => !j.CanCancel), "Gamma failed again", AllJobs);
            Assert.AreEqual(InstallState.Cancelled, Get(() => cancelled.Install));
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
            Plug(PhoneB);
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
                Plug(PhoneB);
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
            Plug(RefusedPhone);
            Plug(RefusedPhone, PhoneA);
            Plug(PhoneA);
            Plug(RefusedPhone, PhoneA);
            Assert.AreEqual(before + 1, Refusals(), "it is left alone while another phone is in use");
            Plug(RefusedPhone);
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
                using (new SilentPhone()) Look("User");
            }
            Until(() => Named<Border>("BatchBanner").IsVisible, "the summary is shown", AllJobs);
            StringAssert.StartsWith(Text("BatchText"), "2 of 2 ");
            Do(() => Invoke("ClearFinished_Click", null, null));
            Assert.IsFalse(Visible("BatchBanner"), "the summary goes with the apps it is about");
        }

        [TestMethod]
        public void A_refused_phone_is_asked_again_after_a_quick_reconnect()
        {
            Plug(RefusedPhone);
            var before = Refusals();
            Look();
            Assert.AreEqual(before, Refusals());
            Driver.Connection++; // unplugged and plugged in again between two looks
            Look();
            Assert.AreEqual(before + 1, Refusals());
        }

        [TestMethod]
        public void The_reason_belongs_to_the_phone_that_is_still_there()
        {
            string Reason() => Get(() => Named<TextBox>("DeviceGuideDetail").Text);

            Plug(RefusedPhone, UnreadablePhone);
            StringAssert.Contains(Reason(), "User denied pairing");
            Plug(UnreadablePhone);
            StringAssert.Contains(Reason(), "SSL error");
        }

        [TestMethod]
        public void One_failed_answer_does_not_drop_a_working_phone()
        {
            using (new SilentPhone())
            {
                Look("Refresh");
                Assert.AreEqual(PrimaryAction.Update, Get(() => App("Alpha").Primary));
                StringAssert.Contains(Get(() => Named<TextBox>("LogBox").Text), "Pairing dialog response pending");
                Look("User");
                Assert.AreEqual(PrimaryAction.Download, Get(() => App("Alpha").Primary), "asking on purpose shows the real state");
            }
        }

        [TestMethod]
        public void Check_again_waits_for_a_refresh_that_is_running()
        {
            using (new SilentPhone())
            {
                using (new Hold("hold-list"))
                {
                    StartLooking("Refresh");
                    Do(() => Poll("User"));
                }
                Until(() => App("Alpha").Primary == PrimaryAction.Download, "the real state is shown");
            }
        }

        [TestMethod]
        public void Apps_started_while_checking_again_keep_the_phone()
        {
            using (new SilentPhone())
            {
                using (new Hold("hold-info"))
                {
                    StartLooking("User");
                    Install("Beta", "Theta");
                }
                StringAssert.StartsWith(Summary(), "2 of 2 ");
            }
        }

        [TestMethod]
        public void An_install_that_ends_while_checking_again_keeps_the_phone()
        {
            using (new SilentPhone())
            {
                using (new Hold("hold-info"))
                {
                    using (new Hold("hold-copy"))
                    {
                        Install("Beta");
                        Until(() => Jobs.Any() && Job("Beta").Install == InstallState.Running, "Beta is being copied", AllJobs);
                        StartLooking("User");
                    }
                    Until(() => Job("Beta").Install == InstallState.Done && !Flag("_installing"), "Beta is installed", AllJobs);
                }
                Until(() => !Polling, "the answer is in");
                Assert.AreEqual(PrimaryAction.Update, Get(() => App("Alpha").Primary), "it didn't answer because it was busy");
            }
        }

        [TestMethod]
        public void Every_page_with_apps_reads_an_old_app_list_again()
        {
            File.WriteAllText(Path.Combine(Data, "phone-" + PhoneA + ".txt"), "com.example.beta|Beta|1.0\n"); // installed on the phone itself
            Until(() =>
            {
                if (Polling) return false;
                typeof(MainWindow).GetField("_deviceAppsAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Window, DateTime.UtcNow.AddMinutes(-2));
                Named<RadioButton>("NavFavorites").IsChecked = true;
                return true;
            }, "a page is opened two minutes later");
            Until(() => App("Beta").OnDevice != null, "the new app is noticed");
        }

        [TestMethod]
        public void A_version_chosen_for_one_phone_does_not_go_to_another_without_asking()
        {
            Do(() => Invoke("OpenVersionsAsync", App("Theta")));
            Until(() => ((IEnumerable<VersionItem>)Field("_versions")).Any(), "the versions are listed");
            Plug(PhoneB);
            void Choose() => Do(() => Invoke("VersionDownload_Click", new Button { Tag = ((IEnumerable<VersionItem>)Field("_versions")).First() }, null));

            var asked = Get(() => Questions.Count);
            UiHost.Answer = false;
            try { Choose(); }
            finally { UiHost.Answer = true; }
            Assert.AreEqual(asked + 1, Get(() => Questions.Count));
            StringAssert.StartsWith(Get(() => Questions.Last()), "This was meant for Demo’s iPhone (iPhone 15), but the app is now using Second iPhone (iPhone 15).");
            Assert.AreEqual(0, Get(() => Jobs.Count()), Get(AllJobs));

            Choose();
            Choose(); // the answer counts for this list
            Assert.AreEqual(asked + 2, Get(() => Questions.Count));
            Assert.AreEqual(PhoneB, Get(() => Jobs.Single().Target.Udid));
            Do(() => Invoke("CloseVersions"));
        }

        [TestMethod]
        public void The_list_of_older_versions_says_so_when_the_phone_is_gone()
        {
            Do(() => Invoke("OpenVersionsAsync", App("Theta")));
            Until(() => ((IEnumerable<VersionItem>)Field("_versions")).Any(), "the versions are listed");
            Plug();
            Do(() => Invoke("VersionDownload_Click", new Button { Tag = ((IEnumerable<VersionItem>)Field("_versions")).First() }, null));
            Assert.AreEqual("Connect an iPhone or iPad first.", Text("ToastText"));
            Assert.AreEqual(0, Get(() => Jobs.Count()), "it isn't just downloaded without a word");
            Do(() => Invoke("CloseVersions"));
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
            using (new Hold("hold-copy"))
            {
                InstallFromRow("Delta");
                Assert.AreEqual("1 of 2 apps are now on the device.", Text("BatchText"), "Delta is being tried again");
                Assert.IsFalse(Visible("BatchRetry"), "so there is nothing to retry");
            }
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
        public void An_app_requested_twice_counts_once()
        {
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Gamma");
                Until(() => Jobs.Any() && Job("Gamma").State == JobState.Failed && Job("Beta").Install == InstallState.Running, "Gamma failed while Beta is being copied", AllJobs);
                Install("Gamma"); // a new download, which fails like the first one
                Until(() => Jobs.Count(j => j.State == JobState.Failed) == 2, "Gamma failed again", AllJobs);
            }
            var summary = Summary();
            StringAssert.StartsWith(summary, "1 of 2 ");
            StringAssert.Contains(summary, "•  Gamma: ");
            Assert.AreEqual("Retry failed (1)", RetryLabel);
        }

        [TestMethod]
        public void Installing_an_older_version_corrects_the_summary()
        {
            Install("Beta", "Delta"); // the current Delta needs a newer system
            StringAssert.StartsWith(Summary(), "1 of 2 ");
            InstallCard("Delta", "801");
            Until(() => Jobs.First().Install == InstallState.Done && !Flag("_installing"), "the older version is installed", AllJobs);
            Assert.AreEqual("2 of 2 apps are now on the device.", Text("BatchText"));
        }

        [TestMethod]
        public void A_running_batch_keeps_its_failures_when_the_list_is_cleared()
        {
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Gamma");
                Until(() => Jobs.Any() && Job("Gamma").State == JobState.Failed && Job("Beta").Install == InstallState.Running, "Gamma failed while Beta is being copied", AllJobs);
                Do(() => Invoke("ClearFinished_Click", null, null));
                Assert.AreEqual(2, Get(() => Jobs.Count()), Get(AllJobs));
            }
            StringAssert.StartsWith(Summary(), "1 of 2 ");
        }

        [TestMethod]
        public void Clearing_during_a_batch_removes_what_was_cancelled()
        {
            using (new Hold("hold-copy"))
            {
                Install("Beta", "Theta");
                Until(() => Jobs.Any(j => j.Install == InstallState.Running) && Jobs.Any(j => j.Install == InstallState.Waiting), "one is being copied and one waits", AllJobs);
                Do(() => Invoke("JobCancel_Click", new Button { Tag = Jobs.Single(j => j.Install == InstallState.Waiting) }, null));
                Do(() => Invoke("ClearFinished_Click", null, null));
                Assert.AreEqual(InstallState.Running, Get(() => Jobs.Single().Install), Get(AllJobs));
            }
        }

        [TestMethod]
        public void An_app_that_is_being_installed_is_not_installed_a_second_time_by_its_download()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            Drop(Ipa("com.example.zeta_99000000106_1.0.ipa", "too-new"));
            Until(() => Jobs.Any(j => j.Install == InstallState.Failed), "the phone refuses it", AllJobs);
            Ipa("com.example.zeta_99000000106_1.0.ipa", "\ncom.example.zeta|Zeta|1.0"); // now it accepts it
            using (new Hold("hold-copy"))
            using (new Hold("hold-download"))
            {
                Do(() => Invoke("EnqueueDownload", App("Zeta"), null, "latest", false));
                Until(() => Jobs.Any(j => j.State == JobState.Running), "it is being downloaded", AllJobs);
                InstallCard("Zeta");
                Until(() => Jobs.Any(j => j.Install == InstallState.Running), "the file from before is being copied", AllJobs);
                InstallCard("Zeta");
            }
            Until(() => Jobs.All(j => !j.CanCancel), "both have ended", AllJobs);
            Assert.AreEqual(1, File.ReadAllLines(InstallLog).Length, Get(AllJobs));
        }

        [TestMethod]
        public void A_summary_that_is_down_to_one_app_goes_away()
        {
            Drop(Ipa("com.example.theta_99000000108_0.9.ipa", "too-new"), Ipa("com.example.theta_99000000108_1.0.ipa", "too-new"));
            StringAssert.StartsWith(Summary(), "0 of 2 ");
            Ipa("com.example.theta_99000000108_1.0.ipa", "\ncom.example.theta|Theta|1.0"); // now the phone accepts it
            InstallCard("Theta"); // uses that file, and leaves one app to report
            Assert.IsFalse(Visible("BatchBanner"));
            Until(() => Jobs.Any(j => j.Install == InstallState.Done), "Theta is installed", AllJobs);
            StringAssert.EndsWith(Text("ToastText"), " is now on your iPhone.", "it reports itself");
        }

        [TestMethod]
        public void A_batch_is_reported_before_the_app_list_is_read_again()
        {
            var theta = Ipa("com.example.theta_99000000108_1.0.ipa", "\ncom.example.theta|Theta|1.0");
            using (new Hold("hold-list")) // needed after the second file, because its name doesn't say what it is
            {
                Drop(theta, Ipa("five.ipa"));
                StringAssert.StartsWith(Summary(), "2 of 2 ");
            }
        }

        [TestMethod]
        public void A_file_from_another_Apple_ID_is_downloaded_again()
        {
            Drop(Ipa("com.example.theta_99000000108_1.0.ipa", "other-account"));
            Until(() => Job("Theta").Install == InstallState.Failed, "the phone refuses the file", AllJobs);
            StringAssert.StartsWith(Get(() => Job("Theta").StatusText), "Your iPhone refused the app's signature.");
            InstallCard("Theta"); // the current version is on this PC, but it is of no use
            Until(() => Jobs.Count() == 2 && Jobs.First().Install == InstallState.Done, "a fresh copy is installed", AllJobs);
        }

        [TestMethod]
        public void The_Mac_version_is_not_a_duplicate_of_the_iPhone_version()
        {
            using (new Hold("hold-download"))
            {
                Do(() => Invoke("EnqueueDownload", new AppItem { Id = 99000000108, BundleId = "com.example.theta", Name = "Theta", Platform = "macos" }, null, "latest", false));
                InstallCard("Theta");
                Assert.AreEqual(2, Get(() => Jobs.Count()), Get(AllJobs));
                Assert.IsFalse(Get(() => Jobs.Last().InstallWhenDone), "the Mac version isn't for the phone");
            }
        }

        [TestMethod]
        public void An_older_file_that_is_being_installed_is_not_the_update()
        {
            using (new Hold("hold-copy"))
            {
                Drop(Ipa("com.example.theta_99000000108_0.9.ipa", "\ncom.example.theta|Theta|0.9"));
                Until(() => Jobs.Single().Install == InstallState.Running, "0.9 is being copied", AllJobs);
                InstallCard("Theta");
            }
            Until(() => Jobs.Count() == 2 && Jobs.All(j => j.Install == InstallState.Done), "both are installed", AllJobs);
            Assert.AreEqual("1.0", Get(() => App("Theta").OnDevice.Version));
        }

        [TestMethod]
        public void A_download_folder_that_is_not_there_is_reported()
        {
            var settings = (AppSettings)Field("_settings");
            settings.DownloadFolder = Path.Combine(Data, "settings.json", "x"); // a folder inside a file
            try
            {
                InstallCard("Theta");
                Until(() => Job("Theta").State == JobState.Failed, "the download failed", AllJobs);
                Assert.AreEqual("Downloading “Theta” failed. See Downloads for details.", Text("ToastText"));
            }
            finally { settings.DownloadFolder = Downloads; }
        }

        [TestMethod]
        public void A_retry_on_another_phone_asks_first()
        {
            Install("Beta", "Delta");
            Summary();
            Plug(PhoneB);
            Until(() => Named<TextBlock>("DeviceName").Text == "Second iPhone", "phone B is ready");

            var asked = Get(() => Questions.Count);
            UiHost.Answer = false;
            try
            {
                Click("BatchRetry");
                InstallFromRow("Delta");
            }
            finally { UiHost.Answer = true; }
            Assert.AreEqual(asked + 2, Get(() => Questions.Count));
            StringAssert.StartsWith(Get(() => Questions.Last()), "This was meant for Demo’s iPhone (iPhone 15), but the app is now using Second iPhone (iPhone 15).");
            Assert.AreEqual(InstallState.Failed, Get(() => Job("Delta").Install), "nothing happened");
            Assert.AreEqual("Retry failed (1)", RetryLabel);

            InstallFromRow("Beta"); // it is on phone A already, so this can only mean phone B
            Assert.AreEqual(asked + 2, Get(() => Questions.Count));
            Click("BatchRetry");
            Until(() => Jobs.All(j => !j.CanCancel), "both have ended", AllJobs);
            Assert.AreEqual(PhoneB, Get(() => Job("Delta").Target.Udid));

            Plug(PhoneA);
            WhileAsking = () => Invoke("SetDevice", DeviceStatus.NoDevice, null, null); // the cable is pulled before the answer
            try { InstallFromRow("Delta"); }
            finally { WhileAsking = null; }
            Until(() => Job("Delta").Install == InstallState.Failed, "that is a failure like any other", AllJobs);
            StringAssert.StartsWith(Get(() => Job("Delta").StatusText), "The connection to your iPhone was lost.");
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
        public void An_app_can_be_removed_from_the_phone()
        {
            Do(() => Invoke("ShowDetailAsync", App("Eta")));
            Assert.AreEqual("Remove from iPhone", Text("DetailUninstallText"));

            Answer = false;
            try { Click("DetailUninstallButton"); }
            finally { Answer = true; }
            StringAssert.StartsWith(Get(() => Questions.Last()), "Remove “Eta” from Demo’s iPhone?");
            Assert.IsNotNull(Get(() => App("Eta").OnDevice), "nothing happened");

            Click("DetailUninstallButton");
            Until(() => App("Eta").OnDevice == null && !Flag("_uninstalling"), "Eta is gone from the phone", () => Named<TextBlock>("ToastText").Text);
            Assert.AreEqual("“Eta” was removed from your iPhone.", Text("ToastText"));
            Assert.IsFalse(Visible("DetailUninstallButton"), "there is nothing left to remove");
            Look("Refresh");
            Assert.IsNull(Get(() => App("Eta").OnDevice), "the phone says so too");

            File.WriteAllText(Path.Combine(Data, "uninstall-fails"), "");
            try
            {
                Do(() => Invoke("ShowDetailAsync", App("Alpha")));
                Click("DetailUninstallButton");
                Until(() => !Flag("_uninstalling") && Named<TextBlock>("ToastText").Text.StartsWith("Couldn't"), "the phone refuses", () => Named<TextBlock>("ToastText").Text);
                Assert.AreEqual("Couldn't remove “Alpha”. Your iPhone couldn't remove this app.", Text("ToastText"));
                Assert.IsNotNull(Get(() => App("Alpha").OnDevice));
            }
            finally
            {
                File.Delete(Path.Combine(Data, "uninstall-fails"));
                Do(() => Invoke("CloseDetail"));
            }
        }

        [TestMethod]
        public void Removing_an_app_cancels_the_installation_that_was_on_its_way()
        {
            if (File.Exists(InstallLog)) File.Delete(InstallLog);
            using (new Hold("hold-download"))
            {
                InstallCard("Alpha"); // its update
                Until(() => Job("Alpha").State == JobState.Running, "the update is downloaded", AllJobs);
                Do(() => Invoke("ShowDetailAsync", App("Alpha")));
                Click("DetailUninstallButton");
                Until(() => App("Alpha").OnDevice == null && !Flag("_uninstalling"), "Alpha is gone from the phone", () => Named<TextBlock>("ToastText").Text);
                Assert.AreEqual("“Alpha” was removed from your iPhone. Its installation that was on the way is cancelled; the download goes on.", Text("ToastText"));
            }
            Until(() => Job("Alpha").State == JobState.Done && !Flag("_installing"), "the download ends", AllJobs);
            Assert.AreEqual(InstallState.None, Get(() => Job("Alpha").Install), "the app isn't put back");
            Assert.IsFalse(File.Exists(InstallLog) && File.ReadAllText(InstallLog).Contains("alpha"));
            Do(() => Invoke("CloseDetail"));
        }

        [TestMethod]
        public void Deleting_a_file_removes_every_row_of_it()
        {
            Open("NavDownloads");
            Do(() => Invoke("EnqueueDownload", App("Beta"), null, "latest", false));
            Until(() => Jobs.Count(j => j.App.Name == "Beta" && j.State == JobState.Done) == 1, "Beta is downloaded", AllJobs);
            Do(() => Invoke("EnqueueDownload", App("Beta"), null, "latest", false));
            Until(() => Jobs.Count(j => j.App.Name == "Beta" && j.State == JobState.Done) == 2, "and downloaded again", AllJobs);
            var rows = Get(() => Jobs.Where(j => j.App.Name == "Beta").ToList());
            Assert.AreEqual(rows[0].OutputPath, rows[1].OutputPath, "the same file");
            Assert.IsTrue(Get(() => rows[1].OfferInstall));

            Do(() => Invoke("JobDelete_Click", new Button { Tag = rows[0] }, null));
            Assert.IsFalse(File.Exists(rows[0].OutputPath));
            Assert.IsFalse(Get(() => Jobs.Any(j => j.App.Name == "Beta")), "no row offers to install a file that is gone");
        }

        [TestMethod]
        public void A_downloaded_file_is_deleted_not_hidden()
        {
            var file = Path.Combine(Downloads, "com.example.beta_99000000102_9.9.ipa");
            File.WriteAllText(file, "");
            Open("NavDownloads");
            Do(() => Invoke("ScanDownloadFolder"));
            var job = Get(() => Job("Beta"));
            Assert.IsTrue(Get(() => job.CanDelete && !job.CanHide), "the row offers to delete the file");

            Answer = false;
            try { Do(() => Invoke("JobDelete_Click", new Button { Tag = job }, null)); }
            finally { Answer = true; }
            StringAssert.StartsWith(Get(() => Questions.Last()), "Delete com.example.beta_99000000102_9.9.ipa (");
            Assert.IsTrue(File.Exists(file));

            Do(() => Invoke("JobDelete_Click", new Button { Tag = job }, null));
            Assert.IsFalse(File.Exists(file));
            Assert.IsFalse(Get(() => Jobs.Contains(job)));
            Assert.AreEqual("com.example.beta_99000000102_9.9.ipa was deleted.", Text("ToastText"));
            Do(() => Invoke("ScanDownloadFolder"));
            Assert.IsFalse(Get(() => Jobs.Any(j => j.App.Name == "Beta" || j.App.BundleId == "com.example.beta")), "and it doesn't come back");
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
            Plug();
            Open("NavDevice");
            Until(() => Named<TextBlock>("DeviceGuideTitle").Text == "Connect your iPhone or iPad" && Named<Border>("DeviceGuide").IsVisible, "the guide is shown");
            Assert.AreEqual(PrimaryAction.Download, Get(() => App("Beta").Primary));
            Open("NavPurchases");
            Assert.IsFalse(Visible("PurchaseTabs"));
            Assert.IsFalse(Visible("UpdateAllButton"));
        }
    }
}
