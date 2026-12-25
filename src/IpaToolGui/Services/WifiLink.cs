using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace IpaToolGui.Services
{
    /// <summary>A device the user wants to use over Wi-Fi too (settings.json).</summary>
    public sealed class WifiDevice
    {
        public string Udid { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        /// <summary>Where it was last, for networks that don't pass the search on.</summary>
        public string Address { get; set; }
    }

    /// <summary>How the iPhone tools reach a device that is on Wi-Fi.</summary>
    public sealed class WifiRoute
    {
        /// <summary>For the environment variable USBMUXD_SOCKET_ADDRESS.</summary>
        public string Address { get; internal set; }
        /// <summary>Cancelled when the connection to the device is lost.</summary>
        public CancellationToken Lost { get; internal set; }
        /// <summary>Bytes sent to the device so far: the only sign of progress while a file is being copied.</summary>
        public Func<long> Sent { get; internal set; }
    }

    /// <summary>
    /// Finds a device on the network, and keeps the connection alive as long as the app runs. A device closes everything
    /// this PC has open on it when nobody answers its heartbeat, about 10 seconds after the last answer. So there is one
    /// heartbeat per device, for all installations, and never one per installation.
    /// </summary>
    public sealed class WifiLink : IDisposable
    {
        private const int DefaultPort = 62078;
        /// <summary>Tests put a stand-in here.</summary>
        internal static int LockdownPort { get; set; } = DefaultPort;
        internal static Func<PairRecord, IEnumerable<IPAddress>> Find { get; set; } = Discover;
        /// <summary>
        /// After a lost connection the device closes what was open from this PC. A new connection in that time could be hit too.
        /// </summary>
        internal static TimeSpan RestAfterLoss { get; set; } = TimeSpan.FromSeconds(15);

        private readonly DeviceMux _mux = new DeviceMux();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _lock = new object();
        private readonly Dictionary<string, IPAddress> _addresses = new Dictionary<string, IPAddress>();
        private string[] _wanted = new string[0];
        private UsbDevice _device;
        private CancellationTokenSource _lost = new CancellationTokenSource();
        private Lockdown _heartbeat;
        private string _lastReason;
        private int _connections;
        private volatile bool _closed;

        public WifiLink()
        {
            new Thread(Run) { IsBackground = true, Name = "Wi-Fi" }.Start();
        }

        /// <summary>Raised on a background thread when a device was found or lost.</summary>
        public event Action Changed;
        /// <summary>Raised on a background thread: why a device isn't connected any more, or couldn't be. Not repeated.</summary>
        public event Action<string> Failed;

        /// <summary>The device that is connected over Wi-Fi now, or null.</summary>
        public UsbDevice Device { get { lock (_lock) return _device; } }

        public string AddressOf(string udid) { lock (_lock) return _addresses.TryGetValue(udid, out var a) ? a.ToString() : null; }

        /// <summary>The devices to look for. One that is connected stays, also when it is on a cable meanwhile and isn't looked for.</summary>
        public void Search(IEnumerable<WifiDevice> devices)
        {
            lock (_lock)
            {
                var list = devices.ToList();
                foreach (var d in list)
                    if (!_addresses.ContainsKey(d.Udid) && IPAddress.TryParse(d.Address ?? "", out var address)) _addresses[d.Udid] = address;
                var udids = list.Select(d => d.Udid).ToArray();
                if (udids.All(_wanted.Contains)) { _wanted = udids; return; }
                _wanted = udids;
            }
            _wake.Set(); // somebody new to look for: a cable was unplugged, or Wi-Fi was turned on
        }

        /// <summary>Looks at once instead of after the pause.</summary>
        public void Hurry() => _wake.Set();

        /// <summary>The user doesn't want to use it over Wi-Fi any more.</summary>
        public void Forget(string udid)
        {
            lock (_lock)
            {
                _wanted = _wanted.Where(u => u != udid).ToArray();
                _addresses.Remove(udid);
                if (_device?.Udid == udid) _heartbeat?.Dispose();
            }
        }

        /// <summary>Null when the tools have to ask Apple's service: the cable is in, or the device isn't on Wi-Fi either.</summary>
        public async Task<WifiRoute> RouteAsync(string udid)
        {
            if (Device?.Udid != udid) return null;
            var listed = await Usbmux.ListAsync().ConfigureAwait(false);
            if (listed?.Any(d => d.IsUsb && d.Udid == udid) == true) return null;
            lock (_lock) return _device?.Udid == udid ? new WifiRoute { Address = _mux.Address, Lost = _lost.Token, Sent = () => _mux.Sent } : null;
        }

        // ------------------------------------------------------------------ the thread

        private void Run()
        {
            var pause = 0;
            while (!_closed)
            {
                string[] wanted;
                lock (_lock) wanted = _wanted;
                if (wanted.Length == 0 || pause > 0)
                {
                    if (_wake.WaitOne(wanted.Length == 0 ? Timeout.Infinite : pause * 1000)) pause = 0;
                    if (_closed) return;
                    lock (_lock) wanted = _wanted;
                }

                var linked = false;
                foreach (var udid in wanted)
                {
                    if (_closed) return;
                    try { linked = TryLink(udid); }
                    catch (Exception ex) { Report(ex.ToString()); } // not foreseen, and nobody else would catch it here
                    if (linked) break;
                }
                if (linked && !_closed) Thread.Sleep(RestAfterLoss);
                pause = linked ? 1 : Math.Min(Math.Max(pause * 2, 3), 30);
            }
        }

        /// <summary>True when the device was found, after the connection has ended again.</summary>
        private bool TryLink(string udid)
        {
            using (var pair = Usbmux.ReadPairRecordAsync(udid).GetAwaiter().GetResult())
            {
                if (pair == null) return false; // Apple's service isn't running, or the device was never trusted on this PC

                var tried = new List<IPAddress>();
                foreach (var address in Find(pair))
                {
                    tried.Add(address);
                    if (TryLink(udid, pair, address)) return true;
                }
                // Not first: somebody else's device can have this address by now.
                IPAddress last;
                lock (_lock) _addresses.TryGetValue(udid, out last);
                return last != null && !tried.Contains(last) && TryLink(udid, pair, last);
            }
        }

        private void Report(string reason)
        {
            if (_closed || reason == _lastReason) return;
            _lastReason = reason;
            Failed?.Invoke(reason);
        }

        private bool TryLink(string udid, PairRecord pair, IPAddress address)
        {
            var linked = false;
            string reason = null;
            try
            {
                int port;
                using (var lockdown = Lockdown.Open(Dial(address, LockdownPort), pair)) port = lockdown.StartService("com.apple.mobile.heartbeat");
                using (var heartbeat = Lockdown.Service(Dial(address, port), pair))
                {
                    lock (_lock)
                    {
                        if (_closed || !_wanted.Contains(udid)) return false;
                        _heartbeat = heartbeat;
                    }
                    while (true)
                    {
                        var message = heartbeat.Receive();
                        if (message.Str("Command") != "Marco") continue; // "SleepyTime" and the like need no answer
                        heartbeat.Send(("Command", "Polo"));
                        heartbeat.ReadTimeout = 3000 * (int)Math.Max(5, Math.Min(60, message.Long("Interval")));
                        if (linked) continue;
                        linked = true; // only now: before the first answer the device closes other services at once
                        Connected(udid, address);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException ||
                                       ex is AuthenticationException || ex is Win32Exception || ex is CryptographicException)
            {
                reason = ex.Message;
            }
            finally
            {
                lock (_lock) _heartbeat = null;
                if (linked) Disconnected();
                Report(reason);
            }
            return linked;
        }

        private void Connected(string udid, IPAddress address)
        {
            _lastReason = null;
            _mux.SetDevice(udid, address);
            lock (_lock)
            {
                _addresses[udid] = address;
                _lost = new CancellationTokenSource();
                _device = new UsbDevice { Udid = udid, IsUsb = false, Number = -++_connections }; // never the number of a cable
            }
            Changed?.Invoke();
        }

        private void Disconnected()
        {
            CancellationTokenSource lost;
            lock (_lock)
            {
                _device = null;
                lost = _lost;
            }
            _mux.Clear();
            lost.Cancel();
            if (!_closed) Changed?.Invoke();
        }

        private static TcpClient Dial(IPAddress address, int port)
        {
            var client = new TcpClient { NoDelay = true };
            var dial = client.BeginConnect(address, port, null, null);
            if (dial.AsyncWaitHandle.WaitOne(3000) && client.Connected)
            {
                client.EndConnect(dial);
                return client;
            }
            client.Close();
            throw new SocketException((int)SocketError.TimedOut);
        }

        // ------------------------------------------------------------------ discovery

        /// <summary>
        /// Asks the network which devices accept connections from their computers (mDNS), and returns the addresses of those
        /// that say they are paired with this PC. Others are never contacted. The answers come back to the port that asked,
        /// which Windows' firewall allows without a rule.
        /// </summary>
        internal static IEnumerable<IPAddress> Discover(PairRecord pair)
        {
            var own = NetworkInterface.GetAllNetworkInterfaces()
                .Where(i => i.OperationalStatus == OperationalStatus.Up && i.SupportsMulticast && i.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(i => i.GetIPProperties().UnicastAddresses).Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
            var sockets = new List<UdpClient>();
            var found = new List<IPAddress>();
            try
            {
                var question = Question("_apple-mobdev2", "_tcp", "local");
                foreach (var address in own)
                {
                    var udp = new UdpClient(AddressFamily.InterNetwork);
                    sockets.Add(udp);
                    try
                    {
                        udp.Client.Bind(new IPEndPoint(address, 0));
                        udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, address.GetAddressBytes());
                        udp.Send(question, question.Length, new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353));
                    }
                    catch (SocketException) { /* an adapter without a network */ }
                }
                for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < 1500; Thread.Sleep(20))
                {
                    foreach (var from in sockets.SelectMany(s => Answers(s, pair)).Where(a => !own.Contains(a) && !found.Contains(a)).ToList())
                    {
                        found.Add(from);
                        yield return from; // tried at once; the search only goes on when that wasn't it
                    }
                }
            }
            finally
            {
                foreach (var udp in sockets) udp.Close();
            }
        }

        private static List<IPAddress> Answers(UdpClient udp, PairRecord pair)
        {
            var matching = new List<IPAddress>();
            try
            {
                while (udp.Available > 0)
                {
                    IPEndPoint from = null;
                    if (pair.Matches(udp.Receive(ref from))) matching.Add(from.Address);
                }
            }
            catch (SocketException) { /* "unreachable" from somebody else */ }
            return matching;
        }

        /// <summary>One question for the PTR records of a service, with the bit that asks for a direct answer.</summary>
        private static byte[] Question(params string[] name) =>
            new byte[] { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 }
                .Concat(name.SelectMany(part => new[] { (byte)part.Length }.Concat(Encoding.ASCII.GetBytes(part))))
                .Concat(new byte[] { 0, 0, 12, 0x80, 1 }).ToArray();

        // ------------------------------------------------------------------ turning it on

        /// <summary>
        /// Allows connections over Wi-Fi on a device that is on a cable: what "Show this iPhone when on Wi-Fi" in Apple Devices
        /// is meant to do. Returns null when it is on, otherwise the reason.
        /// </summary>
        public static Task<string> EnableAsync(UsbDevice device) => Task.Run(async () =>
        {
            try
            {
                using (var pair = await Usbmux.ReadPairRecordAsync(device.Udid).ConfigureAwait(false))
                {
                    if (pair == null) return "no pair record";
                    using (var lockdown = Lockdown.Open(await Usbmux.ConnectAsync(device.Number, DefaultPort).ConfigureAwait(false), pair))
                    {
                        if (lockdown.GetFlag(Lockdown.WifiDomain, Lockdown.WifiKey)) return null;
                        lockdown.SetFlag(Lockdown.WifiDomain, Lockdown.WifiKey, true);
                        return lockdown.GetFlag(Lockdown.WifiDomain, Lockdown.WifiKey) ? null : "the device kept it off";
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException ||
                                       ex is AuthenticationException || ex is Win32Exception || ex is CryptographicException)
            {
                return ex.Message;
            }
        });

        public void Dispose()
        {
            _closed = true;
            lock (_lock) _heartbeat?.Dispose();
            _wake.Set();
            _mux.Dispose();
        }
    }
}
