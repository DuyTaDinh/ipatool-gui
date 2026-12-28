using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>Downloads that hadn't finished are offered again at the next start, with the Apple ID and device they were meant for.</summary>
    [TestClass]
    public class QueueTests
    {
        private const string Demo = "demo@example.com";
        private readonly MainWindowTests _base = new MainWindowTests();

        private static string QueueFile => Path.Combine(Data, "queue.json");
        private static DownloadJob JobOf(string bundle) => Get(() => Jobs.First(j => j.App.BundleId == "com.example." + bundle));
        private static string States() => string.Join(" | ", Jobs.Select(j => j.App.BundleText + ": " + j.State + "/" + j.Install + " " + j.StatusText));

        [TestInitialize]
        public void Start() => _base.Open_owned_apps_with_phone_A();

        [TestCleanup]
        public void End()
        {
            File.Delete(Path.Combine(Data, "hold-download")); // first: a failed test can leave it, and every later one would wait
            Do(() => Invoke("RestoreDiscard_Click", null, null));
            _base.Clear_the_queue();
            Do(() => Invoke("SaveQueueNow"));
        }

        private static SavedJob Saved(long id, string name, string udid = null, string account = Demo) => new SavedJob
        {
            App = new PurchaseEntry { Id = id, BundleId = "com.example." + name.ToLowerInvariant(), Name = name, Version = "1.0" },
            VersionLabel = "v1.0", Account = account, DeviceUdid = udid,
        };

        /// <summary>What a start does: read the file before anything is queued, then offer it once the Apple IDs are known.</summary>
        private static void Restart(params SavedJob[] jobs)
        {
            Open("NavDownloads");
            // In one go on the window's thread: a save that is due meanwhile would replace the file first.
            Do(() =>
            {
                ((System.Windows.Threading.DispatcherTimer)Field("_queueSaveTimer")).Stop();
                QueueStore.Save(QueueFile, jobs);
                typeof(MainWindow).GetField("_restorable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(Window, QueueStore.Load(QueueFile));
                Invoke("OfferRestoredQueue");
            });
        }

        [TestMethod]
        public void Unfinished_downloads_are_saved_oldest_first_and_forgotten_when_done()
        {
            using (File.Create(Path.Combine(Data, "hold-download"))) { }
            Do(() => Invoke("InstallApp", new AppItem { Id = 99000000102, BundleId = "com.example.beta", Name = "Beta", Version = "1.0" }, null, null));
            Do(() => Invoke("EnqueueDownload", new AppItem { Id = 99000000108, BundleId = "com.example.theta", Name = "Theta" }, null, "latest", false));
            Until(() => JobOf("beta").State == JobState.Running, "Beta is being downloaded", States);

            Do(() => Invoke("SaveQueueNow"));
            var saved = QueueStore.Load(QueueFile);
            CollectionAssert.AreEqual(new[] { "com.example.beta", "com.example.theta" }, saved.Select(s => s.App.BundleId).ToArray(), "the order they run in");
            Assert.IsTrue(saved.All(s => s.Account == Demo));
            Assert.AreEqual(PhoneA, saved[0].DeviceUdid, "Beta was to be installed on phone A");
            Assert.IsNull(saved[1].DeviceUdid);
            Assert.AreEqual("latest", saved[1].VersionLabel);

            File.Delete(Path.Combine(Data, "hold-download"));
            Until(() => JobOf("theta").State == JobState.Done && JobOf("beta").Install == InstallState.Done, "both are done", States);
            Until(() => !File.Exists(QueueFile), "nothing is left to continue");
        }

        [TestMethod]
        public void The_next_start_offers_to_continue_them()
        {
            Restart(Saved(99000000102, "Beta", PhoneA), Saved(99000000108, "Theta"));
            Assert.IsTrue(Visible("RestoreBanner"));
            Assert.AreEqual("Unfinished downloads from last time (2): Beta, Theta", Text("RestoreText"));
            Assert.AreEqual("Unfinished downloads from last time: 2. You can continue them in Downloads.", Text("ToastText"));
            Assert.AreEqual(0, Get(() => Jobs.Count(j => j.CanCancel)), "nothing starts unasked");
            Do(() => Invoke("SaveQueueNow"));
            Assert.AreEqual(2, QueueStore.Load(QueueFile).Count, "a save before the answer keeps them");

            Click("RestoreContinue");
            Assert.IsFalse(Visible("RestoreBanner"));
            Until(() => JobOf("beta").Install == InstallState.Done && JobOf("theta").State == JobState.Done, "Beta is installed on phone A and Theta downloaded", States);
            Assert.AreEqual(InstallState.None, JobOf("theta").Install, "Theta was only downloaded");
            Assert.IsTrue(Get(() => Jobs.Where(j => j.App.Id > 0 && j.Account != null).All(j => j.Account == Demo)));
            Until(() => !File.Exists(QueueFile), "nothing is left to continue");
        }

        [TestMethod]
        public void A_device_that_is_not_here_gets_nothing_and_a_removed_Apple_ID_is_not_replaced()
        {
            Restart(Saved(99000000102, "Beta", "00008120-0000000000000000"), Saved(99000000108, "Theta", account: "gone@example.com"));
            Click("RestoreContinue");
            Until(() => JobOf("beta").State == JobState.Done && JobOf("theta").State == JobState.Failed, "Beta is downloaded, Theta can't be", States);
            Assert.AreEqual(InstallState.None, JobOf("beta").Install, "another device must not get it");
            Assert.IsTrue(JobOf("beta").OfferInstall, "its row offers the installation on the phone that is here");
            StringAssert.Contains(JobOf("theta").StatusText, "gone@example.com");
        }

        [TestMethod]
        public void Discarding_forgets_them_and_an_app_queued_again_is_not_offered_twice()
        {
            using (File.Create(Path.Combine(Data, "hold-download"))) { }
            Do(() => Invoke("EnqueueDownload", new AppItem { Id = 99000000108, BundleId = "com.example.theta", Name = "Theta" }, null, "latest", false));
            Restart(Saved(99000000102, "Beta"), Saved(99000000108, "Theta"));
            Assert.AreEqual("Unfinished downloads from last time (1): Beta", Text("RestoreText"));
            Do(() => Invoke("SaveQueueNow"));
            CollectionAssert.AreEqual(new[] { "com.example.beta", "com.example.theta" }, QueueStore.Load(QueueFile).Select(s => s.App.BundleId).ToArray(),
                "Theta once, as part of the queue");

            Click("RestoreDiscard");
            Assert.IsFalse(Visible("RestoreBanner"));
            CollectionAssert.AreEqual(new[] { "com.example.theta" }, QueueStore.Load(QueueFile).Select(s => s.App.BundleId).ToArray(), "only what is in the queue now");
            File.Delete(Path.Combine(Data, "hold-download"));
            Until(() => JobOf("theta").State == JobState.Done, "Theta is downloaded", States);
            Assert.AreEqual(1, Get(() => Jobs.Count(j => j.App.BundleId == "com.example.theta")));
        }

        [TestMethod]
        public void A_broken_or_old_file_offers_nothing()
        {
            File.WriteAllText(QueueFile, "{ not json");
            Assert.AreEqual(0, QueueStore.Load(QueueFile).Count);
            File.WriteAllText(QueueFile, "{\"Version\":99,\"Jobs\":[{\"App\":{\"Id\":1}}]}");
            Assert.AreEqual(0, QueueStore.Load(QueueFile).Count);
            QueueStore.Save(QueueFile, new List<SavedJob>());
            Assert.IsFalse(File.Exists(QueueFile), "an empty queue leaves no file");
        }
    }
}
