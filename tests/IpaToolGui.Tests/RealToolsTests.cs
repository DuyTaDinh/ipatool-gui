using System;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    /// <summary>
    /// Runs the real iPhone tools, so a new version that changed its options or messages is noticed before it ships.
    /// There is no iPhone on a build machine, so this covers the "no device" answers only.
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
    }
}
