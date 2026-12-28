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
using System.Text.RegularExpressions;

namespace IpaToolGui.Services
{
    /// <summary>
    /// What this PC and the device exchanged when "Trust" was tapped. Apple's service keeps it. It contains a private key,
    /// so it is only held in memory, and never logged.
    /// </summary>
    public sealed class PairRecord : IDisposable
    {
        public string HostId { get; private set; }
        public string SystemBuid { get; private set; }
        /// <summary>The device's real Wi-Fi address; devices before iOS 26.4 are recognized by it.</summary>
        public string WifiMac { get; private set; }

        private byte[] _pfx;
        private string _password;
        private X509Certificate2 _host;
        /// <summary>
        /// This PC's certificate with its private key. Windows' TLS can't use a key that exists in memory only, so it goes into
        /// the user's key store. That only happens when there is a device to talk to, and disposing removes it from there.
        /// </summary>
        public X509Certificate2 Host => _host ?? (_host = new X509Certificate2(_pfx, _password, X509KeyStorageFlags.UserKeySet));

        /// <summary>The device's public key: proves over the network that it is this device and not one that pretends to be.</summary>
        public byte[] DeviceKey { get; private set; }

        /// <summary>Null when the text isn't a complete pair record.</summary>
        public static PairRecord Parse(string plist)
        {
            var d = Plist.ParseDictionary(plist);
            try
            {
                var record = new PairRecord { HostId = d.Str("HostID"), SystemBuid = d.Str("SystemBUID"), WifiMac = d.Str("WiFiMACAddress") };
                if (string.IsNullOrEmpty(record.HostId) || string.IsNullOrEmpty(record.SystemBuid)) return null;
                using (var device = new X509Certificate2(Pem(d.Str("DeviceCertificate")))) record.DeviceKey = device.GetPublicKey();
                using (var rsa = new RSACng())
                using (var certificate = new X509Certificate2(Pem(d.Str("HostCertificate"))))
                {
                    rsa.ImportParameters(ParseKey(Pem(d.Str("HostPrivateKey"))));
                    record._password = Guid.NewGuid().ToString("N");
                    using (var withKey = certificate.CopyWithPrivateKey(rsa)) record._pfx = withKey.Export(X509ContentType.Pfx, record._password);
                }
                return record;
            }
            catch (Exception ex) when (ex is FormatException || ex is CryptographicException || ex is ArgumentException || ex is IndexOutOfRangeException)
            {
                return null;
            }
        }

        /// <summary>A PEM file inside a plist's data element: Base64 twice.</summary>
        private static byte[] Pem(string data)
        {
            var pem = Encoding.ASCII.GetString(Convert.FromBase64String(data ?? ""));
            return Convert.FromBase64String(Regex.Replace(pem, @"-----[^-]+-----|\s", ""));
        }

        /// <summary>
        /// RSAPrivateKey of PKCS#1 (version, n, e, d, p, q, dp, dq, qinv), also inside PKCS#8. .NET Framework has no reader for it.
        /// </summary>
        internal static RSAParameters ParseKey(byte[] der)
        {
            var pos = 0;
            int Open(byte tag)
            {
                if (der[pos++] != tag) throw new FormatException("Not an RSA private key.");
                int length = der[pos++];
                if (length <= 0x80) return length;
                var bytes = length & 0x7f;
                for (length = 0; bytes > 0; bytes--) length = length << 8 | der[pos++];
                return length;
            }
            byte[] Number(int size = 0)
            {
                var length = Open(0x02);
                var value = der.Skip(pos).Take(length).SkipWhile(b => b == 0).ToArray();
                pos += length;
                return value.Length >= size ? value : new byte[size - value.Length].Concat(value).ToArray();
            }

            Open(0x30);
            Number();
            if (der[pos] == 0x30) // PKCS#8: skip the algorithm, then the same thing in an octet string
            {
                var algorithm = Open(0x30);
                pos += algorithm;
                Open(0x04);
                Open(0x30);
                Number();
            }
            var key = new RSAParameters { Modulus = Number(), Exponent = Number() };
            var half = key.Modulus.Length / 2;
            key.D = Number(key.Modulus.Length);
            key.P = Number(half);
            key.Q = Number(half);
            key.DP = Number(half);
            key.DQ = Number(half);
            key.InverseQ = Number(half);
            return key;
        }

        // ------------------------------------------------------------------ recognizing the device on the network

        /// <summary>
        /// Whether this mDNS answer comes from a device that is paired with this PC. Since iOS 26.4 it announces itself under a
        /// random address, with one tag for every computer it is paired with; before that, under its real Wi-Fi address.
        /// Only a hint where to connect: anybody can send such an answer. <see cref="DeviceKey"/> is the proof.
        /// </summary>
        public bool Matches(byte[] answer)
        {
            var text = Latin1.GetString(answer);
            var identifier = Values(text, "identifier").FirstOrDefault();
            var tags = Values(text, "authTag").ToList();
            return identifier != null && tags.Count > 0
                ? tags.Contains(Tag(HostId, identifier))
                : !string.IsNullOrEmpty(WifiMac) && text.IndexOf(WifiMac + "@", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        /// <summary>The values of "name=value" and "name#1=value" in a TXT record, where every text starts with its length.</summary>
        private static IEnumerable<string> Values(string packet, string name)
        {
            foreach (Match m in Regex.Matches(packet, name + @"(#\d+)?="))
            {
                var length = m.Index > 0 ? packet[m.Index - 1] - m.Length : -1;
                if (length > 0 && m.Index + m.Length + length <= packet.Length) yield return packet.Substring(m.Index + m.Length, length);
            }
        }

        /// <summary>First 8 bytes of HMAC-SHA256(HKDF-SHA512(HostID), identifier), Base64.</summary>
        internal static string Tag(string hostId, string identifier)
        {
            byte[] secret, key;
            using (var extract = new HMACSHA512(new byte[64])) secret = extract.ComputeHash(Encoding.UTF8.GetBytes(hostId));
            using (var expand = new HMACSHA512(secret)) key = expand.ComputeHash(new byte[] { 1 }).Take(32).ToArray();
            using (var mac = new HMACSHA256(key)) return Convert.ToBase64String(mac.ComputeHash(Encoding.UTF8.GetBytes(identifier)), 0, 8);
        }

        public void Dispose() => _host?.Dispose();
    }

    /// <summary>
    /// The few things the app says to a device itself, over the protocol the libimobiledevice tools use: read and change the
    /// Wi-Fi setting, and keep the connection alive. Blocks, so it runs on a background thread.
    /// </summary>
    public sealed class Lockdown : IDisposable
    {
        public const string WifiDomain = "com.apple.mobile.wireless_lockdown", WifiKey = "EnableWifiConnections";
        private const int MaxMessage = 4 * 1024 * 1024;

        private readonly TcpClient _client;
        private Stream _stream;

        private Lockdown(TcpClient client, int timeoutMs)
        {
            _client = client;
            _stream = client.GetStream();
            _stream.ReadTimeout = _stream.WriteTimeout = timeoutMs;
        }

        public int ReadTimeout { set => _stream.ReadTimeout = value; }

        /// <summary>Opens a session on a connection to the device's lockdown port. Takes over the client.</summary>
        public static Lockdown Open(TcpClient client, PairRecord pair, int timeoutMs = 10000)
        {
            var l = new Lockdown(client, timeoutMs);
            try
            {
                var answer = l.Ask("StartSession", ("HostID", pair.HostId), ("SystemBUID", pair.SystemBuid));
                if (answer.Bool("EnableSessionSSL") == true) l.Secure(pair);
                return l;
            }
            catch
            {
                l.Dispose();
                throw;
            }
        }

        /// <summary>Starts a service and returns the port it waits on.</summary>
        public int StartService(string name)
        {
            var answer = Ask("StartService", ("Service", name));
            if (answer.Bool("EnableServiceSSL") != true) throw new IOException(name + " isn't encrypted."); // it always is over the network
            return (int)answer.Long("Port");
        }

        /// <summary>A connection to a service that was just started.</summary>
        public static Lockdown Service(TcpClient client, PairRecord pair, int timeoutMs = 10000)
        {
            var l = new Lockdown(client, timeoutMs);
            try
            {
                l.Secure(pair);
                return l;
            }
            catch
            {
                l.Dispose();
                throw;
            }
        }

        public bool GetFlag(string domain, string key) => Ask("GetValue", ("Domain", domain), ("Key", key)).Bool("Value") == true;

        public void SetFlag(string domain, string key, bool value) => Ask("SetValue", ("Domain", domain), ("Key", key), ("Value", value));

        private Dictionary<string, object> Ask(string request, params (string Key, object Value)[] arguments)
        {
            Send(new[] { ("Label", (object)"IpaToolGui"), ("Request", request) }.Concat(arguments).ToArray());
            var answer = Receive();
            // A key without a value is an ordinary answer: the setting was never touched.
            if (answer.Str("Error") is string error && !(request == "GetValue" && error == "MissingValue")) throw new IOException(request + ": " + error);
            return answer;
        }

        public void Send(params (string Key, object Value)[] message)
        {
            var body = Encoding.UTF8.GetBytes(Plist.Write(message));
            var head = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(body.Length));
            _stream.Write(head.Concat(body).ToArray(), 0, body.Length + 4);
            _stream.Flush();
        }

        public Dictionary<string, object> Receive()
        {
            var length = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(4), 0));
            if (length < 0 || length > MaxMessage) throw new IOException("Unexpected message of " + length + " bytes.");
            return Plist.ParseDictionary(Encoding.UTF8.GetString(Read(length)));
        }

        private byte[] Read(int count)
        {
            var buffer = new byte[count];
            for (int read = 0; read < count;)
            {
                var n = _stream.Read(buffer, read, count - read);
                if (n == 0) throw new EndOfStreamException("The device closed the connection.");
                read += n;
            }
            return buffer;
        }

        private void Secure(PairRecord pair)
        {
            var tls = new SslStream(_stream, false,
                (sender, certificate, chain, errors) => certificate != null && certificate.GetPublicKey().SequenceEqual(pair.DeviceKey),
                (sender, host, local, remote, issuers) => pair.Host);
            var timeout = _stream.ReadTimeout;
            _stream = tls;
            tls.AuthenticateAsClient("", new X509CertificateCollection { pair.Host }, SslProtocols.Tls12, false);
            _stream.ReadTimeout = _stream.WriteTimeout = timeout;
        }

        /// <summary>Also ends a call that is waiting on another thread.</summary>
        public void Dispose() => _client.Close();
    }
}
