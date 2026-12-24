using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using IpaToolGui.Models;

namespace IpaToolGui.Services
{
    /// <summary>In ascending order: with several devices, the one that is closest to being usable counts.</summary>
    public enum DeviceStatus
    {
        /// <summary>Nothing answers on the usbmux port: Apple's driver isn't installed or isn't running.</summary>
        NoDriver,
        NoDevice,
        /// <summary>A device is plugged in but the iPhone tools haven't been downloaded yet.</summary>
        ToolsMissing,
        /// <summary>Refused ("Don't Trust") or unreadable. Only asking again on purpose can change that.</summary>
        Error,
        /// <summary>Locked, or "Trust This Computer" hasn't been tapped.</summary>
        NotTrusted,
        Ready,
    }

    /// <summary>The connected iPhone or iPad.</summary>
    public sealed class DeviceInfo
    {
        public string Udid { get; set; }
        public string Name { get; set; }
        /// <summary>Apple's hardware identifier, e.g. iPhone16,2.</summary>
        public string ProductType { get; set; }
        public string OsVersion { get; set; }
        public long DiskTotal { get; set; }
        public long DiskFree { get; set; }

        public bool IsIpad => (ProductType ?? "").StartsWith("iPad", StringComparison.OrdinalIgnoreCase);
        /// <summary>"iPhone" / "iPad": used inside button and status texts.</summary>
        public string Kind => IsIpad ? "iPad" : "iPhone";
        public string OsName => IsIpad ? "iPadOS" : "iOS";
    }

    /// <summary>One user app installed on the device.</summary>
    public sealed class DeviceApp
    {
        public string BundleId { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
    }

    /// <summary>What the main button of an app card does.</summary>
    public enum PrimaryAction { Download, Install, Update, NeedsOs, Installed }

    /// <summary>Compares apps with the connected device and picks the one action that makes sense. No UI, no I/O.</summary>
    public static class AppStatus
    {
        /// <summary>
        /// Compares dotted versions number by number: 1.10 &gt; 1.9, 2.0 = 2. Returns null when either
        /// side has no leading number, so callers never claim "update available" from an unreadable version.
        /// </summary>
        public static int? CompareVersions(string a, string b)
        {
            var x = Numbers(a);
            var y = Numbers(b);
            if (x == null || y == null) return null;
            for (int i = 0; i < Math.Max(x.Count, y.Count); i++)
            {
                var d = (i < x.Count ? x[i] : 0).CompareTo(i < y.Count ? y[i] : 0);
                if (d != 0) return d;
            }
            return 0;
        }

        private static List<long> Numbers(string version)
        {
            var m = Regex.Match(version ?? "", @"^\s*v?(\d+(?:\.\d+)*)", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var parts = new List<long>();
            foreach (var p in m.Groups[1].Value.Split('.'))
            {
                if (!long.TryParse(p, out var n)) return null;
                parts.Add(n);
            }
            return parts;
        }

        /// <summary>
        /// Only iPhone/iPad apps can go on the device; the app's platform tag is empty for them. ipatool reports
        /// "unknown" for apps removed from the store, which are still worth trying.
        /// </summary>
        public static bool IsDeviceApp(AppItem app) =>
            app != null && (string.IsNullOrEmpty(app.Platform) || app.Platform == "iphone" || app.Platform == "ipad") &&
            (app.Platforms.Count == 0 || app.Platforms.Any(p => p == "iphone" || p == "ipad" || p == "unknown"));

        /// <summary>iPhone apps also run on an iPad, but an iPad-only app doesn't run on an iPhone.</summary>
        public static bool RunsOn(AppItem app, DeviceInfo device) =>
            device != null && IsDeviceApp(app) && (device.IsIpad || app.Platforms.Count == 0 || app.Platforms.Any(p => p == "iphone" || p == "unknown"));

        /// <summary>The installed copy of this app, matched by bundle ID; null when it isn't on the device.</summary>
        public static DeviceApp Find(AppItem app, IDictionary<string, DeviceApp> byBundle) =>
            app != null && app.HasBundle && byBundle != null && byBundle.TryGetValue(app.BundleId, out var found) ? found : null;

        public static Dictionary<string, DeviceApp> Index(IEnumerable<DeviceApp> apps)
        {
            var map = new Dictionary<string, DeviceApp>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in apps ?? Enumerable.Empty<DeviceApp>())
                if (!string.IsNullOrEmpty(a?.BundleId)) map[a.BundleId] = a;
            return map;
        }

        /// <summary>True when the device runs an older OS than the app's current version needs.</summary>
        public static bool NeedsNewerOs(AppItem app, DeviceInfo device) =>
            app != null && device != null && CompareVersions(device.OsVersion, app.MinOs) < 0;

        public static bool IsOutdated(AppItem app, DeviceApp installed) =>
            app != null && installed != null && CompareVersions(installed.Version, app.LatestVersion) < 0;

        public static PrimaryAction Primary(AppItem app, DeviceInfo device, DeviceApp installed)
        {
            if (!RunsOn(app, device) || app.IsPreorder) return PrimaryAction.Download;
            if (installed != null && !IsOutdated(app, installed)) return PrimaryAction.Installed;
            if (NeedsNewerOs(app, device)) return PrimaryAction.NeedsOs;
            return installed != null ? PrimaryAction.Update : PrimaryAction.Install;
        }
    }
}
