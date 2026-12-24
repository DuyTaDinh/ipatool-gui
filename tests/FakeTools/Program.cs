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
/// tested and photographed without an Apple ID or an iPhone. "FakeTools usbmux" plays Apple's driver service.
/// </summary>
internal static class Program
{
    private const string Udid = "00008120-000A1B2C3D4E5F60";

    private static readonly (long Id, string Bundle, string Name, string OnPhone)[] Apps =
    {
        (686449807, "ph.telegra.Telegraph", "Telegram Messenger", "999.0"),
        (544007664, "com.google.ios.youtube", "YouTube", "18.1.1"),
        (324684580, "com.spotify.client", "Spotify", "8.9.0"),
        (324715238, "org.wikimedia.wikipedia", "Wikipedia", "999.0"),
        (570060128, "com.duolingo.DuolingoMobile", "Duolingo", null),
        (310633997, "net.whatsapp.WhatsApp", "WhatsApp Messenger", "999.0"),
        (284882215, "com.facebook.Facebook", "Facebook", null),
        (389801252, "com.burbn.instagram", "Instagram", null),
        (985746746, "com.hammerandchisel.discord", "Discord", null),
        (1232780281, "notion.id", "Notion", null),
        (422689480, "com.google.Gmail", "Gmail", null),
        (999999901, "com.example.removed", "Old Removed Game", null),
    };

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        switch (Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]).ToLowerInvariant())
        {
            case "ipatool": return IpaTool(args);
            case "ideviceinfo": return Info(args);
            case "ideviceinstaller": return Installer(args);
            default: return args.FirstOrDefault() == "usbmux" ? Usbmux() : 2;
        }
    }

    private static string After(string[] args, string flag)
    {
        var i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    // ------------------------------------------------------------------ ipatool

    private static int IpaTool(string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "auth" when Environment.GetEnvironmentVariable("FAKE_SIGNED_OUT") == "1":
                Console.WriteLine("{\"level\":\"error\",\"error\":\"failed to get account: The specified item could not be found in the keyring\",\"success\":false}");
                return 1;

            case "auth":
                Console.WriteLine("{\"level\":\"info\",\"name\":\"Demo User\",\"email\":\"demo@example.com\",\"success\":true}");
                return 0;

            case "list-purchases":
                Thread.Sleep(600);
                var size = int.Parse(After(args, "--max-results") ?? "10");
                var page = int.Parse(After(args, "--page") ?? "1");
                // FAKE_PURCHASES pads the list, to try the page with thousands of apps.
                var pad = int.Parse(Environment.GetEnvironmentVariable("FAKE_PURCHASES") ?? "0");
                var all = Apps.Select(a => (a.Id, a.Bundle, a.Name)).Concat(Enumerable.Range(1, pad).Select(n => (900000000L + n, "com.example.app" + n, "Sample app " + n))).ToList();
                var rows = all.Skip((page - 1) * size).Take(size).Select((a, i) =>
                    "{\"id\":" + a.Item1 + ",\"bundleID\":" + Q(a.Item2) + ",\"name\":" + Q(a.Item3) + ",\"version\":\"1.0\",\"price\":0," +
                    "\"purchaseDate\":\"2024-0" + (i % 9 + 1) + "-15T08:00:00Z\",\"platforms\":[\"" + (a.Item1 == 999999901 ? "unknown" : "iphone") + "\"]}");
                Console.WriteLine("{\"level\":\"info\",\"count\":" + size + ",\"totalCount\":" + all.Count + ",\"page\":" + page + ",\"apps\":[" + string.Join(",", rows) + "]}");
                return 0;

            case "search":
                Console.WriteLine("{\"level\":\"info\",\"count\":3,\"apps\":[" + string.Join(",", Apps.Take(3).Select(a =>
                    "{\"id\":" + a.Id + ",\"bundleID\":" + Q(a.Bundle) + ",\"name\":" + Q(a.Name) + ",\"version\":\"\",\"price\":0}")) + "]}");
                return 0;

            case "list-versions":
                Console.WriteLine("{\"level\":\"info\",\"externalVersionIdentifiers\":[\"801\",\"802\",\"803\"],\"success\":true}");
                return 0;

            case "get-version-metadata":
                var vid = After(args, "--external-version-id");
                Console.WriteLine("{\"level\":\"info\",\"externalVersionID\":" + Q(vid) + ",\"displayVersion\":\"1." + vid + "\",\"releaseDate\":\"2025-03-01T00:00:00Z\",\"success\":true}");
                return 0;

            case "download":
                var id = long.Parse(After(args, "-i") ?? "0");
                if (id == 985746746) // Discord: one app that always fails, for the batch summary
                {
                    Console.WriteLine("{\"level\":\"error\",\"error\":\"temporarily unavailable\",\"success\":false}");
                    return 1;
                }
                for (int p = 0; p <= 100; p += 20) { Console.Write("\rdownloading " + p + "% |####| (" + p + "/100 MB, 25 MB/s)"); Thread.Sleep(120); }
                var version = After(args, "--external-version-id") is string ext ? "1." + ext : "50.0";
                var file = Path.Combine(After(args, "-o"), id + "_" + version + ".ipa");
                File.WriteAllText(file, id == 1232780281 ? "too new" : "fake ipa"); // Notion: the phone refuses it
                Console.WriteLine("\n{\"level\":\"info\",\"output\":" + Q(file) + ",\"purchased\":false,\"success\":true}");
                return 0;

            default:
                Console.WriteLine("ipatool version 2.8.3");
                return 0;
        }
    }

    // ------------------------------------------------------------------ iPhone tools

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

    private static int Info(string[] args)
    {
        if (Environment.GetEnvironmentVariable("FAKE_UNTRUSTED") == "1")
        {
            Console.Error.WriteLine("ERROR: Could not connect to lockdownd: Pairing dialog response pending (-19)");
            return 255;
        }
        Console.WriteLine(Plist(args.Contains("com.apple.disk_usage")
            ? Dict("TotalDiskCapacity", "<integer>128000000000</integer>", "AmountDataAvailable", "<integer>41200000000</integer>")
            : Dict("DeviceName", S("Demo’s iPhone"), "ProductType", S("iPhone15,4"), "ProductVersion", S("17.5"), "DeviceClass", S("iPhone"))));
        return 0;
    }

    private static int Installer(string[] args)
    {
        if (After(args, "-u") != Udid)
        {
            Console.Error.WriteLine("No device found with udid " + After(args, "-u") + ".");
            return 1;
        }

        if (args.Contains("list"))
        {
            Console.WriteLine(Plist("<array>" + string.Concat(Apps.Where(a => a.OnPhone != null).Select(a =>
                Dict("CFBundleIdentifier", S(a.Bundle), "CFBundleDisplayName", S(a.Name), "CFBundleShortVersionString", S(a.OnPhone)))) + "</array>"));
            return 0;
        }

        var verb = args.Contains("upgrade") ? "upgrade" : "install";
        var path = After(args, verb);
        if (!File.Exists(path)) { Console.Error.WriteLine("ERROR: stat: " + path + ": No such file or directory"); return 1; }
        Console.Write("Copying '" + path + "' to device... ");
        Thread.Sleep(Environment.GetEnvironmentVariable("FAKE_SLOW") == "1" ? 8000 : 250);
        Console.WriteLine("DONE.");

        var label = verb == "upgrade" ? "Upgrade" : "Install";
        Console.WriteLine(label + "ing '" + Path.GetFileName(path) + "'");
        foreach (var p in new[] { 5, 15, 30, 60, 90 }) { Console.Write("\r" + label + ": VerifyingApplication (" + p + "%)"); Thread.Sleep(100); }
        if (File.ReadAllText(path) == "unplugged")
        {
            Console.Error.WriteLine("ideviceinstaller: Device removed");
            return 0; // the real tool does this too
        }
        if (File.ReadAllText(path) == "too new") // the path can be a renamed link, so the content decides
        {
            Console.Error.WriteLine("ERROR: Install failed. Got error \"DeviceOSVersionTooLow\" with code 0x00000000e8000087: The system version is lower than the minimum OS version specified for bundle.");
            return 128;
        }
        Console.WriteLine("\r" + label + ": Complete");
        return 0;
    }

    // ------------------------------------------------------------------ usbmux

    private static int Usbmux()
    {
        var server = new TcpListener(IPAddress.Loopback, 27015);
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
