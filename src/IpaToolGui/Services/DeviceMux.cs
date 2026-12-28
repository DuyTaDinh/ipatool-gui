using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Lets the iPhone tools reach a device over Wi-Fi. They only talk to Apple's service (usbmux), which on Windows loses
    /// a device as soon as the cable is out. So for a device on Wi-Fi they are pointed at this one instead: it speaks the
    /// same protocol on localhost, says that the device is on a cable, and passes every connection on to its network
    /// address. What goes through is encrypted between the tool and the device.
    /// </summary>
    public sealed class DeviceMux : IDisposable
    {
        /// <summary>The last one is how the tools number "timed out".</summary>
        private const int Ok = 0, BadCommand = 1, BadDevice = 2, Refused = 3, TimedOut = 138;
        /// <summary>The tools wait 5 seconds for an answer, so it has to come before that.</summary>
        internal TimeSpan DialTimeout { get; set; } = TimeSpan.FromSeconds(4);
        /// <summary>How long a tool may keep a connection that the device has closed. See <see cref="PumpAsync"/>.</summary>
        internal TimeSpan StuckAfter { get; set; } = TimeSpan.FromSeconds(5);

        private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly object _lock = new object();
        private readonly HashSet<TcpClient> _clients = new HashSet<TcpClient>();
        /// <summary>Clients that wait to hear that a device was unplugged.</summary>
        private readonly HashSet<TcpClient> _watchers = new HashSet<TcpClient>();
        private string _udid;
        private IPAddress _address;
        private int _number = 1000;
        private long _sent;
        private volatile bool _closed;

        public DeviceMux()
        {
            _listener.Start();
            _ = AcceptAsync();
        }

        /// <summary>For the environment variable USBMUXD_SOCKET_ADDRESS.</summary>
        public string Address => "127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port;

        /// <summary>Bytes passed on to devices so far: the only sign of progress while a file is being copied.</summary>
        public long Sent => Interlocked.Read(ref _sent);

        public void SetDevice(string udid, IPAddress address)
        {
            lock (_lock)
            {
                _udid = udid;
                _address = address;
                _number++;
            }
        }

        /// <summary>The device is gone. Ends every connection, or the tools would wait for it forever.</summary>
        public void Clear()
        {
            lock (_lock)
            {
                _udid = null;
                _address = null;
                foreach (var c in _clients) c.Close();
            }
        }

        private async Task AcceptAsync()
        {
            while (!_closed)
            {
                try { _ = ServeAsync(await _listener.AcceptTcpClientAsync().ConfigureAwait(false)); }
                catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException)
                {
                    if (_closed) return;
                }
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            lock (_lock) _clients.Add(client);
            try
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                while (true)
                {
                    var (tag, xml) = await Usbmux.ReadPacketAsync(stream).ConfigureAwait(false);
                    var message = Plist.ParseDictionary(xml);
                    Task Answer(string plist) => Usbmux.WritePacketAsync(stream, tag, plist);
                    Task Result(int number) => Answer(Plist.Write(("MessageType", "Result"), ("Number", number)));

                    switch (message.Str("MessageType"))
                    {
                        case "ListDevices":
                            await Answer("<plist version=\"1.0\"><dict><key>DeviceList</key><array>" + Attached() + "</array></dict></plist>").ConfigureAwait(false);
                            break;

                        case "Listen":
                            await Result(Ok).ConfigureAwait(false);
                            if (Attached() is string device && device.Length > 0) await Usbmux.WritePacketAsync(stream, 0, "<plist version=\"1.0\">" + device + "</plist>").ConfigureAwait(false);
                            lock (_lock) _watchers.Add(client); // stays open: the end of this connection means "unplugged"
                            break;

                        // The pair record stays with Apple's service, and so does everything that would change one.
                        case "ReadPairRecord":
                        case "ReadBUID":
                            string answer = null;
                            try { answer = await Usbmux.ExchangeAsync(xml, timeoutMs: 4500).ConfigureAwait(false); }
                            catch (Exception ex) when (IsGone(ex)) { /* Apple's service is busy or has ended */ }
                            // Without an answer the tools would take the record for lost, and ask the device to pair again.
                            await (answer != null ? Answer(answer) : Result(TimedOut)).ConfigureAwait(false);
                            break;

                        case "Connect":
                            using (var target = await DialAsync(message).ConfigureAwait(false))
                            {
                                var connected = target?.Client?.Connected == true; // no socket at all after a timeout
                                await Result(target == null ? BadDevice : connected ? Ok : Refused).ConfigureAwait(false);
                                if (!connected) break;
                                await PumpAsync(client, target).ConfigureAwait(false);
                                return;
                            }

                        default:
                            await Result(BadCommand).ConfigureAwait(false);
                            break;
                    }
                }
            }
            catch (Exception ex) when (IsGone(ex)) { /* the tool has ended, or the device is gone */ }
            finally
            {
                lock (_lock)
                {
                    _clients.Remove(client);
                    _watchers.Remove(client);
                }
                client.Close();
            }
        }

        /// <summary>The device as Apple's service would describe one on a cable; empty when there is none.</summary>
        private string Attached()
        {
            lock (_lock)
                return _udid == null ? "" :
                    "<dict><key>DeviceID</key><integer>" + _number + "</integer><key>MessageType</key><string>Attached</string><key>Properties</key><dict>" +
                    "<key>ConnectionType</key><string>USB</string><key>DeviceID</key><integer>" + _number + "</integer><key>LocationID</key><integer>0</integer>" +
                    "<key>ProductID</key><integer>0</integer><key>SerialNumber</key><string>" + _udid + "</string></dict></dict>";
        }

        /// <summary>Null for a device that isn't this one; not connected when it doesn't answer.</summary>
        private async Task<TcpClient> DialAsync(Dictionary<string, object> message)
        {
            IPAddress address;
            lock (_lock) address = message.Long("DeviceID") == _number ? _address : null;
            if (address == null) return null;

            var target = new TcpClient { NoDelay = true };
            // The tool sends 1 MiB at a time, gives up when it can't within 10 seconds, but waits 30 for the answer. With
            // room for two, a network that stops for a moment is a wait for an answer.
            target.SendBufferSize = 2 * 1024 * 1024;
            KeepAlive(target);
            var port = (ushort)IPAddress.NetworkToHostOrder((short)message.Long("PortNumber")); // in network byte order
            var dial = target.ConnectAsync(address, port);
            if (await Task.WhenAny(dial, Task.Delay(DialTimeout)).ConfigureAwait(false) != dial) target.Close();
            _ = dial.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            return target;
        }

        /// <summary>Notices a device that is gone without a word after half a minute; Windows would take two hours.</summary>
        private static void KeepAlive(TcpClient client)
        {
            var values = new byte[12];
            BitConverter.GetBytes(1).CopyTo(values, 0);
            BitConverter.GetBytes(15000).CopyTo(values, 4); // first question after this much silence
            BitConverter.GetBytes(3000).CopyTo(values, 8); // then this often, 10 times
            client.Client.IOControl(IOControlCode.KeepAliveValues, values, null);
        }

        private async Task PumpAsync(TcpClient tool, TcpClient device)
        {
            var up = CopyAsync(tool, device, n => Interlocked.Add(ref _sent, n));
            var down = CopyAsync(device, tool, null);
            if (await Task.WhenAny(up, down).ConfigureAwait(false) == up && await up.ConfigureAwait(false))
            {
                await Task.WhenAny(down, Task.Delay(2000)).ConfigureAwait(false); // the device's last words
                return;
            }

            // The device has closed it. ideviceinstaller doesn't notice that when it waits for the result of an installation,
            // and would wait forever. It does listen for "unplugged", so that is what it gets, as often as it takes: it only
            // starts to listen after the copy.
            var ended = EndAsync(tool, up);
            while (await Task.WhenAny(ended, Task.Delay(StuckAfter)).ConfigureAwait(false) != ended)
                lock (_lock) foreach (var w in _watchers) w.Close();
        }

        /// <summary>Ends when the tool closes its side. What it still sends has nowhere to go.</summary>
        private static async Task EndAsync(TcpClient tool, Task up)
        {
            await up.ConfigureAwait(false);
            var buffer = new byte[64 * 1024];
            try
            {
                var source = tool.GetStream();
                while (await source.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false) > 0) { }
            }
            catch (Exception ex) when (IsGone(ex)) { /* the same thing */ }
        }

        /// <summary>Copies until one side ends, and passes the end on. True when it was the one that sends.</summary>
        private static async Task<bool> CopyAsync(TcpClient from, TcpClient to, Action<int> copied)
        {
            var buffer = new byte[64 * 1024];
            var taken = true;
            try
            {
                var source = from.GetStream();
                var target = to.GetStream();
                for (int n; (n = await source.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0;)
                {
                    taken = false;
                    await target.WriteAsync(buffer, 0, n).ConfigureAwait(false);
                    taken = true;
                    copied?.Invoke(n);
                }
            }
            catch (Exception ex) when (IsGone(ex)) { /* one of them */ }
            try { to.Client?.Shutdown(SocketShutdown.Send); }
            catch (Exception ex) when (IsGone(ex)) { /* it knows */ }
            return taken;
        }

        private static bool IsGone(Exception ex) => ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException;
        public void Dispose()
        {
            _closed = true;
            _listener.Stop();
            Clear();
        }
    }
}
