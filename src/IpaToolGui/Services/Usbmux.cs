using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace IpaToolGui.Services
{
    public sealed class UsbDevice
    {
        public string Udid { get; set; }
        public bool IsUsb { get; set; }
        /// <summary>Apple's service numbers the connections, so a device that was unplugged for a moment gets another one.</summary>
        public long Number { get; set; }
        public string Connection => Udid + "/" + Number;
    }

    /// <summary>
    /// Asks Apple's own driver service (usbmux, installed by Apple Devices or iTunes) which devices are plugged in.
    /// It listens on localhost only, so this works before any extra tool is downloaded and costs a few milliseconds.
    /// </summary>
    public static class Usbmux
    {
        /// <summary>Apple's port. IPATOOLGUI_USBMUX_PORT points at a stand-in, so tests never see a real phone.</summary>
        public static readonly int DefaultPort =
            int.TryParse(Environment.GetEnvironmentVariable("IPATOOLGUI_USBMUX_PORT"), out var custom) ? custom : 27015;
        private const int HeaderSize = 16;
        private const int MaxReply = 4 * 1024 * 1024;

        /// <summary>Returns the devices, or null when the driver service isn't running.</summary>
        public static async Task<List<UsbDevice>> ListAsync(int? port = null, int timeoutMs = 3000)
        {
            using (var client = new TcpClient())
            using (var cts = new CancellationTokenSource())
            {
                var work = ExchangeAsync(client, port ?? DefaultPort);
                if (await Task.WhenAny(work, Task.Delay(timeoutMs, cts.Token)).ConfigureAwait(false) != work)
                {
                    client.Close(); // unblocks the pending call; its exception is observed below
                    _ = work.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    return null;
                }

                cts.Cancel();
                try { return Parse(await work.ConfigureAwait(false)); }
                catch (Exception ex) when (ex is SocketException || ex is IOException || ex is ObjectDisposedException) { return null; }
            }
        }

        private static async Task<string> ExchangeAsync(TcpClient client, int port)
        {
            await client.ConnectAsync("127.0.0.1", port).ConfigureAwait(false);
            var stream = client.GetStream();
            var request = Request();
            await stream.WriteAsync(request, 0, request.Length).ConfigureAwait(false);

            var header = await ReadAsync(stream, HeaderSize).ConfigureAwait(false);
            var length = BitConverter.ToInt32(header, 0) - HeaderSize;
            if (length < 0 || length > MaxReply) throw new IOException("Unexpected usbmux reply.");
            return Encoding.UTF8.GetString(await ReadAsync(stream, length).ConfigureAwait(false));
        }

        /// <summary>Header (little-endian): total length, protocol version 1, message type 8 (plist), tag; then the plist.</summary>
        internal static byte[] Request()
        {
            var body = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>" +
                "<key>MessageType</key><string>ListDevices</string>" +
                "<key>ClientVersionString</key><string>IpaToolGui</string>" +
                "<key>ProgName</key><string>IpaToolGui</string></dict></plist>");
            var packet = new List<byte>(HeaderSize + body.Length);
            foreach (var n in new[] { HeaderSize + body.Length, 1, 8, 1 }) packet.AddRange(BitConverter.GetBytes(n));
            packet.AddRange(body);
            return packet.ToArray();
        }

        private static async Task<byte[]> ReadAsync(Stream stream, int count)
        {
            var buffer = new byte[count];
            for (int read = 0; read < count;)
            {
                var n = await stream.ReadAsync(buffer, read, count - read).ConfigureAwait(false);
                if (n == 0) throw new IOException("usbmux closed the connection.");
                read += n;
            }
            return buffer;
        }

        /// <summary>
        /// Some versions of Apple's service leave out the hyphen in the 25-character UDIDs of newer devices. The tools
        /// add it before comparing, so "00008120000A..." would never match the phone they see as "00008120-000A...".
        /// </summary>
        private static string Udid(string serial) => serial.Length == 24 && !serial.Contains("-") ? serial.Insert(8, "-") : serial;

        /// <summary>A device on both USB and Wi-Fi is listed twice; USB wins.</summary>
        internal static List<UsbDevice> Parse(string xml)
        {
            var root = Plist.ParseDictionary(xml);
            return root.Objects("DeviceList")
                .Select(d => d.TryGetValue("Properties", out var p) ? p as Dictionary<string, object> : null)
                .Where(p => p != null && !string.IsNullOrEmpty(p.Str("SerialNumber")))
                .Select(p => new UsbDevice { Udid = Udid(p.Str("SerialNumber")), IsUsb = p.Str("ConnectionType") != "Network", Number = p.Long("DeviceID") })
                .GroupBy(d => d.Udid, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(d => d.IsUsb).First())
                .ToList();
        }
    }
}
