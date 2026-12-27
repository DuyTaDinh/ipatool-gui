using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    [TestClass]
    public class DeviceTests
    {
        private const string Udid = "00008120-000A1B2C3D4E5F60";
        private string _dir;
        private DeviceTools _tools;

        [TestInitialize]
        public void Setup()
        {
            // A non-ASCII folder on purpose: Windows user names often are.
            _dir = Path.Combine(Path.GetTempPath(), "ipatoolgui-tést-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var fake = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FakeTools.exe");
            foreach (var name in new[] { "ideviceinfo.exe", "ideviceinstaller.exe" }) File.Copy(fake, Path.Combine(_dir, name));
            _tools = new DeviceTools(_dir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null);
            Environment.SetEnvironmentVariable("FAKE_SLOW", null);
            Directory.Delete(_dir, true);
        }

        private string Ipa(string name, string content = "")
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllText(path, content);
            return path;
        }

        [TestMethod]
        public async Task Reads_the_device()
        {
            var (status, info, _) = await _tools.GetInfoAsync(Udid);
            Assert.AreEqual(DeviceStatus.Ready, status);
            Assert.AreEqual("Demo’s iPhone", info.Name);
            Assert.AreEqual("iPhone 15", DeviceModels.Name(info.ProductType));
            Assert.AreEqual("iPad (A16)", DeviceModels.Name("iPad15,7"));
            Assert.AreEqual("18.2", info.OsVersion);
            Assert.AreEqual(41200000000, info.DiskFree);
        }

        [TestMethod]
        public async Task Reports_a_device_that_waits_for_trust()
        {
            Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", "1");
            Assert.AreEqual(DeviceStatus.NotTrusted, (await _tools.GetInfoAsync(Udid)).Status);
            Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null);
            Assert.AreEqual(DeviceStatus.Error, (await _tools.GetInfoAsync("00008120-000000000000D0D0")).Status, "refused: don't keep asking");
        }

        [TestMethod]
        public async Task Lists_apps()
        {
            var apps = await _tools.ListAppsAsync(Udid);
            Assert.AreEqual("8.39.0", apps.Single(a => a.BundleId == "org.whispersystems.signal").Version);
        }

        [TestMethod]
        public async Task Uninstalls_an_app()
        {
            // Tools one folder down, so that the phone keeps what happens to it in this test's folder.
            var dir = Path.Combine(_dir, "tools");
            Directory.CreateDirectory(dir);
            foreach (var name in new[] { "ideviceinfo.exe", "ideviceinstaller.exe" }) File.Copy(Path.Combine(_dir, name), Path.Combine(dir, name));
            var tools = new DeviceTools(dir);

            Assert.IsTrue((await tools.UninstallAsync(Udid, "org.whispersystems.signal")).Ok);
            Assert.IsFalse((await tools.ListAppsAsync(Udid)).Any(a => a.BundleId == "org.whispersystems.signal"));

            File.WriteAllText(Path.Combine(_dir, "uninstall-fails"), "");
            var r = await tools.UninstallAsync(Udid, "ph.telegra.Telegraph");
            Assert.AreEqual("dev_err_uninstall", r.ErrorKey);
            StringAssert.Contains(r.Detail, "Uninstall failed");
            Assert.IsTrue((await tools.ListAppsAsync(Udid)).Any(a => a.BundleId == "ph.telegra.Telegraph"), "still there");
        }

        [TestMethod]
        public void An_unreadable_app_list_is_not_an_empty_phone()
        {
            Assert.IsNull(DeviceTools.ParseApps("Total: 0 apps"));
            Assert.AreEqual(0, DeviceTools.ParseApps("<plist version=\"1.0\"><array/></plist>").Count);
        }

        [TestMethod]
        public async Task Installs_from_a_non_ascii_path_and_reports_progress()
        {
            var seen = new List<int>();
            var log = new List<string>();
            _tools.Output += l => { lock (log) log.Add(l); };
            var r = await _tools.InstallAsync(Udid, Ipa("ứng dụng.ipa"), false, p => { lock (seen) seen.Add(p); }, CancellationToken.None);
            Assert.IsTrue(r.Ok, r.Detail);
            CollectionAssert.IsSubsetOf(new[] { -1, 5, 90 }, seen);
            Assert.IsTrue(log.Any(l => l.Contains("ProgramData")), "it was installed through a link");
            Assert.IsFalse(log.Any(l => l.Contains(System.Security.Principal.WindowsIdentity.GetCurrent().User.Value)), "the log must not show the Windows account");
        }

        [TestMethod]
        public async Task Another_copy_of_the_app_that_starts_leaves_an_installation_alone()
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "IpaToolGui", System.Security.Principal.WindowsIdentity.GetCurrent().User.Value);
            Assert.IsTrue((await _tools.InstallAsync(Udid, Ipa("ứng dụng.ipa"), false, null, CancellationToken.None)).Ok, "this makes the folder");
            using (var other = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c pause") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true }))
            {
                var used = Path.Combine(folder, other.Id + "-test.ipa");
                var ended = Path.Combine(folder, "999999999-test.ipa");
                foreach (var f in new[] { used, ended }) File.WriteAllText(f, "");
                try
                {
                    DeviceTools.CleanupLeftovers();
                    Assert.IsTrue(File.Exists(used));
                    Assert.IsFalse(File.Exists(ended));
                }
                finally
                {
                    other.Kill();
                    File.Delete(used);
                }
            }
        }

        [TestMethod]
        public async Task A_refused_install_says_why()
        {
            var r = await _tools.InstallAsync(Udid, Ipa("app.ipa", "too-new"), true, null, CancellationToken.None);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("dev_err_os", r.ErrorKey);
        }

        [TestMethod]
        public async Task A_file_name_does_not_decide_what_an_error_means()
        {
            var r = await _tools.InstallAsync(Udid, @"C:\not there\com.sixdays.trust_1_1.0.ipa", false, null, CancellationToken.None);
            Assert.AreEqual("dev_err_file", r.ErrorKey);
            StringAssert.Contains(r.Detail, "trust"); // the detail still shows which file
        }

        [TestMethod]
        public async Task Unplugging_halfway_is_not_a_success_although_the_tool_exits_with_0()
        {
            var r = await _tools.InstallAsync(Udid, Ipa("app.ipa", "unplugged"), false, null, CancellationToken.None);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("dev_err_gone", r.ErrorKey);
        }

        [TestMethod]
        public async Task Cancel_stops_the_tool()
        {
            Environment.SetEnvironmentVariable("FAKE_SLOW", "1");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (var cts = new CancellationTokenSource(400))
            {
                var r = await _tools.InstallAsync(Udid, Ipa("slow.ipa"), false, null, cts.Token);
                Assert.IsTrue(r.Cancelled);
            }
            Assert.IsTrue(watch.ElapsedMilliseconds < 5000, "took " + watch.ElapsedMilliseconds + " ms");
        }

        [TestMethod]
        public async Task The_log_never_contains_the_udid()
        {
            var log = new List<string>();
            _tools.Output += l => { lock (log) log.Add(l); };
            await _tools.ListAppsAsync(Udid);

            const string other = "00008120-FFFFFFFFFFFFFFFF";
            Assert.IsNull(await _tools.ListAppsAsync(other)); // fails with an error that repeats the UDID
            var r = await _tools.InstallAsync(other, Ipa("app.ipa"), false, null, CancellationToken.None);
            Assert.AreEqual("dev_err_gone", r.ErrorKey);
            StringAssert.Contains(r.Detail, "No device found");

            Assert.IsTrue(log.Any(l => l.Contains("No device found")));
            Assert.IsFalse(log.Concat(new[] { r.Detail }).Any(l => l.Contains(Udid) || l.Contains(other)));
        }

        [DataTestMethod]
        [DataRow("ERROR: Install failed. Got error \"DeviceOSVersionTooLow\" with code 0x1: x", "dev_err_os")]
        [DataRow("ERROR: Install failed. Got error \"ApplicationVerificationFailed\" with code 0x1: Failed to verify code signature", "dev_err_verify")]
        [DataRow("ERROR: Could not connect to lockdownd: Password protected (-17)", "dev_err_trust")]
        [DataRow("ERROR: Could not connect to lockdownd: Pairing dialog response pending (-19)", "dev_err_trust")]
        [DataRow("ERROR: Could not connect to lockdownd: SSL error (-5)", "dev_err_install")] // nothing to tap: show the error
        [DataRow("ERROR: Could not connect to lockdownd: Mux error (-8)", "dev_err_gone")]
        [DataRow("ERROR: Upgrade failed. Got error \"APIInternalError\" with code 0x00000000: Error Domain=IXErrorDomain Code=46 \"A coordinated app install already exists for [com.google.Gmail/...] with scope IXCoordinatorScopeGlobal (creator App Store)", "dev_err_busy")]
        [DataRow("AFC Write error: 18", "dev_err_space")]
        [DataRow("AFC Write error: 1", "dev_err_gone")]
        [DataRow("AFC Write error: 32", "dev_err_gone")]
        [DataRow("AFC Write error: 10", "dev_err_install")]
        [DataRow("No device found with udid 123.", "dev_err_gone")]
        [DataRow("something else", "dev_err_install")]
        public void Maps_errors(string text, string key) => Assert.AreEqual(key, DeviceTools.ErrorKey(text));

        [TestMethod]
        public void Extract_stays_inside_its_folder_and_rejects_an_incomplete_package()
        {
            var target = Path.Combine(_dir, "pkg");
            var zip = Path.Combine(_dir, "t.zip");
            using (var z = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
                foreach (var n in new[] { "../../evil.txt", "ideviceinfo.exe" })
                    using (var s = z.CreateEntry(n).Open()) s.WriteByte(1);

            var tools = new DeviceTools(target);
            Assert.ThrowsException<FileNotFoundException>(() => tools.Extract(zip));
            Assert.IsFalse(tools.IsInstalled);
            Assert.IsTrue(File.Exists(Path.Combine(target, "evil.txt")));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "..", "evil.txt")));
        }

        // ------------------------------------------------------------------ usbmux

        [TestMethod]
        public async Task Usbmux_lists_devices_and_prefers_usb()
        {
            string Device(string udid, string type) => "<dict><key>Properties</key><dict><key>ConnectionType</key><string>" + type +
                "</string><key>SerialNumber</key><string>" + udid + "</string></dict></dict>";
            var xml = "<plist version=\"1.0\"><dict><key>DeviceList</key><array>" + Device("A", "Network") + Device("A", "USB") + Device("B", "Network") + "</array></dict></plist>";
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            var reply = Task.Run(() =>
            {
                using (var c = server.AcceptTcpClient())
                {
                    var s = c.GetStream();
                    var request = new byte[4096];
                    var n = s.Read(request, 0, request.Length);
                    StringAssert.Contains(Encoding.UTF8.GetString(request, 0, n), "ListDevices");
                    var body = Encoding.UTF8.GetBytes(xml);
                    foreach (var i in new[] { 16 + body.Length, 1, 8, 1 }) s.Write(BitConverter.GetBytes(i), 0, 4);
                    s.Write(body, 0, 10); // split reply: TCP gives no message boundaries
                    s.Flush();
                    Thread.Sleep(50);
                    s.Write(body, 10, body.Length - 10);
                }
            });

            var devices = await Usbmux.ListAsync(((IPEndPoint)server.LocalEndpoint).Port);
            await reply;
            server.Stop();
            Assert.AreEqual(2, devices.Count);
            Assert.IsTrue(devices.Single(d => d.Udid == "A").IsUsb);
            Assert.IsFalse(devices.Single(d => d.Udid == "B").IsUsb);
        }

        [TestMethod]
        public void Usbmux_adds_the_hyphen_that_some_versions_of_apples_service_leave_out()
        {
            string Udid(string serial) => Usbmux.Parse("<plist version=\"1.0\"><dict><key>DeviceList</key><array><dict><key>Properties</key><dict><key>ConnectionType</key>" +
                "<string>USB</string><key>SerialNumber</key><string>" + serial + "</string></dict></dict></array></dict></plist>").Single().Udid;
            Assert.AreEqual("00008020-00060D691AD8003A", Udid("0000802000060D691AD8003A"));
            Assert.AreEqual("00008020-00060D691AD8003A", Udid("00008020-00060D691AD8003A"));
            var old = new string('a', 40); // up to the iPhone X
            Assert.AreEqual(old, Udid(old));
        }

        [TestMethod]
        public async Task Usbmux_without_the_driver_returns_null()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Assert.IsNull(await Usbmux.ListAsync(port));
        }
    }
}
