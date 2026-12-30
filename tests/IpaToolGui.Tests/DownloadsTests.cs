using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The Downloads page with many files, and downloads that fail for a while.</summary>
    [TestClass]
    public class DownloadsTests
    {
        [TestInitialize]
        public void Open_the_window() => new MainWindowTests().Open_owned_apps_with_phone_A();

        [TestCleanup]
        public void Clear()
        {
            Do(() => Named<TextBox>("DownloadFilterBox").Text = "");
            Do(() => Named<RadioButton>("DownloadNewest").IsChecked = true);
            new MainWindowTests().Clear_the_queue();
        }

        private static string[] Listed => Get(() => Named<ItemsControl>("DownloadList").Items.Cast<DownloadJob>().Select(j => Path.GetFileName(j.OutputPath) ?? j.App.Name).ToArray());

        private static void Put(string name, int kilobytes, int minutesAgo)
        {
            var file = Path.Combine(Downloads, name);
            File.WriteAllBytes(file, new byte[kilobytes * 1024]);
            File.SetLastWriteTime(file, DateTime.Now.AddMinutes(-minutesAgo));
        }

        [TestMethod]
        public void Files_can_be_found_and_the_largest_come_first()
        {
            const string small = "com.example.one_99000000901_1.0.ipa", big = "com.example.two_99000000902_1.0.ipa", middle = "My own file.ipa";
            Put(small, 100, 1);
            Put(big, 3000, 2);
            Put(middle, 900, 3);
            Open("NavDownloads");
            Do(() => MainWindowTests.Invoke("ScanDownloadFolder"));

            CollectionAssert.AreEqual(new[] { small, big, middle }, Listed, "newest first");
            Assert.AreEqual(Loc.F("downloads_total", 3, Format.Size(4000 * 1024)), Text("DownloadTotal"));

            Do(() => Named<RadioButton>("DownloadLargest").IsChecked = true);
            CollectionAssert.AreEqual(new[] { big, middle, small }, Listed);

            Do(() => Named<TextBox>("DownloadFilterBox").Text = "OWN file");
            CollectionAssert.AreEqual(new[] { middle }, Listed);
            Assert.AreEqual(Loc.F("downloads_total", 1, Format.Size(900 * 1024)), Text("DownloadTotal"));

            Do(() => Named<TextBox>("DownloadFilterBox").Text = "nothing like this");
            Assert.IsTrue(Visible("DownloadEmpty") && Visible("DownloadTools"));
            Assert.AreEqual(Loc.T("purchases_nomatch_title"), Text("DownloadEmptyTitle"));
        }

        private static void Download(params string[] names) => Do(() =>
        {
            foreach (var name in names) MainWindowTests.Invoke("EnqueueDownload", Owned.Single(a => a.Name == name), null, "", false);
        });
        private static DownloadJob JobOf(string name) => Jobs.Single(j => j.App.Name == name);
        private static string States() => string.Join(" | ", Jobs.Select(j => $"{j.App.Name}: {j.State} {j.StatusText}"));

        [TestMethod]
        public void Without_a_network_the_queue_waits_instead_of_failing()
        {
            var offline = Path.Combine(Data, "offline");
            var before = MainWindow.RetryDelay;
            MainWindow.RetryDelay = TimeSpan.FromSeconds(3);
            File.WriteAllText(offline, "");
            try
            {
                Download("Beta", "Zeta");
                Until(() => JobOf("Beta").RetryText != null, "the first one waits", States);
                Assert.AreEqual(JobState.Queued, Get(() => JobOf("Beta").State));
                StringAssert.StartsWith(Get(() => JobOf("Beta").StatusText), "Network error while contacting Apple. Trying again at ");
                Do(() => MainWindowTests.Invoke("UpdateWaitingJobs"));
                StringAssert.StartsWith(Get(() => JobOf("Beta").StatusText), "Network error while contacting Apple. Trying again at ", "still says why");
                Assert.AreEqual(0, Get(() => JobOf("Zeta").Retries), "the next one isn't tried meanwhile");
                File.Delete(offline);
                Until(() => Jobs.All(j => j.State == JobState.Done), "both are downloaded", States);
            }
            finally
            {
                File.Delete(offline);
                MainWindow.RetryDelay = before;
            }
        }

        [TestMethod]
        public void After_three_tries_it_fails_and_all_can_be_started_again()
        {
            var offline = Path.Combine(Data, "offline");
            var before = MainWindow.RetryDelay;
            MainWindow.RetryDelay = TimeSpan.Zero;
            File.WriteAllText(offline, "");
            try
            {
                Download("Beta", "Zeta");
                Until(() => Jobs.All(j => j.State == JobState.Failed), "both gave up", States);
                Assert.AreEqual(3, Get(() => JobOf("Beta").Retries));
                Open("NavDownloads");
                Until(() => Visible("DownloadRetryAll"), "the button is there");
                Assert.AreEqual(Loc.F("batch_retry", 2), Get(() => Named<Button>("DownloadRetryAll").Content));
                File.Delete(offline);
                Click("DownloadRetryAll");
                Until(() => Jobs.All(j => j.State == JobState.Done), "both are downloaded", States);
                Assert.IsFalse(Visible("DownloadRetryAll"));
            }
            finally
            {
                File.Delete(offline);
                MainWindow.RetryDelay = before;
            }
        }

        [TestMethod]
        public void A_download_that_waits_to_be_tried_again_can_be_cancelled()
        {
            var offline = Path.Combine(Data, "offline");
            File.WriteAllText(offline, "");
            try
            {
                Download("Beta", "Zeta");
                Until(() => JobOf("Beta").RetryText != null, "it waits", States);
                File.Delete(offline);
                Do(() => MainWindowTests.Invoke("CancelWaiting", JobOf("Beta")));
                Until(() => JobOf("Zeta").State == JobState.Done, "the next one goes on at once, not after two minutes", States);
                Assert.AreEqual(JobState.Cancelled, Get(() => JobOf("Beta").State));
            }
            finally { File.Delete(offline); }
        }

        [TestMethod]
        public void Only_problems_that_pass_are_tried_again()
        {
            foreach (var error in new[] { "dial tcp: lookup x: no such host", "unexpected EOF", "received unexpected status code: 429", "net/http: TLS handshake timeout" }) Assert.IsTrue(Errors.IsTemporary(error), error);
            foreach (var error in new[] { "license is required", "received unexpected status code: 403", "app not found", "something else", "", null }) Assert.IsFalse(Errors.IsTemporary(error), error);
        }

        [TestMethod]
        public void A_file_that_was_only_needed_for_the_installation_is_deleted_when_that_is_wanted()
        {
            var settings = (AppSettings)Field("_settings");
            Assert.IsFalse(settings.DeleteAfterInstall, "nothing is deleted unasked");
            settings.DeleteAfterInstall = true;
            try
            {
                Do(() => MainWindowTests.Invoke("InstallApp", Owned.Single(a => a.Name == "Beta"), null, null));
                Until(() => JobOf("Beta").Install == InstallState.Done && JobOf("Beta").OutputPath == null, "it is installed and its file is gone", States);
                Assert.AreEqual(0, Directory.GetFiles(Downloads, "*.ipa").Length);
                StringAssert.EndsWith(Get(() => JobOf("Beta").StatusText), Loc.T("job_file_deleted"));
                Assert.IsFalse(Get(() => JobOf("Beta").CanOpen || JobOf("Beta").CanDelete || JobOf("Beta").OfferInstall));

                Download("Zeta"); // the file itself was asked for
                Until(() => JobOf("Zeta").State == JobState.Done, "it is downloaded", States);
                Do(() => MainWindowTests.Invoke("InstallApp", Owned.Single(a => a.Name == "Zeta"), null, null));
                Until(() => JobOf("Zeta").Install == InstallState.Done && !Flag("_installing"), "it is installed", States);
                Assert.IsTrue(File.Exists(Get(() => JobOf("Zeta").OutputPath)), "this one stays");
            }
            finally { settings.DeleteAfterInstall = false; }
        }

        [TestMethod]
        public void Rows_fit_when_the_window_gets_narrower()
        {
            // Rows that need more room than the narrow window has, and less than the wide one
            for (int i = 0; i < 8; i++) Put($"com.example.{string.Join(".", Enumerable.Repeat("long", 11))}{i}_{99000002000 + i}_1.0.ipa", 10, i);
            var bad = "";
            var width = Get(() => UiHost.Window.Width);
            try
            {
                foreach (var (page, list) in new[] { ("NavDownloads", "DownloadList"), ("NavPurchases", "PurchaseResults") })
                {
                    Do(() => UiHost.Window.Width = 1400);
                    Open(page);
                    Do(() => { MainWindowTests.Invoke("ScanDownloadFolder"); UiHost.Window.UpdateLayout(); });
                    Do(() => { UiHost.Window.Width = UiHost.Window.MinWidth; UiHost.Window.UpdateLayout(); });
                    bad += Get(() =>
                    {
                        var items = Named<ItemsControl>(list);
                        var row = (FrameworkElement)items.ItemContainerGenerator.ContainerFromIndex(0);
                        DependencyObject up = row;
                        while (!(up is ScrollViewer)) up = System.Windows.Media.VisualTreeHelper.GetParent(up);
                        var room = ((ScrollViewer)up).ViewportWidth;
                        return row.ActualWidth <= room + 0.5 && row.ActualWidth > room - 2 ? "" : $"{list}: {row.ActualWidth} in {room}; ";
                    });
                }
            }
            finally { Do(() => UiHost.Window.Width = width); }
            Assert.AreEqual("", bad);
        }

        [TestMethod]
        public void Only_the_rows_in_view_are_made()
        {
            for (int i = 0; i < 200; i++) Put($"com.example.many{i}_{99000001000 + i}_1.0.ipa", 1, i);
            Open("NavDownloads");
            Do(() => MainWindowTests.Invoke("ScanDownloadFolder"));
            Assert.AreEqual(200, Listed.Length);
            Do(() => UiHost.Window.UpdateLayout());
            var made = Get(() => Enumerable.Range(0, 200).Count(i => Named<ItemsControl>("DownloadList").ItemContainerGenerator.ContainerFromIndex(i) != null));
            Assert.IsTrue(made > 0 && made < 60, made + " rows were made");
        }
    }
}
