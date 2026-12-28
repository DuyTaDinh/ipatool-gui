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
        /// <summary>When the app last used it, over the cable or Wi-Fi (UTC).</summary>
        public DateTime? LastSeen { get; set; }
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
    /// Finds one device on the network, and keeps the connection alive as long as it is used. A device closes everything
    /// this PC has open on it when nobody answers its heartbeat, about 10 seconds after the last answer. So there is one
    /// heartbeat for all installations, and never one per installation.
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

        private readonly string _udid;
        private readonly DeviceMux _mux = new DeviceMux();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly ManualResetEvent _ended = new ManualResetEvent(false);
        private readonly object _lock = new object();
        private IPAddress _address;
        private UsbDevice _device;
        private CancellationTokenSource _lost = new CancellationTokenSource();
        private Lockdown _heartbeat;
        private string _lastReason;
        private int _connections;
        private volatile bool _searching, _closed;
        private readonly Thread _thread;

        /// <param name="address">Where the device was last, or null.</param>
        public WifiLink(string udid, string address = null)
        {
            _udid = udid;
            IPAddress.TryParse(address ?? "", out _address);
            _thread = new Thread(Run) { IsBackground = true, Name = "Wi-Fi" };
            _thread.Start();
        }

        /// <summary>Raised on a background thread when the device was found or lost.</summary>
        public event Action Changed;
        /// <summary>Raised on a background thread: why the device isn't connected any more, or couldn't be. Not repeated.</summary>
        public event Action<string> Failed;

        /// <summary>The device while it is connected over Wi-Fi, or null.</summary>
        public UsbDevice Device { get { lock (_lock) return _device; } }

        public string Address { get { lock (_lock) return _address?.ToString(); } }

        private DateTime? _nextTry;
        /// <summary>When it looks again while it searches without a connection (UTC); null while it looks, is connected or doesn't search.</summary>
        public DateTime? NextTry { get { lock (_lock) return _searching && _device == null ? _nextTry : null; } }

        /// <summary>
        /// The last look reached the device, which wouldn't connect: it is locked, or no longer trusts this PC. Otherwise it
        /// wasn't found, or didn't answer.
        /// </summary>
        public bool Refused { get; private set; }

        /// <summary>Whether to look for the device while it isn't connected. An existing connection stays: an installation may be using it.</summary>
        public void Search(bool on)
        {
            if (_searching == on) return;
            _searching = on;
            if (on) _wake.Set();
        }

        /// <summary>Looks at once instead of after the pause.</summary>
        public void Hurry() => _wake.Set();

        /// <summary>The device doesn't answer any more. The heartbeat itself would only notice after half a minute.</summary>
        public void Drop()
        {
            lock (_lock)
            {
                _device = null;
                _heartbeat?.Dispose();
            }
        }

        /// <summary>Null when the tools have to ask Apple's service: the cable is in, or the device isn't on Wi-Fi either.</summary>
        public async Task<WifiRoute> RouteAsync()
        {
            if (Device == null) return null;
            var listed = await Usbmux.ListAsync().ConfigureAwait(false);
            if (listed?.Any(d => d.IsUsb && d.Udid == _udid) == true) return null;
            lock (_lock) return _device == null ? null : new WifiRoute { Address = _mux.Address, Lost = _lost.Token, Sent = () => _mux.Sent };
        }

        // ------------------------------------------------------------------ the thread

        private void Run()
        {
            var pause = 0;
            while (!_closed)
            {
                lock (_lock) _nextTry = DateTime.UtcNow.AddSeconds(pause);
                if (_wake.WaitOne(_searching ? pause * 1000 : Timeout.Infinite)) pause = 0;
                if (_closed) return;
                if (!_searching) continue;
                lock (_lock) _nextTry = null;

                var linked = false;
                try { linked = TryLink(); }
                catch (Exception ex) { Report(ex.ToString()); } // not foreseen, and nobody else would catch it here
                pause = linked ? 0 : Math.Min(Math.Max(pause * 2, 3), 30);
                if (linked) _ended.WaitOne(RestAfterLoss); // nobody can hurry this
            }
        }

        /// <summary>True when the device was found, after the connection has ended again.</summary>
        private bool TryLink()
        {
            using (var pair = Usbmux.ReadPairRecordAsync(_udid).GetAwaiter().GetResult())
            {
                _refusedNow = false;
                if (pair == null) return false; // Apple's service isn't running, or the device was never trusted on this PC

                var tried = new List<IPAddress>();
                foreach (var address in Find(pair))
                {
                    tried.Add(address);
                    if (TryLink(pair, address)) return true;
                }
                // Not first: somebody else's device can have this address by now.
                IPAddress last;
                lock (_lock) last = _address;
                var linked = last != null && !tried.Contains(last) && TryLink(pair, last);
                Refused = !linked && _refusedNow;
                return linked;
            }
        }

        private bool _refusedNow;

        /// <summary>It answered, so it is there, but wouldn't let this PC in: another key, a locked device, a pairing it no longer has.</summary>
        internal static bool IsRefusal(Exception ex) =>
            ex is AuthenticationException || ex is CryptographicException || ex is Win32Exception ||
            (ex is IOException && new[] { "InvalidHostID", "PasswordProtected", "UserDenied", "Pairing" }.Any(ex.Message.Contains));

        private void Report(string reason)
        {
            if (_closed || reason == _lastReason) return;
            _lastReason = reason;
            Failed?.Invoke(reason);
        }

        private bool TryLink(PairRecord pair, IPAddress address)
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
                        if (_closed || !_searching) return false;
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
                        Refused = false;
                        Connected(address);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException ||
                                       ex is AuthenticationException || ex is Win32Exception || ex is CryptographicException)
            {
                reason = ex.Message;
                if (IsRefusal(ex)) _refusedNow = true;
            }
            finally
            {
                lock (_lock) _heartbeat = null;
                if (linked) Disconnected();
                if (reason != null) Report(reason);
            }
            return linked;
        }

        private void Connected(IPAddress address)
        {
            _lastReason = null;
            _mux.SetDevice(_udid, address);
            lock (_lock)
            {
                _address = address;
                _lost = new CancellationTokenSource();
                _device = new UsbDevice { Udid = _udid, IsUsb = false, Number = -++_connections }; // never the number of a cable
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
        private TcpClient Dial(IPAddress address, int port)
        {
            var client = new TcpClient { NoDelay = true };
            var dial = client.BeginConnect(address, port, null, null);
            if (WaitHandle.WaitAny(new[] { dial.AsyncWaitHandle, _ended }, 3000) == 0 && client.Connected)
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
            _ended.Set();
            _mux.Dispose();
            _thread.Join(1000); // it takes the key out of Windows' key store, also when the app is about to end
        }
    }
}
