using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

/// <summary>
/// Pretends to be ipatool.exe, ideviceinfo.exe or ideviceinstaller.exe (copy it under that name), so the app can be
/// tested and photographed without an Apple ID or an iPhone. "FakeTools usbmux [port]" plays Apple's driver service.
///
/// fake-apps.txt in the folder above the exe replaces the built-in apps, one per line:
///   App ID | bundle ID | name | version Apple serves | version on the phone (empty = not installed) | behaviour
/// Behaviour: download-fails, too-new (the phone refuses it, but takes an older version), other-account (the phone refuses
/// the signature), unplugged (the cable is pulled halfway), only:EMAIL (every other Apple ID needs a license), signed:EMAIL
/// (the phone refuses the signature of every other Apple ID).
///
/// While a file named versions-fail lies next to it, the list of older versions fails. While one named offline does, downloads
/// find no network.
/// While a file named hold-download, hold-copy, hold-info, hold-list or hold-login lies next to it, that step doesn't finish:
/// downloading, copying to the phone, reading the phone, reading its apps, signing in.
///
/// ipatool keeps its session like the real one, in HOMEDRIVE + HOMEPATH\.ipatool, but only when that is inside the folder
/// above the exe. Started by hand it is always signed in and never touches the real session. Signing in: the password
/// "wrong" is refused, an email that starts with "2fa" needs a code, and "alias-x@y" turns out to be x@y. A file named
/// expired-EMAIL ends the session of that Apple ID, a fourth line "dead" in a session file only that session; a file named
/// ignore-home makes it use one folder for everybody.
///
/// A phone remembers what was installed on it, and uninstalled from it, in phone-UDID.txt, next to fake-apps.txt.
/// While a file named uninstall-fails lies there, the phone refuses to remove apps.
///
/// With USBMUXD_SOCKET_ADDRESS the iPhone tools ask there for the phone, like the real ones, and end when that connection does
/// (unless FAKE_DEAF is 1). While a file named no-answer lies next to fake-apps.txt, that phone is there but does not answer. Without the variable
/// the phone is on a cable: one of those in on-cable.txt when there is such a file. A file named cable-pulled ends that during a copy.
/// </summary>
internal static class Program
{
    private const string Udid = "00008120-000A1B2C3D4E5F60";

    private sealed class App
    {
        public long Id;
        public string Bundle, Name, Version, OnPhone, Behaviour;

        public App(params string[] f)
        {
            Id = long.Parse(f[0]);
            Bundle = f[1];
            Name = f[2];
            Version = f[3];
            OnPhone = f.Length > 4 ? f[4] : "";
            Behaviour = f.Length > 5 ? f[5] : "";
        }
    }

    // Real, open-source apps, so the store lookup finds their names, icons and requirements.
    private const string BuiltIn = @"
686449807|ph.telegra.Telegraph|Telegram Messenger|13.5.1|999.0
874139669|org.whispersystems.signal|Signal|8.41.1|8.39.0
650377962|org.videolan.vlc-ios|VLC media player|3.7.4|999.0
989804926|org.mozilla.ios.Firefox|Firefox|162.1.1|160.0
663592361|com.duckduckgo.mobile.ios|DuckDuckGo|7.250.0
324715238|org.wikimedia.wikipedia|Wikipedia|2026.12.15
1125420102|it.twsweb.Nextcloud|Nextcloud|35.3.1||download-fails
1436902243|app.ish.iSH|iSH Shell|1.3.2||too-new
979659905|ch.protonmail.protonmail|Proton Mail|7.12.15
999999901|com.example.removed|Old Removed Game|1.0";

    private static readonly List<App> Apps = Load();

    private static string DataFile(string name) => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", name);

    private static List<App> Load()
    {
        var file = DataFile("fake-apps.txt");
        var text = File.Exists(file) ? File.ReadAllText(file, Encoding.UTF8) : BuiltIn;
        return text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Select(l => new App(l.Split('|'))).ToList();
    }

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        switch (Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]).ToLowerInvariant())
        {
            case "ipatool": return IpaTool(args);
            case "ideviceinfo": return Info(args);
            case "ideviceinstaller": return Installer(args);
            default: return args.FirstOrDefault() == "usbmux" ? Usbmux(args.Length > 1 ? int.Parse(args[1]) : 27015) : 2;
        }
    }

    private static void WaitWhile(string file)
    {
        while (File.Exists(DataFile(file))) Thread.Sleep(50);
    }

    private static bool On(string variable) => Environment.GetEnvironmentVariable(variable) == "1";

    private static string After(string[] args, string flag)
    {
        var i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    // ------------------------------------------------------------------ ipatool

    private static int Error(string message)
    {
        Console.WriteLine("{\"level\":\"error\",\"error\":" + Q(message) + ",\"success\":false}");
        return 1;
    }

    private const string NoSession = "failed to get account: failed to get item: The specified item could not be found in the keyring";

    /// <summary>The session file, or null when this isn't a test: name, email and passphrase, one per line.</summary>
    private static string Session()
    {
        var home = Environment.GetEnvironmentVariable("HOMEDRIVE") + Environment.GetEnvironmentVariable("HOMEPATH");
        var data = Path.GetFullPath(DataFile("."));
        if (!Path.GetFullPath(home + "\\").StartsWith(data, StringComparison.OrdinalIgnoreCase)) return null;
        if (File.Exists(DataFile("ignore-home"))) home = DataFile("home");
        return Path.Combine(Directory.CreateDirectory(Path.Combine(home, ".ipatool")).FullName, "account");
    }

    private static int Auth(string[] args, string file)
    {
        var pass = After(args, "--keychain-passphrase");
        switch (args[1])
        {
            case "login":
                WaitWhile("hold-login");
                var email = After(args, "-e");
                if (After(args, "-p") == "wrong") return Error("invalid credentials");
                if (email.StartsWith("2fa") && After(args, "--auth-code") == null)
                {
                    Console.WriteLine("{\"level\":\"info\",\"message\":\"2FA code is required; run the command again and supply a code using the `--auth-code` flag\"}");
                    return 0;
                }
                email = email.Replace("alias-", "");
                File.WriteAllLines(file, new[] { "Name of " + email.Split('@')[0], email, pass });
                break;
            case "revoke":
                if (!File.Exists(file)) return Error(NoSession);
                File.Delete(file);
                Console.WriteLine("{\"level\":\"info\",\"success\":true}");
                return 0;
        }

        if (!File.Exists(file)) return Error(NoSession);
        var session = File.ReadAllLines(file);
        if (session[2] != "*" && session[2] != pass) return Error("failed to get account: failed to get item: aes.KeyUnwrap(): integrity check failed.");
        Console.WriteLine("{\"level\":\"info\",\"name\":" + Q(session[0]) + ",\"email\":" + Q(session[1]) + ",\"success\":true}");
        return 0;
    }

    /// <summary>Commands run at the same time and share the file.</summary>
    private static void Append(string file, string text)
    {
        for (int i = 0; ; i++)
        {
            try { File.AppendAllText(file, text); return; }
            catch (IOException) when (i < 50) { Thread.Sleep(10); }
        }
    }

    private static int IpaTool(string[] args)
    {
        // Like the real one (cobra): the global flags may come before the command.
        var lead = new List<string>();
        var k = 0;
        while (k < args.Length && args[k].StartsWith("-") && args[k] != "--")
        {
            lead.Add(args[k]);
            if ((args[k] == "--keychain-passphrase" || args[k] == "--format") && k + 1 < args.Length) lead.Add(args[++k]);
            k++;
        }
        if (k > 0 && k < args.Length) args = args.Skip(k).Concat(lead).ToArray();

        var session = args.Length == 0 || args[0].StartsWith("-") ? null : Session();
        string me = null;
        if (session != null)
        {
            // FAKE_COMMAND_LOG records which folder a command used, and whether it was told about another one.
            if (Environment.GetEnvironmentVariable("FAKE_COMMAND_LOG") is string log)
                Append(log, Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(session))) + " " + args[0] + (args[0] == "auth" ? " " + args[1] : "") +
                    (Environment.GetEnvironmentVariable("XDG_STATE_HOME") != null ? " XDG" : "") + "\n");
            if (args[0] == "auth") return Auth(args, session);
            if (!File.Exists(session)) return Error(NoSession);
            var lines = File.ReadAllLines(session);
            if (lines[2] != "*" && lines[2] != After(args, "--keychain-passphrase")) return Error("failed to get account: failed to get item: aes.KeyUnwrap(): integrity check failed.");
            if (lines.Length > 3 && args[0] != "search") return Error("invalid credentials");
            me = lines[1];
            if (args[0] != "search" && File.Exists(DataFile("expired-" + me))) return Error("auth code is required");
        }

        switch (args.FirstOrDefault())
        {
            case "auth" when On("FAKE_SIGNED_OUT"):
                return Error(NoSession);

            case "auth":
                Console.WriteLine("{\"level\":\"info\",\"name\":\"Demo User\",\"email\":\"demo@example.com\",\"success\":true}");
                return 0;

            case "list-purchases":
                Thread.Sleep(300);
                var size = int.Parse(After(args, "--max-results") ?? "10");
                if (size > 100) return Error("max results must not exceed 100");
                var page = int.Parse(After(args, "--page") ?? "1");
                // FAKE_PURCHASES pads the list, to try the page with thousands of apps.
                var pad = int.Parse(Environment.GetEnvironmentVariable("FAKE_PURCHASES") ?? "0");
                var all = Apps.Concat(Enumerable.Range(1, pad).Select(n => new App((99000000000L + n).ToString(), "com.example.app" + n, "Sample app " + n, "1.0"))).ToList();
                var rows = all.Skip((page - 1) * size).Take(size).ToList();
                Console.WriteLine("{\"level\":\"info\",\"count\":" + rows.Count + ",\"totalCount\":" + all.Count + ",\"page\":" + page + ",\"apps\":[" + string.Join(",", rows.Select((a, i) =>
                    "{\"id\":" + a.Id + ",\"bundleID\":" + Q(a.Bundle) + ",\"name\":" + Q(a.Name) + ",\"version\":" + Q(a.Version) + ",\"price\":0," +
                    "\"purchaseDate\":\"2025-0" + (9 - i % 9) + "-15T08:00:00Z\",\"platforms\":[\"" + (a.Id == 999999901 ? "unknown" : "iphone") + "\"]}")) + "]}");
                return 0;

            case "search":
                var found = Apps.Where(a => a.Name.IndexOf(args[1], StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                Console.WriteLine("{\"level\":\"info\",\"count\":" + found.Count + ",\"apps\":[" + string.Join(",", found.Select(a =>
                    "{\"id\":" + a.Id + ",\"bundleID\":" + Q(a.Bundle) + ",\"name\":" + Q(a.Name) + ",\"version\":" + Q(a.Version) + ",\"price\":0}")) + "]}");
                return 0;

            case "list-versions":
                if (File.Exists(DataFile("versions-fail"))) return Error("temporarily unavailable");
                Console.WriteLine("{\"level\":\"info\",\"externalVersionIdentifiers\":[\"801\",\"802\",\"803\"],\"success\":true}");
                return 0;

            case "get-version-metadata":
                var vid = After(args, "--external-version-id");
                Console.WriteLine("{\"level\":\"info\",\"externalVersionID\":" + Q(vid) + ",\"displayVersion\":\"1." + vid + "\",\"releaseDate\":\"2025-03-01T00:00:00Z\",\"success\":true}");
                return 0;

            case "download":
                var id = long.Parse(After(args, "-i") ?? "0");
                var app = Apps.FirstOrDefault(a => a.Id == id);
                if (File.Exists(DataFile("offline"))) return Error("dial tcp: lookup p25-buy.itunes.apple.com: no such host");
                if (app?.Behaviour == "download-fails") return Error("temporarily unavailable");
                if (app?.Behaviour.StartsWith("only:") == true && app.Behaviour != "only:" + me) return Error("license is required");
                for (int p = 0; p <= 100; p += 20) { Console.Write("\rdownloading " + p + "% |####| (" + p + "/100 MB, 25 MB/s)"); Thread.Sleep(60); }
                WaitWhile("hold-download");
                var behaviour = app?.Behaviour ?? "";
                if (behaviour.StartsWith("signed:")) behaviour = behaviour == "signed:" + me ? "" : "other-account";
                var older = After(args, "--external-version-id");
                var version = older != null ? "1." + older : app?.Version ?? "1.0";
                var file = Path.Combine(After(args, "-o"), id + "_" + version + ".ipa");
                // Tells the fake phone how to react and what it got.
                File.WriteAllText(file, (older != null && behaviour == "too-new" ? "" : behaviour) + "\n" + app?.Bundle + "|" + app?.Name + "|" + version);
                Console.WriteLine("\n{\"level\":\"info\",\"output\":" + Q(file) + ",\"purchased\":false,\"success\":true}");
                return 0;

            default:
                Console.WriteLine("ipatool version 2.8.3");
                return 0;
        }
    }

    // ------------------------------------------------------------------ iPhone tools (texts and exit codes as in the real ones)

    private static string Plist(string body) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
        "<plist version=\"1.0\">\n" + body + "\n</plist>";

    private static string Dict(params string[] pairs)
    {
        var sb = new StringBuilder("<dict>");
        for (int i = 0; i < pairs.Length; i += 2) sb.Append("<key>").Append(pairs[i]).Append("</key>").Append(pairs[i + 1]);
        return sb.Append("</dict>").ToString();
    }

    private static string S(string s) => "<string>" + WebUtility.HtmlEncode(s) + "</string>";

    /// <summary>Any UDID that starts like a real one is a phone. One that ends in C0C0 waits for "Trust", D0D0 was told "Don't Trust", E0E0 can't be read, FFFF isn't there.</summary>
    private static bool IsPhone(string udid) => udid != null && udid.StartsWith("00008120-") && !udid.EndsWith("FFFF") && (Mux == null ? !CablePulled && IsOnCable(udid) : IsListed(udid));

    private static bool CablePulled => Mux == null && File.Exists(DataFile("cable-pulled"));

    private static bool IsOnCable(string udid)
    {
        for (int i = 0; File.Exists(DataFile("on-cable.txt")); i++)
        {
            try { return File.ReadAllText(DataFile("on-cable.txt")).Contains(udid); }
            catch (IOException) when (i < 50) { Thread.Sleep(10); } // it is being written
        }
        return true;
    }

    private static readonly string Mux = Environment.GetEnvironmentVariable("USBMUXD_SOCKET_ADDRESS");

    private static NetworkStream Ask(string type)
    {
        var address = Mux.Split(':');
        var s = new TcpClient(address[0], int.Parse(address[1])).GetStream();
        var body = Encoding.UTF8.GetBytes(Plist(Dict("MessageType", S(type))));
        foreach (var n in new[] { 16 + body.Length, 1, 8, 1 }) s.Write(BitConverter.GetBytes(n), 0, 4);
        s.Write(body, 0, body.Length);
        return s;
    }

    private static bool IsListed(string udid)
    {
        var buffer = new byte[8192];
        using (var s = Ask("ListDevices"))
            if (!Encoding.UTF8.GetString(buffer, 0, s.Read(buffer, 0, buffer.Length)).Contains(udid)) return false;
        var watching = Ask("Listen");
        new Thread(() =>
        {
            try { while (watching.Read(buffer, 0, buffer.Length) > 0) { } }
            catch (IOException) { /* closed as well */ }
            if (On("FAKE_DEAF")) return;
            Console.Error.WriteLine("ideviceinstaller: Device removed");
            Environment.Exit(0); // the real tool does this too
        }) { IsBackground = true }.Start();
        return true;
    }

    /// <summary>What the tools say when a phone has left the Wi-Fi without a word.</summary>
    private static bool Silent()
    {
        if (Mux == null || !File.Exists(DataFile("no-answer"))) return false;
        Thread.Sleep(300);
        Console.Error.WriteLine("ERROR: Could not connect to lockdownd: Mux error (-8)");
        return true;
    }

    private static int Info(string[] args)
    {
        if (Silent()) return -1;
        var udid = After(args, "-u");
        if (!IsPhone(udid))
        {
            Console.Error.WriteLine("ERROR: Device " + udid + " not found!");
            return -1;
        }
        WaitWhile("hold-info");
        if (udid.EndsWith("E0E0"))
        {
            Console.Error.WriteLine("ERROR: Could not connect to lockdownd: SSL error (-5)");
            return -1;
        }
        if (udid.EndsWith("D0D0"))
        {
            Console.Error.WriteLine("ERROR: Could not connect to lockdownd: User denied pairing (-18)");
            return -1;
        }
        if (On("FAKE_UNTRUSTED") || udid.EndsWith("C0C0"))
        {
            Console.Error.WriteLine("ERROR: Could not connect to lockdownd: Pairing dialog response pending (-19)");
            return -1;
        }
        Console.Write(Plist(args.Contains("com.apple.disk_usage")
            ? Dict("TotalDiskCapacity", "<integer>128000000000</integer>", "AmountDataAvailable", "<integer>41200000000</integer>")
            : Dict("DeviceName", S(udid == Udid ? "Demo’s iPhone" : "Second iPhone"), "ProductType", S("iPhone15,4"), "ProductVersion", S("18.2"), "DeviceClass", S("iPhone"))));
        return 0;
    }

    private static int Installer(string[] args)
    {
        if (Silent()) return 1;
        var udid = After(args, "-u");
        if (!IsPhone(udid))
        {
            Console.Error.WriteLine("No device found with udid " + udid + ".");
            return 1;
        }

        if (args.Contains("list"))
        {
            WaitWhile("hold-list");
            var onPhone = Apps.Where(a => a.OnPhone.Length > 0).ToDictionary(a => a.Bundle, a => new[] { a.Bundle, a.Name, a.OnPhone });
            if (File.Exists(DataFile("phone-" + udid + ".txt")))
                foreach (var a in File.ReadAllLines(DataFile("phone-" + udid + ".txt")).Select(l => l.Split('|')))
                    if (a.Length < 3) onPhone.Remove(a[0]); // "bundle|": uninstalled
                    else onPhone[a[0]] = a;
            Console.Write(Plist("<array>" + string.Concat(onPhone.Values.Select(a =>
                Dict("CFBundleIdentifier", S(a[0]), "CFBundleDisplayName", S(a[1]), "CFBundleShortVersionString", S(a[2])))) + "</array>"));
            return 0;
        }

        if (args.Contains("uninstall"))
        {
            var bundle = After(args, "uninstall");
            Console.WriteLine("Uninstalling '" + bundle + "'");
            foreach (var p in new[] { 50, 90 }) { Console.Write("\rUninstall: RemovingApplication (" + p + "%)"); Thread.Sleep(30); }
            if (File.Exists(DataFile("uninstall-fails")))
            {
                Console.Error.WriteLine("ERROR: Uninstall failed. Got error \"MIInstallerErrorDomain\" with code 0x00000000e800002a");
                return 128;
            }
            Console.WriteLine("\rUninstall: Complete");
            File.AppendAllText(DataFile("phone-" + udid + ".txt"), bundle + "|\n");
            return 0;
        }

        var verb = args.Contains("upgrade") ? "upgrade" : "install";
        var path = After(args, verb);
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("ERROR: zip_open: " + path + ": 9");
            return 1;
        }

        var content = File.ReadAllText(path).Split('\n'); // the path can be a renamed link, so the content decides
        var behaviour = content[0];
        Console.Write("Copying '" + path + "' to device... ");
        Thread.Sleep(On("FAKE_SLOW") ? 8000 : int.Parse(Environment.GetEnvironmentVariable("FAKE_SLOW") ?? "150"));
        WaitWhile("hold-copy");
        Console.WriteLine("DONE.");

        var label = verb == "upgrade" ? "Upgrade" : "Install";
        Console.WriteLine(label.Substring(0, label.Length - (verb == "upgrade" ? 1 : 0)) + "ing 'app'");
        foreach (var p in new[] { 5, 15, 30, 60, 90 }) { Console.Write("\r" + label + ": VerifyingApplication (" + p + "%)"); Thread.Sleep(60); }
        if (behaviour == "unplugged" || CablePulled)
        {
            Console.Error.WriteLine("ideviceinstaller: Device removed");
            return 0; // the real tool does this too
        }
        if (behaviour == "other-account")
        {
            Console.Error.WriteLine("ERROR: Install failed. Got error \"ApplicationVerificationFailed\" with code 0x00000000e8008015: Failed to verify code signature of app");
            return 128;
        }
        if (behaviour == "too-new")
        {
            Console.Error.WriteLine("ERROR: Install failed. Got error \"DeviceOSVersionTooLow\" with code 0x00000000e8000087: The system version is lower than the minimum OS version specified for bundle.");
            return 128;
        }
        Console.WriteLine("\r" + label + ": Complete");
        if (content.Length > 1) File.AppendAllText(DataFile("phone-" + udid + ".txt"), content[1] + "\n");
        // FAKE_INSTALL_LOG records what went where, for tests.
        if (Environment.GetEnvironmentVariable("FAKE_INSTALL_LOG") is string log) File.AppendAllText(log, udid + " " + Path.GetFileName(path) + (Mux != null ? " wifi" : "") + "\n");
        return 0;
    }

    // ------------------------------------------------------------------ usbmux

    private static int Usbmux(int port)
    {
        var server = new TcpListener(IPAddress.Loopback, port);
        server.Start();
        Console.WriteLine("listening");
        while (true)
        {
            using (var c = server.AcceptTcpClient())
            {
                try
                {
                    var s = c.GetStream();
                    s.Read(new byte[4096], 0, 4096);
                    var body = Encoding.UTF8.GetBytes(Plist(Dict("DeviceList", "<array>" + Dict("DeviceID", "<integer>1</integer>", "MessageType", S("Attached"),
                        "Properties", Dict("ConnectionType", S("USB"), "DeviceID", "<integer>1</integer>", "SerialNumber", S(Udid))) + "</array>")));
                    foreach (var n in new[] { 16 + body.Length, 1, 8, 1 }) s.Write(BitConverter.GetBytes(n), 0, 4);
                    s.Write(body, 0, body.Length);
                }
                catch (IOException) { /* client went away */ }
            }
        }
    }
}
