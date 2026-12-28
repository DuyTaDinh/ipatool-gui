using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using IpaToolGui.Services;

namespace IpaToolGui.Tests
{
    /// <summary>
    /// An iPhone on the network, with everything the app itself says to one: a session with real TLS and certificates, the
    /// Wi-Fi setting, and the heartbeat. It listens on this PC only, every phone at an address of its own (127.0.0.x).
    /// </summary>
    internal sealed class FakePhone : IDisposable
    {
        private static readonly List<FakePhone> OnNetwork = new List<FakePhone>();
        private static int _addresses = 10;
        /// <summary>The same for all of them, like the real one.</summary>
        private static readonly int LockdownPort = FreePort();

        private readonly TcpListener _lockdown, _heartbeat;
        private readonly HashSet<TcpClient> _open = new HashSet<TcpClient>();
        private readonly X509Certificate2 _certificate;
        private readonly byte[] _hostKey;
        private volatile bool _present = true;

        public string HostId { get; } = Guid.NewGuid().ToString().ToUpperInvariant();
        /// <summary>What Apple's service keeps about this phone.</summary>
        public string Record { get; }
        public volatile bool WifiOn;
        public volatile int Polos;
        public IPAddress Address { get; } = new IPAddress(new byte[] { 127, 0, 0, (byte)Interlocked.Increment(ref _addresses) });
        public int Port => LockdownPort;

        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        /// <summary>Whether it is on the network. Leaving ends every connection at once.</summary>
        public bool Present
        {
            get => _present;
            set
            {
                _present = value;
                if (value) return;
                lock (_open) foreach (var c in _open) c.Close();
            }
        }

        /// <param name="impostor">It has another key than the phone in the pair record.</param>
        public FakePhone(bool impostor = false)
        {
            using (var device = new RSACng(2048))
            using (var other = new RSACng(2048))
            using (var host = new RSACng(2048))
            using (var expected = SelfSigned(device, "Device"))
            using (var shown = SelfSigned(impostor ? other : device, "Device"))
            using (var hostCertificate = SelfSigned(host, "Host"))
            {
                _certificate = new X509Certificate2(shown.Export(X509ContentType.Pfx, "x"), "x");
                _hostKey = hostCertificate.GetPublicKey();
                Record = "<plist version=\"1.0\"><dict><key>DeviceCertificate</key><data>" + Pem("CERTIFICATE", expected.RawData) + "</data><key>HostCertificate</key><data>" +
                    Pem("CERTIFICATE", hostCertificate.RawData) + "</data><key>HostPrivateKey</key><data>" + Pem("RSA PRIVATE KEY", Pkcs1(host.ExportParameters(true))) +
                    "</data><key>HostID</key><string>" + HostId + "</string><key>SystemBUID</key><string>B-U-I-D</string><key>WiFiMACAddress</key><string>02:00:00:00:00:01</string></dict></plist>";
            }
            _lockdown = new TcpListener(Address, LockdownPort);
            _heartbeat = new TcpListener(Address, 0);
            Listen(_lockdown, Lockdown);
            Listen(_heartbeat, Heartbeat);
        }

        /// <summary>Makes the app find this phone on the network, and on a cable when the driver lists it, until this is disposed.</summary>
        public IDisposable Announce(string udid) => new Announcement(udid, this);

        private sealed class Announcement : IDisposable
        {
            private readonly string _udid;
            private readonly FakePhone _phone;

            public Announcement(string udid, FakePhone phone)
            {
                _udid = udid;
                _phone = phone;
                UiHost.Driver.Records[udid] = phone.Record;
                UiHost.Driver.Addresses[udid] = new IPEndPoint(phone.Address, phone.Port);
                WifiLink.LockdownPort = phone.Port;
                WifiLink.RestAfterLoss = TimeSpan.FromMilliseconds(100);
                lock (OnNetwork) OnNetwork.Add(phone);
                WifiLink.Find = pair => { lock (OnNetwork) return OnNetwork.Where(p => p.Present && p.HostId == pair.HostId).Select(p => p.Address).ToArray(); };
            }

            public void Dispose()
            {
                lock (OnNetwork) OnNetwork.Remove(_phone);
                UiHost.Driver.Addresses.TryRemove(_udid, out _);
                UiHost.Driver.Records.TryRemove(_udid, out _);
            }
        }

        // ------------------------------------------------------------------ keys

        private static X509Certificate2 SelfSigned(RSA key, string name) =>
            new CertificateRequest("CN=" + name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));

        private static string Pem(string type, byte[] der) => Convert.ToBase64String(Encoding.ASCII.GetBytes(
            "-----BEGIN " + type + "-----\n" + Convert.ToBase64String(der, Base64FormattingOptions.InsertLineBreaks) + "\n-----END " + type + "-----\n"));

        internal static byte[] Der(byte tag, params byte[][] parts)
        {
            var body = parts.SelectMany(p => p).ToArray();
            var length = body.Length < 128 ? new[] { (byte)body.Length }
                : body.Length < 256 ? new byte[] { 0x81, (byte)body.Length } : new byte[] { 0x82, (byte)(body.Length >> 8), (byte)body.Length };
            return new[] { tag }.Concat(length).Concat(body).ToArray();
        }

        internal static byte[] Pkcs1(RSAParameters k)
        {
            byte[] Number(byte[] n)
            {
                var value = n.SkipWhile(b => b == 0).DefaultIfEmpty().ToArray();
                return Der(0x02, value[0] < 128 ? value : new byte[] { 0 }.Concat(value).ToArray()); // or it would be negative
            }
            return Der(0x30, Number(new byte[] { 0 }), Number(k.Modulus), Number(k.Exponent), Number(k.D), Number(k.P), Number(k.Q), Number(k.DP), Number(k.DQ), Number(k.InverseQ));
        }

        // ------------------------------------------------------------------ services

        private void Listen(TcpListener listener, Action<TcpClient> serve)
        {
            listener.Start();
            new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        var client = listener.AcceptTcpClient();
                        new Thread(() =>
                        {
                            lock (_open) _open.Add(client);
                            try { if (_present) serve(client); }
                            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is AuthenticationException || ex is InvalidOperationException) { /* the other side has gone */ }
                            finally
                            {
                                lock (_open) _open.Remove(client);
                                client.Close();
                            }
                        }) { IsBackground = true }.Start();
                    }
                }
                catch (SocketException) { /* stopped */ }
            }) { IsBackground = true }.Start();
        }

        private void Lockdown(TcpClient client)
        {
            Stream stream = client.GetStream();
            while (true)
            {
                var message = Receive(stream);
                var request = message.Str("Request");
                (string, object) Reply = ("Request", request);
                switch (request)
                {
                    case "StartSession" when message.Str("HostID") != HostId:
                        Send(stream, Reply, ("Error", "InvalidHostID"));
                        break;
                    case "StartSession":
                        Send(stream, Reply, ("SessionID", "1"), ("EnableSessionSSL", true));
                        stream = Secure(stream);
                        break;
                    case "GetValue" when message.Str("Key") == "EnableWifiConnections" && message.Str("Domain") == "com.apple.mobile.wireless_lockdown":
                        if (WifiOn) Send(stream, Reply, ("Value", true));
                        else Send(stream, Reply, ("Error", "MissingValue"));
                        break;
                    case "SetValue" when message.Str("Key") == "EnableWifiConnections":
                        WifiOn = message.Bool("Value") == true;
                        Send(stream, Reply);
                        break;
                    case "StartService" when message.Str("Service") == "com.apple.mobile.heartbeat":
                        Send(stream, Reply, ("Port", ((IPEndPoint)_heartbeat.LocalEndpoint).Port), ("EnableServiceSSL", true));
                        break;
                    default:
                        Send(stream, Reply, ("Error", "InvalidRequest"));
                        break;
                }
            }
        }

        private void Heartbeat(TcpClient client)
        {
            var stream = Secure(client.GetStream());
            while (true)
            {
                Send(stream, ("Command", "Marco"), ("Interval", 10));
                if (Receive(stream).Str("Command") == "Polo") Polos++;
                Thread.Sleep(100);
            }
        }

        private Stream Secure(Stream stream)
        {
            var tls = new SslStream(stream, false, (s, certificate, chain, errors) => certificate != null && certificate.GetPublicKey().SequenceEqual(_hostKey));
            tls.AuthenticateAsServer(_certificate, true, SslProtocols.Tls12, false);
            return tls;
        }

        private static void Send(Stream stream, params (string, object)[] message)
        {
            var body = Encoding.UTF8.GetBytes(Plist.Write(message));
            stream.Write(BitConverter.GetBytes(IPAddress.HostToNetworkOrder(body.Length)).Concat(body).ToArray(), 0, body.Length + 4);
        }

        private static Dictionary<string, object> Receive(Stream stream) =>
            Plist.ParseDictionary(Encoding.UTF8.GetString(Read(stream, IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(stream, 4), 0)))));

        private static byte[] Read(Stream stream, int count)
        {
            var buffer = new byte[count];
            for (int read = 0, n; read < count; read += n)
                if ((n = stream.Read(buffer, read, count - read)) == 0) throw new EndOfStreamException();
            return buffer;
        }

        public void Dispose()
        {
            _lockdown.Stop();
            _heartbeat.Stop();
            Present = false;
            _certificate.Dispose(); // Windows keeps its key in a file until then
        }
    }
}
