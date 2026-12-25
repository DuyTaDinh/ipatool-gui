using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    [TestClass]
    public class DataTests
    {
        [TestMethod]
        public void Purchase_cache_round_trips_per_account_and_platform()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ipatoolgui-" + Guid.NewGuid().ToString("N"));
            try
            {
                var date = new DateTime(2024, 3, 1, 8, 0, 0, DateTimeKind.Utc);
                PurchaseCache.Save(dir, "Me@Example.com", "", new[] { new AppItem { Id = 7, BundleId = "a.b", Name = "Ứng dụng", PurchaseDate = date, Platforms = new List<string> { "iphone" } } });

                var app = PurchaseCache.Load(dir, "me@example.com ", "").Apps.Single().ToAppItem();
                Assert.AreEqual("Ứng dụng", app.Name);
                Assert.AreEqual(date, app.PurchaseDate);
                Assert.AreEqual("iphone", app.Platforms.Single());
                Assert.IsNull(PurchaseCache.Load(dir, "me@example.com", "macos"));
                Assert.IsNull(PurchaseCache.Load(dir, "other@example.com", ""));
                Assert.IsFalse(Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories).Any(f => f.IndexOf("example", StringComparison.OrdinalIgnoreCase) >= 0), "the path must not show the email");

                File.WriteAllText(PurchaseCache.FilePath(dir, "me@example.com", ""), "{ broken");
                Assert.IsNull(PurchaseCache.Load(dir, "me@example.com", ""));

                PurchaseCache.Save(dir, "me@example.com", "macos", new AppItem[0]);
                PurchaseCache.Save(dir, "other@example.com", "", new AppItem[0]);
                PurchaseCache.Delete(dir, "Me@example.com");
                Assert.IsNull(PurchaseCache.Load(dir, "me@example.com", "macos"));
                Assert.IsNotNull(PurchaseCache.Load(dir, "other@example.com", ""));
                PurchaseCache.Delete(dir, "me@example.com"); // nothing left: not an error
                PurchaseCache.DeleteAll(dir);
                Assert.IsNull(PurchaseCache.Load(dir, "other@example.com", ""));
                Directory.CreateDirectory(dir);
            }
            finally { Directory.Delete(dir, true); }
        }

        [TestMethod]
        public void The_notification_counts_installs_and_downloads_apart()
        {
            DownloadJob Job(JobState state, InstallState install = InstallState.None, bool wanted = false) => new DownloadJob(new AppItem(), null, "") { State = state, Install = install, InstallWhenDone = wanted };

            var installed = Job(JobState.Done, InstallState.Done, true);
            var refused = Job(JobState.Done, InstallState.Failed, true);
            var downloaded = Job(JobState.Done);
            var cancelled = Job(JobState.Cancelled);
            Assert.AreEqual(Loc.F("notify_installed", 1, 2) + Environment.NewLine + Loc.F("notify_downloaded", 1, 1), MainWindow.EndedText(new[] { installed, downloaded, refused, cancelled }));
            Assert.AreEqual(Loc.F("notify_downloaded", 0, 1), MainWindow.EndedText(new[] { Job(JobState.Failed) }));
            Assert.AreEqual("", MainWindow.EndedText(new[] { cancelled }));
        }

        [TestMethod]
        public void A_file_of_an_unknown_app_shows_no_made_up_ID()
        {
            Assert.AreEqual("194.7 MB", new DownloadJob(new AppItem { Name = "test" }, null, "194.7 MB").Detail);
            Assert.AreEqual("a.b  ·  v1", new DownloadJob(new AppItem { BundleId = "a.b" }, null, "v1").Detail);
        }

        [TestMethod]
        public void A_download_that_will_be_installed_has_not_ended()
        {
            var job = new DownloadJob(new AppItem(), null, "") { State = JobState.Done, InstallWhenDone = true };
            Assert.IsTrue(job.CanCancel, "it is about to join the install queue");
            job.Install = InstallState.Failed;
            Assert.IsFalse(job.CanCancel);
        }

        [TestMethod]
        public void Merge_only_fills_gaps()
        {
            var removed = new AppItem { Id = 1 };
            var listed = new AppItem { Id = 2, Name = "New name" };
            PurchaseCache.Merge(new[] { removed, listed }, new[] { new PurchaseEntry { Id = 1, Name = "Old game" }, new PurchaseEntry { Id = 2, Name = "Old name", Seller = "Dev" } });
            Assert.AreEqual("Old game", removed.Name);
            Assert.AreEqual("New name", listed.Name);
            Assert.AreEqual("Dev", listed.Seller);
        }

        [TestMethod]
        public void Merge_keeps_what_only_the_store_lookup_knows()
        {
            // The lookup can fail after this, so these must survive: they decide between "Install" and "Needs iOS 17".
            var behind = new AppItem { Id = 1, Version = "4.0" };
            var ahead = new AppItem { Id = 2, Version = "6.0" };
            var cached = new[] { 1, 2 }.Select(id => new PurchaseEntry { Id = id, Version = "5.2", MinOs = "17.0", SizeBytes = 5, FormattedPrice = "$1" });
            PurchaseCache.Merge(new[] { behind, ahead }, cached);
            Assert.AreEqual("5.2", behind.Version);
            Assert.AreEqual("6.0", ahead.Version);
            Assert.AreEqual("17.0", behind.MinOs);
            Assert.AreEqual(5, behind.SizeBytes);
        }

        [TestMethod]
        public void Favorites_remember_that_an_app_is_not_for_the_phone()
        {
            var entry = new FavoriteEntry();
            entry.CopyFrom(new AppItem { Id = 1, BundleId = "a.b", Platforms = new List<string> { "macos" } });
            Assert.IsFalse(AppStatus.IsDeviceApp(Json.Deserialize<FavoriteEntry>(Json.Serialize(entry)).ToAppItem()));

            var from110 = Json.Deserialize<FavoriteEntry>("{\"Id\":1,\"BundleId\":\"a.b\",\"Platform\":\"\"}").ToAppItem();
            Assert.AreEqual(0, from110.Platforms.Count);
            Itunes.Apply(from110, new Dictionary<string, object> { ["trackId"] = 1, ["kind"] = "mac-software" });
            Assert.AreEqual("macos", from110.Platform, "the store says it is a Mac app");
        }

        [TestMethod]
        public void A_job_succeeds_only_when_everything_that_was_asked_is_done()
        {
            DownloadJob Job(JobState state, InstallState install, bool wanted) => new DownloadJob(new AppItem { Id = 1 }, null, "") { State = state, Install = install, InstallWhenDone = wanted };
            Assert.IsTrue(Job(JobState.Done, InstallState.None, false).Succeeded);
            Assert.IsTrue(Job(JobState.Done, InstallState.Done, true).Succeeded);
            Assert.IsFalse(Job(JobState.Done, InstallState.None, true).Succeeded, "downloaded, never installed");
            Assert.IsFalse(Job(JobState.Done, InstallState.Cancelled, false).Succeeded);
            Assert.IsFalse(Job(JobState.Failed, InstallState.None, false).Succeeded);
        }

        [TestMethod]
        public void A_resumed_download_needs_less_space()
        {
            const long GB = 1L << 30;
            Assert.IsTrue(MainWindow.SpaceNeeded(4 * GB, 0) > 6 * GB);
            Assert.IsTrue(MainWindow.SpaceNeeded(4 * GB, 3 * GB) < 4 * GB);
            Assert.IsTrue(MainWindow.SpaceNeeded(1 * GB, 9 * GB) > 0);
        }

        [TestMethod]
        public async Task A_download_that_stops_responding_ends_with_an_error()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            var client = server.AcceptTcpClientAsync();
            var file = Path.GetTempFileName();
            try
            {
                var download = Updater.DownloadAsync("http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/x", file, null, CancellationToken.None, stallSeconds: 1);
                var stream = (await client).GetStream();
                stream.Read(new byte[4096], 0, 4096);
                var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\n\r\nabc"); // and then silence
                stream.Write(head, 0, head.Length);
                Assert.AreSame(download, await Task.WhenAny(download, Task.Delay(8000)), "still waiting");
                await Assert.ThrowsExceptionAsync<TimeoutException>(() => download);
            }
            finally
            {
                server.Stop();
                File.Delete(file);
            }
        }

        [TestMethod]
        public void Plist_reads_values_and_ignores_text_around_it()
        {
            var d = Plist.ParseDictionary("WARNING: x\n<?xml version=\"1.0\"?>\n<!DOCTYPE plist PUBLIC \"a\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">" +
                "<plist version=\"1.0\"><dict><key>N</key><integer>5</integer><key>S</key><string>a &amp; b</string><key>B</key><true/>" +
                "<key>L</key><array><dict><key>X</key><string>y</string></dict></array></dict></plist>\n");
            Assert.AreEqual(5, d.Long("N"));
            Assert.AreEqual("a & b", d.Str("S"));
            Assert.AreEqual(true, d.Bool("B"));
            Assert.AreEqual("y", d.Objects("L").Single().Str("X"));
            Assert.IsNull(Plist.Parse("ERROR: no device"));
            Assert.IsNull(Plist.Parse("<plist><dict></plist>"));
        }

        [TestMethod]
        public void Every_language_has_the_same_keys_and_placeholders()
        {
            var tables = Loc.Languages.ToDictionary(l => l.Code, l =>
            {
                using (var r = new StreamReader(typeof(Loc).Assembly.GetManifestResourceStream("lang." + l.Code + ".json")))
                    return Json.Deserialize<Dictionary<string, string>>(r.ReadToEnd());
            });
            string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
            foreach (var t in tables)
            {
                CollectionAssert.AreEquivalent(tables["en"].Keys, t.Value.Keys, t.Key);
                foreach (var k in tables["en"].Keys) Assert.AreEqual(Holes(tables["en"][k]), Holes(t.Value[k]), t.Key + "/" + k);
            }
        }

        [TestMethod]
        public void The_log_counts_owned_apps_instead_of_naming_them()
        {
            var line = IpaTool.Describe(Json.ParseObject("{\"level\":\"info\",\"totalCount\":2,\"apps\":[{\"name\":\"Private App\"},{\"name\":\"Other\"}],\"externalVersionIdentifiers\":[\"1\",\"2\"]}"));
            Assert.AreEqual("INF  totalCount=2  apps=[2 items]  externalVersionIdentifiers=[\"1\",\"2\"]", line);
        }

        [DataTestMethod]
        [DataRow("invalid credentials", "err_credentials")]
        [DataRow("invalid or expired 2FA code", "err_2fa_fresh")]
        [DataRow("apple did not complete verification; try a fresh 2FA code", "err_2fa_fresh")]
        public void New_ipatool_errors_have_a_friendly_text(string error, string key)
        {
            Loc.Instance.SetLanguage("en");
            StringAssert.StartsWith(Errors.Friendly(error), Loc.T(key));
        }
    }
}
