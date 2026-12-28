using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    /// <summary>
    /// Runs the real iPhone tools, so a new version that changed its options or messages is noticed before it ships.
    /// There is no iPhone on a build machine, so this covers the "no device" answers, and the first words to one on Wi-Fi.
    /// Set REAL_DEVICE_TOOLS to the folder with the tools; device-tools.yml does.
    /// </summary>
    [TestClass]
    public class RealToolsTests
    {
        private const string Udid = "00008120-000A1B2C3D4E5F60";
        private DeviceTools _tools;

        [TestInitialize]
        public void Setup()
        {
            var dir = Environment.GetEnvironmentVariable("REAL_DEVICE_TOOLS");
            if (string.IsNullOrEmpty(dir)) Assert.Inconclusive("REAL_DEVICE_TOOLS is not set.");
            _tools = new DeviceTools(dir);
            Assert.IsTrue(_tools.IsInstalled, "tools missing in " + dir);
        }

        [TestMethod]
        public async Task Ideviceinfo_without_a_device()
        {
            var (status, info, detail) = await _tools.GetInfoAsync(Udid);
            Assert.AreEqual(DeviceStatus.Error, status, detail);
            Assert.IsNull(info);
            Assert.AreEqual("dev_err_gone", DeviceTools.ErrorKey(detail), detail);
        }

        [TestMethod]
        public async Task Ideviceinstaller_without_a_device()
        {
            Assert.IsNull(await _tools.ListAppsAsync(Udid));
            var r = await _tools.InstallAsync(Udid, typeof(RealToolsTests).Assembly.Location, false, null, CancellationToken.None);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("dev_err_gone", r.ErrorKey, r.Detail);
        }

        [TestMethod]
        public async Task Both_reach_a_device_on_Wi_Fi()
        {
            var device = new TcpListener(IPAddress.Loopback, 62078); // the port every device has
            device.Start();
            try
            {
                using (var mux = new DeviceMux())
                {
                    mux.SetDevice(Udid, IPAddress.Loopback);
                    _tools.Route = _ => Task.FromResult(new WifiRoute { Address = mux.Address, Sent = () => mux.Sent });
                    foreach (var run in new Func<Task>[] { () => _tools.GetInfoAsync(Udid), () => _tools.ListAppsAsync(Udid) })
                    {
                        var tool = run();
                        var arrives = device.AcceptTcpClientAsync();
                        Assert.AreSame(arrives, await Task.WhenAny(arrives, Task.Delay(10000)), "the tool doesn't connect to the device");
                        using (var c = await arrives)
                        {
                            var buffer = new byte[4096];
                            var n = 0;
                            while (n <= 4) n += await c.GetStream().ReadAsync(buffer, n, buffer.Length - n); // the length comes alone
                            StringAssert.Contains(Encoding.UTF8.GetString(buffer, 4, n - 4), "<plist");
                        }
                        device.Stop(); // it doesn't get a second chance, and has to give up by itself
                        Assert.AreSame(tool, await Task.WhenAny(tool, Task.Delay(20000)), "the tool doesn't end");
                        device.Start();
                    }
                }
            }
            finally
            {
                device.Stop();
            }
        }
    }
}
