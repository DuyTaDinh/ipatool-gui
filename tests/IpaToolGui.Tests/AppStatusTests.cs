using System;
using System.Collections.Generic;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    [TestClass]
    public class AppStatusTests
    {
        private static readonly DeviceInfo Phone = new DeviceInfo { Udid = "1", ProductType = "iPhone15,4", OsVersion = "17.5" };

        private static AppItem App(string version = "2.0", string minOs = "15.0", string platform = "") =>
            new AppItem { Id = 1, BundleId = "com.example.app", Version = version, MinOs = minOs, Platform = platform };

        private static DeviceApp On(string version) => new DeviceApp { BundleId = "com.example.app", Version = version };

        [DataTestMethod]
        [DataRow("1.10", "1.9", 1)]
        [DataRow("2.0", "2", 0)]
        [DataRow("2.0.1", "2.0", 1)]
        [DataRow("9.9.9", "10.0", -1)]
        [DataRow("v3.1 (beta)", "3.1", 0)]
        [DataRow("20261224123456", "20261224123455", 1)]
        public void CompareVersions_compares_numbers(string a, string b, int expected) =>
            Assert.AreEqual(expected, Math.Sign(AppStatus.CompareVersions(a, b).Value));

        [DataTestMethod]
        [DataRow("", "1.0")]
        [DataRow(null, "1.0")]
        [DataRow("beta", "1.0")]
        public void CompareVersions_is_unknown_without_a_number(string a, string b) => Assert.IsNull(AppStatus.CompareVersions(a, b));

        [TestMethod]
        public void Primary_is_download_without_a_device() => Assert.AreEqual(PrimaryAction.Download, AppStatus.Primary(App(), null, null));

        [TestMethod]
        public void Primary_follows_what_is_on_the_device()
        {
            Assert.AreEqual(PrimaryAction.Install, AppStatus.Primary(App(), Phone, null));
            Assert.AreEqual(PrimaryAction.Update, AppStatus.Primary(App(), Phone, On("1.9")));
            Assert.AreEqual(PrimaryAction.Installed, AppStatus.Primary(App(), Phone, On("2.0")));
            Assert.AreEqual(PrimaryAction.Installed, AppStatus.Primary(App(), Phone, On("2.1")), "newer than the store (TestFlight) is not an update");
        }

        [TestMethod]
        public void Primary_needs_a_newer_os_only_when_there_is_something_to_install()
        {
            Assert.AreEqual(PrimaryAction.NeedsOs, AppStatus.Primary(App(minOs: "18.0"), Phone, null));
            Assert.AreEqual(PrimaryAction.NeedsOs, AppStatus.Primary(App(minOs: "18.0"), Phone, On("1.0")));
            Assert.AreEqual(PrimaryAction.Installed, AppStatus.Primary(App(minOs: "18.0"), Phone, On("2.0")));
            Assert.AreEqual(PrimaryAction.Install, AppStatus.Primary(App(minOs: null), Phone, null), "unknown requirement must not block");
        }

        [TestMethod]
        public void Primary_uses_the_store_version_not_the_purchased_one()
        {
            var app = App(version: "1.0");
            app.StoreVersion = "3.0";
            Assert.AreEqual(PrimaryAction.Update, AppStatus.Primary(app, Phone, On("2.0")));
        }

        [TestMethod]
        public void Mac_and_tv_apps_never_go_on_the_phone()
        {
            Assert.AreEqual(PrimaryAction.Download, AppStatus.Primary(App(platform: "macos"), Phone, null));
            var tv = App();
            tv.Platforms = new List<string> { "appletv" };
            Assert.AreEqual(PrimaryAction.Download, AppStatus.Primary(tv, Phone, null));
            tv.Platforms = new List<string> { "unknown" };
            Assert.AreEqual(PrimaryAction.Install, AppStatus.Primary(tv, Phone, null), "removed apps have no known platform");
        }

        [TestMethod]
        public void An_ipad_only_app_is_offered_on_an_ipad_only()
        {
            var iPad = new DeviceInfo { Udid = "2", ProductType = "iPad13,4", OsVersion = "17.5" };
            var app = App();
            app.Platforms = new List<string> { "ipad" };
            Assert.AreEqual(PrimaryAction.Download, AppStatus.Primary(app, Phone, null));
            Assert.AreEqual(PrimaryAction.Install, AppStatus.Primary(app, iPad, null));
            app.Platforms = new List<string> { "iphone" };
            Assert.AreEqual(PrimaryAction.Install, AppStatus.Primary(app, iPad, null), "iPhone apps run on an iPad");
        }

        [TestMethod]
        public void Find_ignores_bundle_id_case() =>
            Assert.IsNotNull(AppStatus.Find(App(), AppStatus.Index(new[] { new DeviceApp { BundleId = "COM.Example.App", Version = "1" } })));
    }
}
