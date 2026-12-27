using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    /// <summary>The parts under "Use it over Wi-Fi": the pair record, the go-between for the iPhone tools, and the connection.</summary>
    [TestClass]
    public class WifiTests
    {
        private const string Udid = "00008120-000A1B2C3D4E5F60";

        [TestInitialize]
        public void No_phone_on_a_cable() => UiHost.Driver.Phones = new string[0]; // another test can have left one

        // ------------------------------------------------------------------ pair record

        [TestMethod]
        public void Reads_a_private_key_with_and_without_a_wrapper()
        {
            for (int i = 0; i < 6; i++) // numbers with leading zeros are rare, and shorter in the file
            {
                using (var rsa = new RSACng(1024))
                using (var read = new RSACng())
                {
                    var plain = FakePhone.Pkcs1(rsa.ExportParameters(true));
                    var algorithm = FakePhone.Der(0x30, new byte[] { 6, 9, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 1, 1, 1, 5, 0 });
                    foreach (var file in new[] { plain, FakePhone.Der(0x30, new byte[] { 2, 1, 0 }, algorithm, FakePhone.Der(0x04, plain)) })
                    {
                        read.ImportParameters(PairRecord.ParseKey(file));
                        var signature = read.SignData(new byte[] { 1, 2, 3 }, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        Assert.IsTrue(rsa.VerifyData(new byte[] { 1, 2, 3 }, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
                    }
                }
            }
        }

        [DataTestMethod]
        [DataRow("")]
        [DataRow("not a plist")]
        [DataRow("<plist version=\"1.0\"><dict><key>HostID</key><string>A</string><key>SystemBUID</key><string>B</string></dict></plist>")]
        [DataRow("<plist version=\"1.0\"><dict><key>HostID</key><string>A</string><key>SystemBUID</key><string>B</string><key>DeviceCertificate</key><data>AAAA</data></dict></plist>")]
        public void A_damaged_pair_record_is_none(string text) => Assert.IsNull(PairRecord.Parse(text));

        [TestMethod]
        public void The_private_key_does_not_stay_in_Windows()
        {
            // Other programs keep keys there too, so only what comes and goes counts.
            string[] Files() => new[] { "RSA", "Keys" }.Select(d => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Crypto", d))
                .Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories)).ToArray();

            using (var phone = new FakePhone())
            {
                string[] added;
                using (var pair = PairRecord.Parse(phone.Record))
                {
                    var before = Files();
                    Assert.IsTrue(pair.Host.HasPrivateKey);
                    added = Files().Except(before).ToArray();
                    Assert.AreNotEqual(0, added.Length, "the test looks in the wrong place");
                }
                Assert.IsTrue(added.Any(f => !File.Exists(f)), "disposing removes it");

                using (phone.Announce(Udid))
                {
                    var before = Files();
                    var link = new WifiLink(Udid);
                    link.Search(true);
                    Until(() => link.Device != null, "it is connected");
                    added = Files().Except(before).ToArray();
                    link.Dispose();
                    Assert.IsTrue(added.Any(f => !File.Exists(f)), "it is gone when Dispose returns: the app can end now");
                }
            }
        }
        private static byte[] Answer(params string[] texts) =>
            new byte[] { 0, 0, 0x84, 0 }.Concat(texts.SelectMany(t => new[] { (byte)t.Length }.Concat(Encoding.ASCII.GetBytes(t)))).ToArray();

        [TestMethod]
        public void Only_a_device_that_knows_this_PC_is_recognized()
        {
            // Computed with another implementation (Python's hmac).
            Assert.AreEqual("+jNyNy64P4Q=", PairRecord.Tag("01234567-89AB-CDEF-0123-456789ABCDEF", "abcdef01-2345"));

            using (var phone = new FakePhone())
            using (var pair = PairRecord.Parse(phone.Record))
            {
                var mine = PairRecord.Tag(phone.HostId, "id-1");
                var other = PairRecord.Tag("SOMEBODY-ELSE", "id-1");
                Assert.IsTrue(pair.Matches(Answer("identifier=id-1", "authTag=" + mine)));
                Assert.IsTrue(pair.Matches(Answer("identifier=id-1", "authTag=" + other, "authTag#1=" + mine)), "paired with several computers");
                Assert.IsFalse(pair.Matches(Answer("identifier=id-1", "authTag=" + other)));
                Assert.IsFalse(pair.Matches(Answer("identifier=id-2", "authTag=" + mine)), "the tag belongs to another identifier");
                Assert.IsTrue(pair.Matches(Answer("02:00:00:00:00:01@fe80::1")), "before iOS 26.4");
                Assert.IsFalse(pair.Matches(Answer("02:00:00:00:00:02@fe80::1")));
                Assert.IsFalse(pair.Matches(Answer("identifier=id-1", "authTag=")));
                Assert.IsFalse(pair.Matches(new byte[0]));
                Assert.IsFalse(pair.Matches(Encoding.ASCII.GetBytes("\xffidentifier=")), "a length that points behind the end");
            }
        }

        // ------------------------------------------------------------------ the go-between

        private static async Task<(TcpClient Client, Dictionary<string, object> Reply)> Say(DeviceMux mux, params (string, object)[] message)
        {
            var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", int.Parse(mux.Address.Split(':')[1]));
            client.ReceiveTimeout = 5000;
            await Usbmux.WritePacketAsync(client.GetStream(), 7, Plist.Write(message));
            var (tag, plist) = await Usbmux.ReadPacketAsync(client.GetStream());
            Assert.AreEqual(7, tag, "the answer has the number of the question");
            return (client, Plist.ParseDictionary(plist));
        }

        /// <summary>The device's side: accepts one connection.</summary>
        private static (TcpListener Listener, int SwappedPort) Service()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            return (listener, (port & 0xFF) << 8 | port >> 8); // usbmux wants network byte order
        }

        private static long Number(Dictionary<string, object> reply) => reply.Long("Number");

        private static async Task<int> ReadByte(TcpClient c)
        {
            var buffer = new byte[1];
            var read = c.GetStream().ReadAsync(buffer, 0, 1);
            Assert.AreSame(read, await Task.WhenAny(read, Task.Delay(8000)), "nothing came");
            try { return await read == 0 ? -1 : buffer[0]; }
            catch (IOException) { return -1; }
        }

        [TestMethod]
        public async Task The_tools_see_a_device_on_a_cable()
        {
            using (var mux = new DeviceMux())
            {
                var (client, none) = await Say(mux, ("MessageType", "ListDevices"));
                Assert.AreEqual(0, none.Objects("DeviceList").Count());
                client.Close();

                mux.SetDevice(Udid, IPAddress.Loopback);
                (client, _) = await Say(mux, ("MessageType", "ListDevices"));
                client.Close();
                var listed = (await Usbmux.ListAsync(int.Parse(mux.Address.Split(':')[1]))).Single();
                Assert.AreEqual(Udid, listed.Udid);
                Assert.IsTrue(listed.IsUsb);
                Assert.IsTrue(listed.Number > 0);

                TcpClient watcher;
                (watcher, _) = await Say(mux, ("MessageType", "Listen"));
                var attached = Plist.ParseDictionary((await Usbmux.ReadPacketAsync(watcher.GetStream())).Plist);
                Assert.AreEqual("Attached", attached.Str("MessageType"));
                Assert.AreEqual(listed.Number, attached.Long("DeviceID"));

                mux.Clear();
                Assert.AreEqual(-1, await ReadByte(watcher), "it hears that the device is gone");
                Assert.AreEqual(0, (await Usbmux.ListAsync(int.Parse(mux.Address.Split(':')[1]))).Count);
            }
        }

        [TestMethod]
        public async Task A_connection_leads_to_the_device()
        {
            var (listener, port) = Service();
            using (var mux = new DeviceMux())
            {
                mux.SetDevice(Udid, IPAddress.Loopback);
                var number = (await Usbmux.ListAsync(int.Parse(mux.Address.Split(':')[1]))).Single().Number;
                var (tool, reply) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number), ("PortNumber", port));
                Assert.AreEqual(0, Number(reply));
                using (tool)
                using (var device = await listener.AcceptTcpClientAsync())
                {
                    var file = new byte[3 * 1024 * 1024];
                    new Random(1).NextBytes(file);
                    var sending = tool.GetStream().WriteAsync(file, 0, file.Length);
                    var received = new byte[file.Length];
                    for (int read = 0; read < file.Length;) read += await device.GetStream().ReadAsync(received, read, file.Length - read);
                    await sending;
                    CollectionAssert.AreEqual(file, received);
                    Assert.AreEqual(file.Length, mux.Sent, "the copy progress");

                    device.GetStream().WriteByte(42);
                    Assert.AreEqual(42, await ReadByte(tool));
                    Assert.AreEqual(file.Length, mux.Sent, "answers don't count");
                    tool.Client.Shutdown(SocketShutdown.Send);
                    Assert.AreEqual(-1, await ReadByte(device), "the end is passed on");
                }

                (tool, reply) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number + 1), ("PortNumber", port));
                Assert.AreEqual(2, Number(reply), "a device it doesn't know");
                tool.Close();
                listener.Stop();
                (tool, reply) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number), ("PortNumber", port));
                Assert.AreEqual(3, Number(reply), "nobody listens there");
                tool.Close();
                mux.DialTimeout = TimeSpan.Zero;
                (tool, reply) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number), ("PortNumber", port));
                Assert.AreEqual(3, Number(reply), "no answer in time");
                tool.Close();
            }
        }

        [TestMethod]
        public async Task A_tool_that_waits_on_a_dead_connection_is_told_that_the_device_is_gone()
        {
            var (listener, port) = Service();
            using (var mux = new DeviceMux { StuckAfter = TimeSpan.FromMilliseconds(300) })
            {
                mux.SetDevice(Udid, IPAddress.Loopback);
                var number = (await Usbmux.ListAsync(int.Parse(mux.Address.Split(':')[1]))).Single().Number;
                var (watcher, _) = await Say(mux, ("MessageType", "Listen"));
                await Usbmux.ReadPacketAsync(watcher.GetStream());

                // A tool that ends its side too has understood, and the others go on.
                var (tool, _) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number), ("PortNumber", port));
                (await listener.AcceptTcpClientAsync()).Close();
                Assert.AreEqual(-1, await ReadByte(tool));
                tool.Close();
                var gone = ReadByte(watcher);
                Assert.AreNotSame(gone, await Task.WhenAny(gone, Task.Delay(800)), "it was told although nobody is stuck");

                (tool, _) = await Say(mux, ("MessageType", "Connect"), ("DeviceID", number), ("PortNumber", port));
                (await listener.AcceptTcpClientAsync()).Close();
                Assert.AreEqual(-1, await gone);

                // ideviceinstaller only starts to listen after the copy, when the connection may have been dead for minutes.
                await tool.GetStream().WriteAsync(new byte[1000], 0, 1000);
                await Task.Delay(1000);
                (watcher, _) = await Say(mux, ("MessageType", "Listen"));
                await Usbmux.ReadPacketAsync(watcher.GetStream());
                Assert.AreEqual(-1, await ReadByte(watcher), "it is told again");
                tool.Close();
            }
            listener.Stop();
        }

        [TestMethod]
        public async Task Pair_records_come_from_Apples_service_and_are_never_changed()
        {
            using (var phone = new FakePhone())
            using (var mux = new DeviceMux())
            {
                UiHost.Driver.Records[Udid] = phone.Record;
                try
                {
                    mux.SetDevice(Udid, IPAddress.Loopback);
                    var (client, reply) = await Say(mux, ("MessageType", "ReadPairRecord"), ("PairRecordID", Udid));
                    client.Close();
                    Assert.AreEqual(phone.Record, Encoding.UTF8.GetString(Convert.FromBase64String(reply.Str("PairRecordData"))));
                    foreach (var type in new[] { "SavePairRecord", "DeletePairRecord", "Nonsense" })
                    {
                        (client, reply) = await Say(mux, ("MessageType", type), ("PairRecordID", Udid));
                        client.Close();
                        Assert.AreEqual(1, Number(reply), type);
                    }
                    Assert.AreEqual(phone.Record, UiHost.Driver.Records[Udid]);
                }
                finally
                {
                    UiHost.Driver.Records.TryRemove(Udid, out _);
                }
            }
        }

        // ------------------------------------------------------------------ the connection

        private static void Until(Func<bool> condition, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(15);
            for (; !condition(); Thread.Sleep(20))
                if (DateTime.UtcNow > end) Assert.Fail("Timed out waiting until " + what);
        }

        [TestMethod]
        public async Task Finds_the_device_keeps_the_connection_and_notices_when_it_leaves()
        {
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            using (var link = new WifiLink(Udid))
            {
                var reasons = new List<string>();
                link.Failed += r => { lock (reasons) reasons.Add(r); };
                Assert.IsNull(await link.RouteAsync());
                Thread.Sleep(300);
                Assert.IsNull(link.Device, "nobody asked for it yet");
                link.Search(true);
                Until(() => link.Device != null && phone.Polos > 2, "it is connected and the heartbeat is answered");
                Assert.AreEqual(Udid, link.Device.Udid);
                Assert.IsFalse(link.Device.IsUsb);
                Assert.AreEqual(phone.Address.ToString(), link.Address);

                var route = await link.RouteAsync();
                Assert.IsFalse(route.Lost.IsCancellationRequested);
                UiHost.Driver.Phones = new[] { Udid };
                Assert.IsNull(await link.RouteAsync(), "the cable wins");
                UiHost.Driver.Phones = new string[0];

                var first = link.Device.Connection;
                link.Search(false); // a cable is in
                Thread.Sleep(300);
                Assert.AreEqual(first, link.Device?.Connection, "an installation may still be using it");

                link.Search(true);
                phone.Present = false;
                bool Said() { lock (reasons) return reasons.Count > 0; }
                Until(() => link.Device == null && route.Lost.IsCancellationRequested && Said(), "the loss is noticed");
                Thread.Sleep(300);
                lock (reasons) Assert.IsTrue(reasons.Count <= 2, "it was lost, and it isn't where it was: " + string.Join(" | ", reasons));
                phone.Present = true;
                link.Hurry();
                Until(() => link.Device != null, "it is back");
                Assert.AreNotEqual(first, link.Device.Connection);

                var second = await link.RouteAsync();
                link.Drop();
                Until(() => second.Lost.IsCancellationRequested, "the tools end too");
                Until(() => link.Device != null, "it is looked for again");

                link.Dispose();
                Until(() => link.Device == null, "it is given up");
                Thread.Sleep(300);
                var polos = phone.Polos;
                Thread.Sleep(1000);
                Assert.AreEqual(polos, phone.Polos, "nothing goes on in the background");
            }
        }

        [TestMethod]
        public void Rests_after_a_loss_whoever_is_in_a_hurry()
        {
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            using (var link = new WifiLink(Udid))
            {
                link.Search(true);
                Until(() => link.Device != null, "it is connected");
                WifiLink.RestAfterLoss = TimeSpan.FromSeconds(2);
                link.Drop();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Until(() => { link.Hurry(); return link.Device != null; }, "it is back");
                Assert.IsTrue(watch.ElapsedMilliseconds > 1900, "after " + watch.ElapsedMilliseconds + " ms");

                WifiLink.RestAfterLoss = TimeSpan.FromSeconds(20);
                link.Drop();
                Thread.Sleep(300);
                watch.Restart();
                link.Dispose();
                Assert.IsTrue(watch.ElapsedMilliseconds < 900, "closing doesn't wait for it");
            }
        }

        [TestMethod]
        public void Does_not_trust_a_device_with_another_key()
        {
            using (var phone = new FakePhone(impostor: true))
            using (phone.Announce(Udid))
            using (var link = new WifiLink(Udid))
            {
                var failed = new ManualResetEventSlim();
                link.Failed += _ => failed.Set();
                link.Search(true);
                Assert.IsTrue(failed.Wait(10000), "it says why");
                Assert.IsNull(link.Device);
                Assert.AreEqual(0, phone.Polos);
                Until(() => link.Refused && link.NextTry > DateTime.UtcNow, "it was there but refused, and when it looks again is known");
            }
        }

        [TestMethod]
        public void A_device_that_is_not_found_is_not_taken_for_one_that_refuses()
        {
            WifiLink.Find = pair => new IPAddress[0];
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            using (var link = new WifiLink(Udid))
            {
                phone.Present = false;
                link.Search(true);
                Until(() => link.NextTry > DateTime.UtcNow, "it waits before it looks again");
                Assert.IsFalse(link.Refused);
                link.Search(false);
                Assert.IsNull(link.NextTry, "nothing to wait for when it doesn't look");
            }
        }

        [TestMethod]
        public void Uses_the_last_address_when_the_search_finds_nothing()
        {
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            {
                WifiLink.Find = pair => new IPAddress[0];
                using (var link = new WifiLink(Udid, phone.Address.ToString()))
                {
                    link.Search(true);
                    Until(() => link.Device != null, "it is connected");
                }
            }
        }

        [TestMethod]
        public async Task Turns_Wi_Fi_on_over_the_cable()
        {
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            {
                UiHost.Driver.Phones = new[] { Udid };
                try
                {
                    var cable = (await Usbmux.ListAsync()).Single();
                    Assert.IsNull(await WifiLink.EnableAsync(cable));
                    Assert.IsTrue(phone.WifiOn);
                    Assert.IsNull(await WifiLink.EnableAsync(cable), "it was on already");
                    Assert.IsNotNull(await WifiLink.EnableAsync(new UsbDevice { Udid = "00008120-00000000000000BB", IsUsb = true, Number = 1 }), "never trusted on this PC");
                    phone.Present = false;
                    Assert.IsNotNull(await WifiLink.EnableAsync(cable));
                }
                finally
                {
                    UiHost.Driver.Phones = new string[0];
                }
            }
        }

        [TestMethod]
        public async Task An_answer_from_Apples_service_that_never_comes_is_a_reason_and_not_a_crash()
        {
            using (var phone = new FakePhone())
            using (phone.Announce(Udid))
            using (var mux = new DeviceMux())
            {
                UiHost.Driver.Phones = new[] { Udid };
                UiHost.Driver.Hangs = true;
                try
                {
                    mux.SetDevice(Udid, phone.Address);
                    var turningOn = WifiLink.EnableAsync((await Usbmux.ListAsync()).Single());
                    var connecting = Assert.ThrowsExceptionAsync<IOException>(() => Usbmux.ConnectAsync(1, 62078));
                    var (client, reply) = await Say(mux, ("MessageType", "ReadPairRecord"), ("PairRecordID", Udid));
                    client.Close();
                    Assert.AreEqual(138, Number(reply), "timed out: anything else makes the tools pair again");
                    Assert.IsNotNull(await turningOn);
                    await connecting;
                }
                finally
                {
                    UiHost.Driver.Hangs = false;
                    UiHost.Driver.Phones = new string[0];
                }
            }
        }

        /// <summary>Such an answer can come from anybody on the network, and running out of stack can't be caught.</summary>
        [DataTestMethod]
        [DataRow("array")]
        [DataRow("dict")]
        [DataRow("string")]
        public void A_plist_that_is_nested_without_end_is_none(string element)
        {
            string Nested(int depth) => "<plist version=\"1.0\">" + string.Concat(Enumerable.Repeat("<" + element + ">", depth)) + string.Concat(Enumerable.Repeat("</" + element + ">", depth)) + "</plist>";
            Assert.IsNull(Plist.Parse(Nested(30000)));
            Assert.IsNotNull(Plist.Parse(Nested(20)));
        }

        [TestMethod]
        public void Searching_the_real_network_does_not_fail()
        {
            using (var phone = new FakePhone())
            using (var pair = PairRecord.Parse(phone.Record))
                Assert.AreEqual(0, WifiLink.Discover(pair).Count(), "nobody knows this made-up PC");
        }

        // ------------------------------------------------------------------ installing

        private static async Task<DeviceResult> Install(string content, WifiRoute route, List<int> copying = null)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ipatoolgui-wifi-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "tools"));
            try
            {
                File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FakeTools.exe"), Path.Combine(dir, "tools", "ideviceinstaller.exe"));
                var ipa = Path.Combine(dir, "app.ipa");
                File.WriteAllText(ipa, content);
                var tools = new DeviceTools(Path.Combine(dir, "tools")) { Route = _ => Task.FromResult(route) };
                return await tools.InstallAsync(Udid, ipa, false, null, CancellationToken.None, copying == null ? (Action<int>)null : p => { lock (copying) copying.Add(p); });
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [TestMethod]
        public async Task Shows_how_much_has_been_copied()
        {
            Environment.SetEnvironmentVariable("FAKE_SLOW", "3500");
            try
            {
                using (var mux = new DeviceMux())
                {
                    mux.SetDevice(Udid, IPAddress.Loopback);
                    long sent = 1000;
                    var content = "\n" + new string('x', 99);
                    var copying = new List<int>();
                    var r = await Install(content, new WifiRoute { Address = mux.Address, Sent = () => (sent += 40) }, copying);
                    Assert.IsTrue(r.Ok, r.Detail);
                    CollectionAssert.IsSubsetOf(new[] { 40, 80, 99 }, copying, string.Join(",", copying)); // never 100: the answer is still to come
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("FAKE_SLOW", null);
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)] // the tool doesn't notice, and would wait forever
        public async Task A_device_that_leaves_ends_the_installation_with_that_reason(bool deaf)
        {
            Environment.SetEnvironmentVariable("FAKE_DEAF", deaf ? "1" : null);
            Environment.SetEnvironmentVariable("FAKE_SLOW", "1");
            try
            {
                using (var mux = new DeviceMux())
                using (var lost = new CancellationTokenSource())
                {
                    mux.SetDevice(Udid, IPAddress.Loopback);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var installing = Install("", new WifiRoute { Address = mux.Address, Lost = lost.Token, Sent = () => 0 });
                    await Task.Delay(1000);
                    mux.Clear();
                    lost.Cancel();
                    var r = await installing;
                    Assert.IsFalse(r.Ok);
                    Assert.IsFalse(r.Cancelled, "not by the user");
                    Assert.AreEqual("dev_err_gone", r.ErrorKey, r.Detail);
                    Assert.IsTrue(watch.ElapsedMilliseconds < 6000, "took " + watch.ElapsedMilliseconds + " ms");
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("FAKE_DEAF", null);
                Environment.SetEnvironmentVariable("FAKE_SLOW", null);
            }
        }
    }
}
