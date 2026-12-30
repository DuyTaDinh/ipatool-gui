using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>A folder with an exe in it, and a release on a stand-in for GitHub.</summary>
    internal sealed class FakeRelease : IDisposable
    {
        public readonly string Folder = Path.Combine(Path.GetTempPath(), "ipatoolgui-update-" + Guid.NewGuid().ToString("N"));
        public string Exe => Path.Combine(Folder, "IpaToolGui.exe");
        public byte[] Published { get; private set; }
        public ReleaseInfo Info { get; }
        private readonly TcpListener _server = new TcpListener(IPAddress.Loopback, 0);
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();

        /// <param name="built">The version of the exe in the release, when it isn't the one the release says.</param>
        public FakeRelease(string version = "9.1.0", string built = null, string hash = null)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Exe, "the old one");
            var source = App(Path.Combine(Folder, "published"), built ?? version);
            Published = File.ReadAllBytes(source);
            _files["/app.exe"] = Published;
            _files["/app.exe.sha256"] = Encoding.ASCII.GetBytes((hash ?? Updater.Sha256(source)) + "  IpaToolGui.exe\r\n");
            Directory.Delete(Path.GetDirectoryName(source), true);
            _server.Start();
            _ = Serve();
            var url = "http://127.0.0.1:" + ((IPEndPoint)_server.LocalEndpoint).Port;
            Info = new ReleaseInfo { Version = version, AssetUrl = url + "/app.exe", ShaUrl = url + "/app.exe.sha256", PageUrl = "https://example.com/release" };
        }

        /// <summary>An empty program with the name and version of this app.</summary>
        public static string App(string folder, string version, string name = "IpaToolGui")
        {
            Directory.CreateDirectory(folder);
            var a = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName(name) { Version = new Version(version + ".0") }, AssemblyBuilderAccess.Save, folder);
            a.Save("IpaToolGui.exe");
            return Path.Combine(folder, "IpaToolGui.exe");
        }

        private async Task Serve()
        {
            while (true)
            {
                TcpClient c;
                try { c = await _server.AcceptTcpClientAsync(); }
                catch (Exception ex) when (ex is ObjectDisposedException || ex is SocketException) { return; }
                using (c)
                {
                    var s = c.GetStream();
                    var buffer = new byte[8192];
                    var request = Encoding.ASCII.GetString(buffer, 0, await s.ReadAsync(buffer, 0, buffer.Length));
                    var found = _files.TryGetValue(request.Split(' ')[1], out var body);
                    var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (found ? "200 OK" : "404 Not Found") + "\r\nConnection: close\r\nContent-Length: " + (body?.Length ?? 0) + "\r\n\r\n");
                    await s.WriteAsync(head, 0, head.Length);
                    if (found) await s.WriteAsync(body, 0, body.Length);
                }
            }
        }

        public string[] Files => Directory.GetFiles(Folder).Select(Path.GetFileName).OrderBy(f => f).ToArray();

        public void Dispose()
        {
            _server.Stop();
            Directory.Delete(Folder, true);
        }
    }

    [TestClass]
    public class SelfUpdateTests
    {
        [TestMethod]
        public async Task A_checked_download_takes_the_place_of_the_exe()
        {
            using (var r = new FakeRelease())
            {
                var fresh = await SelfUpdate.DownloadAsync(r.Info, r.Exe, null);
                Assert.AreEqual("the old one", File.ReadAllText(r.Exe), "nothing is replaced yet");
                SelfUpdate.Swap(r.Exe, fresh);
                CollectionAssert.AreEqual(r.Published, File.ReadAllBytes(r.Exe));
                CollectionAssert.AreEqual(new[] { "IpaToolGui.exe" }, r.Files);
            }
        }

        [TestMethod]
        public async Task A_download_that_is_not_what_it_should_be_changes_nothing()
        {
            async Task Refused(FakeRelease release, string key)
            {
                using (release)
                {
                    var error = await Assert.ThrowsExceptionAsync<Exception>(() => SelfUpdate.DownloadAsync(release.Info, release.Exe, null));
                    Assert.AreEqual(Loc.T(key), error.Message);
                    Assert.AreEqual("the old one", File.ReadAllText(release.Exe));
                    CollectionAssert.AreEqual(new[] { "IpaToolGui.exe" }, release.Files);
                }
            }
            await Refused(new FakeRelease(hash: new string('0', 64)), "upd_checksum");
            await Refused(new FakeRelease(hash: " "), "upd_checksum"); // an empty checksum file
            await Refused(new FakeRelease("9.1.0", built: "9.0.0"), "upd_gui_incomplete");
            var without = new FakeRelease();
            without.Info.ShaUrl = null;
            await Refused(without, "upd_gui_incomplete");
        }

        [TestMethod]
        public void The_exe_is_put_back_when_the_new_one_cannot_be_moved()
        {
            using (var r = new FakeRelease())
            {
                Assert.ThrowsException<FileNotFoundException>(() => SelfUpdate.Swap(r.Exe, r.Exe + ".update"));
                Assert.AreEqual("the old one", File.ReadAllText(r.Exe));
                CollectionAssert.AreEqual(new[] { "IpaToolGui.exe" }, r.Files);
            }
        }

        [TestMethod]
        public async Task An_older_exe_in_use_is_kept_until_later_and_only_own_leftovers_are_deleted()
        {
            using (var r = new FakeRelease())
            {
                foreach (var name in new[] { ".sha256", ".old", ".update", ".123.replaced", ".mine.replaced" }) File.WriteAllText(r.Exe + name, "x");
                File.WriteAllText(r.Exe + ".replaced", "x");
                using (new FileStream(r.Exe + ".replaced", FileMode.Open, FileAccess.Read, FileShare.Read)) // as a running exe is
                {
                    File.WriteAllText(r.Exe + ".update", "the new one");
                    SelfUpdate.Swap(r.Exe, r.Exe + ".update");
                    Assert.AreEqual("the new one", File.ReadAllText(r.Exe));
                }
                await SelfUpdate.CleanupAsync(r.Exe);
                CollectionAssert.AreEqual(new[] { "IpaToolGui.exe", "IpaToolGui.exe.mine.replaced", "IpaToolGui.exe.old", "IpaToolGui.exe.sha256" }, r.Files);
            }
        }

        [TestMethod]
        public void An_older_exe_elsewhere_is_found()
        {
            using (var r = new FakeRelease())
            {
                string In(string folder, string version, string name = "IpaToolGui") => FakeRelease.App(Path.Combine(r.Folder, folder), version, name);
                var mine = In("downloads", "1.4.0");
                var older = In("tools", "1.3.0");
                Assert.AreEqual(older, SelfUpdate.FindOlder(mine, older, null));
                Assert.AreEqual(older, SelfUpdate.FindOlder(mine, null, older), "a version that only left a shortcut");
                Assert.AreEqual(older, SelfUpdate.FindOlder(mine, Path.Combine(r.Folder, "gone.exe"), older));
                Assert.IsNull(SelfUpdate.FindOlder(mine, null, null), "the first start on this PC");
                Assert.IsNull(SelfUpdate.FindOlder(mine, mine.ToUpperInvariant(), older), "this one was used last");
                Assert.IsNull(SelfUpdate.FindOlder(mine, In("same", "1.4.0"), older), "the same version, moved");
                Assert.IsNull(SelfUpdate.FindOlder(mine, In("newer", "1.5.0"), older));
                Assert.IsNull(SelfUpdate.FindOlder(mine, In("other", "1.0.0", "SomethingElse"), null), "not this app");
                Assert.IsNull(SelfUpdate.FindOlder(mine, r.Exe, null), "not a program at all");

                SelfUpdate.CopyOver(older, mine);
                Assert.AreEqual("1.4.0", SelfUpdate.VersionOf(older));
                Assert.IsTrue(File.Exists(mine), "the download stays");
                Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(older)).Length);
            }
        }
    }

    /// <summary>The button in Settings → About.</summary>
    public partial class MainWindowTests
    {
        private static void OfferUpdate(FakeRelease release, Action<List<string>> test)
        {
            var (exe, restart) = Get(() => (SelfUpdate.ExePath, MainWindow.Restart));
            var restarted = new List<string>();
            try
            {
                Do(() =>
                {
                    SelfUpdate.ExePath = release.Exe;
                    MainWindow.Restart = restarted.Add;
                    typeof(MainWindow).GetField("_guiRelease", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(UiHost.Window, release.Info);
                    Invoke("UpdateGuiUpdateText");
                    Named<Border>("GuiUpdateBanner").Visibility = Visibility.Visible;
                });
                OpenSettings();
                StringAssert.Contains(Text("GuiUpdateText"), "v" + release.Info.Version + " is available");
                test(restarted);
            }
            finally
            {
                Do(() =>
                {
                    SelfUpdate.ExePath = exe;
                    MainWindow.Restart = restart;
                    typeof(MainWindow).GetField("_guiRelease", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(UiHost.Window, null);
                    Named<Border>("GuiUpdateBanner").Visibility = Visibility.Collapsed;
                });
            }
        }

        private static void OpenSettings()
        {
            Open("NavSettings");
            Do(() => UiHost.Window.UpdateLayout()); // the first time, its content isn't there before that
        }

        private static void UpdateEnds() => Until(() => Named<Button>("GuiUpdateButton").IsEnabled, "the update has ended", () => Named<TextBlock>("GuiUpdateText").Text);

        [TestMethod]
        public void Update_replaces_the_exe_and_restarts()
        {
            using (var r = new FakeRelease())
                OfferUpdate(r, restarted =>
                {
                    Click("GuiUpdateButton");
                    Assert.IsFalse(Get(() => Named<Button>("GuiUpdateButton").IsEnabled), "one at a time");
                    UpdateEnds();
                    CollectionAssert.AreEqual(new[] { r.Exe }, restarted, Text("ToastText"));
                    CollectionAssert.AreEqual(r.Published, File.ReadAllBytes(r.Exe));
                });
        }

        [TestMethod]
        public void Update_waits_until_downloads_have_finished()
        {
            using (var r = new FakeRelease())
                OfferUpdate(r, restarted =>
                {
                    using (new Hold("hold-download"))
                    {
                        Open("NavPurchases");
                        InstallCard("Beta");
                        OpenSettings();
                        Click("GuiUpdateButton");
                        StringAssert.StartsWith(Text("ToastText"), "Downloads or installations haven't finished.");
                        Assert.IsTrue(Get(() => Named<Button>("GuiUpdateButton").IsEnabled));
                    }
                    Until(() => Jobs.All(j => !j.CanCancel), "it is installed", AllJobs);
                    Assert.AreEqual(0, restarted.Count);
                    Assert.AreEqual("the old one", File.ReadAllText(r.Exe));
                });
        }

        [TestMethod]
        public void Update_that_fails_can_be_tried_again()
        {
            using (var r = new FakeRelease(hash: new string('0', 64)))
                OfferUpdate(r, restarted =>
                {
                    Click("GuiUpdateButton");
                    UpdateEnds();
                    StringAssert.StartsWith(Text("ToastText"), "Couldn't update IPA Tool GUI: SHA-256");
                    StringAssert.Contains(Text("GuiUpdateText"), "is available");
                    Assert.AreEqual(0, restarted.Count);
                    Assert.AreEqual("the old one", File.ReadAllText(r.Exe));
                });
        }

        [TestMethod]
        public void Update_opens_the_page_when_the_folder_is_read_only()
        {
            using (var r = new FakeRelease())
                OfferUpdate(r, restarted =>
                {
                    Directory.CreateDirectory(r.Exe + ".update"); // creating the file is refused, as in Program Files
                    Do(() => Launched.Clear());
                    Click("GuiUpdateButton");
                    UpdateEnds();
                    StringAssert.StartsWith(Text("ToastText"), "The app can't change files in its folder.");
                    CollectionAssert.AreEqual(new[] { "https://example.com/release" }, Get(() => Launched.ToArray()));
                    Assert.AreEqual(0, restarted.Count);
                });
        }
    }
}
