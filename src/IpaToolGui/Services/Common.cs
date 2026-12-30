using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace IpaToolGui.Services
{
    public static class AppPaths
    {
        /// <summary>IPATOOLGUI_DATA points the app at another data folder (tests, screenshots, trying a build safely).</summary>
        public static string Root { get; } = Environment.GetEnvironmentVariable("IPATOOLGUI_DATA") is string custom && custom.Length > 0
            ? Path.GetFullPath(custom)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IpaToolGui");
        /// <summary>A trial run must not repoint the user's real Start menu shortcut.</summary>
        public static bool IsCustomRoot => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("IPATOOLGUI_DATA"));

        public static string BinDir => Path.Combine(Root, "bin");
        public static string IpaToolExe => Path.Combine(BinDir, "ipatool.exe");
        public static string VersionFile => Path.Combine(BinDir, "version.txt");
        public static string SettingsFile => Path.Combine(Root, "settings.json");
        public static string FavoritesFile => Path.Combine(Root, "favorites.json");
        /// <summary>Downloads that hadn't finished when the app was closed (see <see cref="QueueStore"/>).</summary>
        public static string QueueFile => Path.Combine(Root, "queue.json");
        /// <summary>The saved Apple IDs (see <see cref="AccountStore"/>).</summary>
        public static string AccountsFile => Path.Combine(Root, "accounts.json");
        /// <summary>One folder per Apple ID after the first, which uses <see cref="IpaToolStateDir"/>.</summary>
        public static string AccountsDir => Path.Combine(Root, "accounts");
        /// <summary>Cached owned-apps lists, one file per Apple ID and platform.</summary>
        public static string PurchasesDir => Path.Combine(Root, "purchases");
        /// <summary>The iPhone tools (see <see cref="DeviceTools"/>). Kept out of BinDir, which can be on the user's PATH.</summary>
        public static string DeviceToolsDir => Path.Combine(Root, "device-tools");

        /// <summary>
        /// Where ipatool keeps its encrypted session (keyring files + cookies) when it is started without a folder of its
        /// own. Same rules as its cmd/state_directory.go: an existing ~\.ipatool wins over the XDG folders.
        /// </summary>
        public static string IpaToolStateDir
        {
            get
            {
                var home = Environment.GetEnvironmentVariable("HOMEDRIVE") + Environment.GetEnvironmentVariable("HOMEPATH");
                if (home.Length == 0) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var usual = Path.Combine(home, ".ipatool");
                if (Directory.Exists(usual)) return usual;
                var xdg = IpaTool.StateVariables.Select(Environment.GetEnvironmentVariable).FirstOrDefault(IsAbsolute);
                return xdg == null ? usual : Path.Combine(xdg, "ipatool");
            }
        }

        private static bool IsAbsolute(string path) =>
            path != null && (path.StartsWith(@"\\") || (path.Length > 2 && path[1] == ':' && (path[2] == '\\' || path[2] == '/')));

        /// <summary>ipatool's cache (Go os.UserCacheDir): the Unicorn emulator and the Apple files it runs.</summary>
        public static string IpaToolCacheDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ipatool");

        /// <summary>
        /// True when ipatool has already downloaded what the first sign-in needs, so the next one
        /// only sets up the virtual device. Folder names inside carry versions, so only check for files.
        /// </summary>
        public static bool IpaToolCacheReady()
        {
            try
            {
                foreach (var sub in new[] { "unicorn", "sap" })
                {
                    var dir = Path.Combine(IpaToolCacheDir, sub);
                    if (!Directory.Exists(dir) || !Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any()) return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string DefaultDownloadDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "IPA");
    }

    public sealed class AppSettings
    {
        public string DownloadFolder { get; set; }
        public bool AutoPurchase { get; set; } = true;
        public bool AutoUpdate { get; set; } = true;
        /// <summary>An IPA that was only downloaded to be installed is deleted when it is on the device.</summary>
        public bool DeleteAfterInstall { get; set; }
        public string LastEmail { get; set; }
        public string Country { get; set; }
        public string ProtectedPassphrase { get; set; }

        /// <summary>"auto" (follow Windows) or a code from <see cref="Loc.Languages"/>.</summary>
        public string Language { get; set; } = Loc.Auto;

        /// <summary>"system" (default: follow Windows), "dark" or "light".</summary>
        public string Theme { get; set; } = ThemeManager.System;

        /// <summary>Devices that are also used over Wi-Fi.</summary>
        public List<WifiDevice> WifiDevices { get; set; } = new List<WifiDevice>();

        public static AppSettings Load()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                    s = Json.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8));
            }
            catch
            {
                // corrupted settings: start fresh
            }

            s = s ?? new AppSettings();
            if (string.IsNullOrWhiteSpace(s.DownloadFolder)) s.DownloadFolder = AppPaths.DefaultDownloadDir;
            if (string.IsNullOrWhiteSpace(s.Country)) s.Country = DefaultCountry();
            s.WifiDevices = (s.WifiDevices ?? new List<WifiDevice>()).Where(d => !string.IsNullOrEmpty(d?.Udid)).ToList();
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                File.WriteAllText(AppPaths.SettingsFile, Json.Serialize(this), Encoding.UTF8);
            }
            catch
            {
                // non-fatal
            }
        }

        /// <summary>
        /// On Windows ipatool keeps the session in an encrypted file keyring that needs a passphrase.
        /// We generate a random one and protect it with DPAPI (only this Windows user can read it).
        /// </summary>
        public string GetPassphrase()
        {
            if (!string.IsNullOrEmpty(ProtectedPassphrase))
            {
                try { return Secrets.Unprotect(ProtectedPassphrase); }
                catch (Exception ex) when (Secrets.IsUnreadable(ex)) { /* make a new one */ }
            }

            var pass = Secrets.NewPassphrase();
            SetPassphrase(pass);
            return pass;
        }

        /// <summary>The passphrase without making one when there is none: for the command line, which must not change the settings.</summary>
        public string ReadPassphrase()
        {
            if (string.IsNullOrEmpty(ProtectedPassphrase)) return null;
            try { return Secrets.Unprotect(ProtectedPassphrase); }
            catch (Exception ex) when (Secrets.IsUnreadable(ex)) { return null; }
        }

        public void SetPassphrase(string pass)
        {
            ProtectedPassphrase = Secrets.Protect(pass);
            Save();
        }

        private static string DefaultCountry()
        {
            try
            {
                var c = RegionInfo.CurrentRegion.TwoLetterISORegionName.ToLowerInvariant();
                return c.Length == 2 ? c : "us";
            }
            catch
            {
                return "us";
            }
        }
    }

    /// <summary>Text that only this Windows user can read (DPAPI), as Base64.</summary>
    public static class Secrets
    {
        public static string Protect(string text) =>
            Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));

        public static string Unprotect(string text) =>
            Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text), null, DataProtectionScope.CurrentUser));

        /// <summary>The text is damaged, missing, or was protected by another Windows user.</summary>
        public static bool IsUnreadable(Exception ex) =>
            ex is CryptographicException || ex is FormatException || ex is IOException || ex is UnauthorizedAccessException;

        public static string NewPassphrase()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }

    public static class Json
    {
        private static readonly JavaScriptSerializer S = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static Dictionary<string, object> ParseObject(string s)
        {
            try { return S.DeserializeObject(s) as Dictionary<string, object>; }
            catch { return null; }
        }

        public static string Serialize(object o) => S.Serialize(o);
        public static T Deserialize<T>(string s) => S.Deserialize<T>(s);

        private static object Get(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out var v) ? v : null;

        public static string Str(this Dictionary<string, object> d, string key)
        {
            var v = Get(d, key);
            return v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static long Long(this Dictionary<string, object> d, string key)
        {
            var v = Get(d, key);
            if (v == null) return 0;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        public static double Dbl(this Dictionary<string, object> d, string key)
        {
            var v = Get(d, key);
            if (v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        public static bool? Bool(this Dictionary<string, object> d, string key) => Get(d, key) as bool?;

        public static DateTime? Date(this Dictionary<string, object> d, string key)
        {
            var s = d.Str(key);
            if (string.IsNullOrEmpty(s)) return null;
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dt)
                ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                : (DateTime?)null;
        }

        public static IEnumerable<Dictionary<string, object>> Objects(this Dictionary<string, object> d, string key) =>
            (Get(d, key) as IEnumerable)?.OfType<Dictionary<string, object>>() ?? Enumerable.Empty<Dictionary<string, object>>();

        public static IEnumerable<string> Strings(this Dictionary<string, object> d, string key)
        {
            var v = Get(d, key);
            if (v is string || !(v is IEnumerable e)) return Enumerable.Empty<string>();
            return e.Cast<object>().Where(x => x != null).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture));
        }
    }

    public static class Format
    {
        public static string Size(long bytes)
        {
            if (bytes <= 0) return "";
            string[] units = { "B", "KB", "MB", "GB" };
            double v = bytes;
            int i = 0;
            while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
            return v.ToString(i >= 2 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + units[i];
        }

        public static string Count(long n)
        {
            if (n >= 1_000_000) return (n / 1_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            if (n >= 1_000) return (n / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
            return n.ToString(CultureInfo.InvariantCulture);
        }

        public static string Duration(TimeSpan t) =>
            t.TotalMinutes >= 1 ? Loc.F("duration_min", (int)t.TotalMinutes, t.Seconds) : Loc.F("duration_sec", Math.Max(1, t.Seconds));
    }

    /// <summary>Turns raw ipatool errors into localized guidance.</summary>
    public static class Errors
    {
        // ipatool signs in again by itself when a session has expired. "auth code is required" is how that ends with an
        // Apple ID that has two-factor authentication, which is the usual case.
        private static bool NeedsSignIn(string e) =>
            e.Contains("failed to get account") || e.Contains("integrity check failed") || e.Contains("not found in the keyring") ||
            e.Contains("password token is expired") || e.Contains("auth code is required");

        /// <summary>A command failed because its session is gone. Not for the result of a sign-in itself.</summary>
        public static bool IsNotLoggedIn(string err)
        {
            var e = (err ?? "").ToLowerInvariant();
            return NeedsSignIn(e) || e.Contains("invalid credentials"); // the password was changed since
        }

        /// <summary>An Apple ID from another country, or one that owns the app, could succeed where this one failed.</summary>
        public static bool IsWrongAccount(string err)
        {
            var e = (err ?? "").ToLowerInvariant();
            return new[] { "license is required", "purchasing paid apps is not supported", "app not found", "temporarily unavailable", "not available" }.Any(e.Contains);
        }

        private static readonly (Func<string, bool> Match, string Key)[] Rules =
        {
            (NeedsSignIn, "err_not_logged_in"),
            (e => e.Contains("ignored the folder"), "err_ipatool_shared"),
            (e => e.Contains("license is required"), "err_license"),
            (e => e.Contains("purchasing paid apps is not supported"), "err_paid"),
            (e => e.Contains("subscription required"), "err_subscription"),
            (e => e.Contains("app not found"), "err_not_found"),
            (e => e.Contains("country code is invalid") || e.Contains("storefront"), "err_storefront"),
            (e => e.Contains("2fa code must contain"), "err_2fa_digits"),
            (e => e.Contains("fresh 2fa code") || e.Contains("expired 2fa code"), "err_2fa_fresh"),
            (e => e.Contains("invalid credentials"), "err_credentials"),
            (e => e.Contains("account is disabled"), "err_disabled"),
            (e => e.Contains("temporarily unavailable"), "err_unavailable"),
            (e => e.Contains("429") || e.Contains("too many requests"), "err_429"),
            (e => e.Contains("403"), "err_403"),
            (e => e.Contains("no such host") || e.Contains("dial tcp") || e.Contains("timeout") || e.Contains("connection") || e.Contains("unexpected eof"), "err_network"),
            (e => e.Contains("keychain passphrase"), "err_passphrase"),
        };

        private static string KeyOf(string err)
        {
            var e = (err ?? "").ToLowerInvariant();
            return Rules.FirstOrDefault(r => r.Match(e)).Key;
        }

        /// <summary>It is likely to work in a few minutes: there is no network, or Apple asks to slow down.</summary>
        public static bool IsTemporary(string err) => KeyOf(err) is string key && (key == "err_429" || key == "err_network");

        public static string Friendly(string err)
        {
            if (string.IsNullOrWhiteSpace(err)) return Loc.T("err_unknown");
            var key = KeyOf(err);
            return key == null ? err : Loc.T(key) + Environment.NewLine + Environment.NewLine + Loc.F("err_details", err);
        }
    }
}
