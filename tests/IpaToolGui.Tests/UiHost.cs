using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    /// <summary>Plays Apple's driver: phones can be plugged in, pulled out and swapped while the app runs.</summary>
    internal sealed class FakeDriver
    {
        private readonly TcpListener _server = new TcpListener(IPAddress.Loopback, 0);
        private volatile string[] _phones = new string[0];
        /// <summary>The iPhone tools only find these, too.</summary>
        public string[] Phones
        {
            get => _phones;
            set
            {
                _phones = value;
                for (int i = 0; ; i++)
                {
                    try { File.WriteAllLines(Path.Combine(UiHost.Data, "on-cable.txt"), value); return; }
                    catch (IOException) when (i < 50) { Thread.Sleep(10); } // a tool is reading it
                }
            }
        }
        /// <summary>Apple's service gives every connection a new number, so this changes when a cable is unplugged for a moment.</summary>
        public volatile int Connection = 1;
        /// <summary>Pair records by UDID, for phones that can be used over Wi-Fi.</summary>
        public readonly ConcurrentDictionary<string, string> Records = new ConcurrentDictionary<string, string>();
        /// <summary>Where connections to phones on the cable lead, by UDID.</summary>
        public readonly ConcurrentDictionary<string, IPEndPoint> Addresses = new ConcurrentDictionary<string, IPEndPoint>();
        /// <summary>It lists the phones, but doesn't answer anything else any more.</summary>
        public volatile bool Hangs;

        public int Port => ((IPEndPoint)_server.LocalEndpoint).Port;

        public FakeDriver()
        {
            _server.Start();
            new Thread(Serve) { IsBackground = true }.Start();
        }

        private void Serve()
        {
            while (true)
            {
                var c = _server.AcceptTcpClient();
                new Thread(() =>
                {
                    using (c)
                    {
                        try { Answer(c); }
                        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException) { /* client went away */ }
                    }
                }) { IsBackground = true }.Start();
            }
        }

        private void Answer(TcpClient c)
        {
            var s = c.GetStream();
            var request = Plist.ParseDictionary(Usbmux.ReadPacketAsync(s).Result.Plist);
            void Reply(string body) => Usbmux.WritePacketAsync(s, 1, "<plist version=\"1.0\"><dict>" + body + "</dict></plist>").Wait();
            void Result(int number) => Reply("<key>MessageType</key><string>Result</string><key>Number</key><integer>" + number + "</integer>");

            if (Hangs && request.Str("MessageType") != "ListDevices") Thread.Sleep(7000);
            switch (request.Str("MessageType"))
            {
                case "ReadPairRecord":
                    if (Records.TryGetValue(request.Str("PairRecordID"), out var record)) Reply("<key>PairRecordData</key><data>" + Convert.ToBase64String(Encoding.UTF8.GetBytes(record)) + "</data>");
                    else Result(2);
                    break;
                case "Connect":
                    var plugged = Phones;
                    var number = (int)request.Long("DeviceID") / 1000;
                    if (number >= plugged.Length || !Addresses.TryGetValue(plugged[number], out var address))
                    {
                        Result(2);
                        break;
                    }
                    using (var phone = new TcpClient())
                    {
                        if (IPAddress.NetworkToHostOrder((short)request.Long("PortNumber")) != unchecked((short)62078)) throw new IOException("not the lockdown port");
                        phone.Connect(address);
                        Result(0);
                        var there = s.CopyToAsync(phone.GetStream());
                        var back = phone.GetStream().CopyToAsync(s);
                        System.Threading.Tasks.Task.WaitAny(there, back); // one side has ended, so the connection is over
                        foreach (var t in new[] { there, back }) t.ContinueWith(x => x.Exception);
                    }
                    break;
                default:
                    Reply("<key>DeviceList</key><array>" + string.Concat(Phones.Select((p, i) =>
                        "<dict><key>Properties</key><dict><key>ConnectionType</key><string>USB</string><key>DeviceID</key><integer>" + (i * 1000 + Connection % 1000) + "</integer><key>SerialNumber</key><string>" + p + "</string></dict></dict>")) + "</array>");
                    break;
            }
        }
    }

    /// <summary>
    /// Runs the real main window off screen, on its own UI thread, with stand-ins for ipatool, the iPhone tools and
    /// Apple's driver. Everything it writes goes to a temporary folder.
    /// </summary>
    [TestClass]
    public static class UiHost
    {
        public static string Data { get; private set; }
        public static string InstallLog => Path.Combine(Data, "installs.log");
        /// <summary>Which folder every ipatool command used: "home" for ipatool's own one.</summary>
        public static string CommandLog => Path.Combine(Data, "commands.log");
        /// <summary>Stands for the user's home folder, so that no test comes near the real session.</summary>
        public static string Home => Path.Combine(Data, "home");
        public static string DefaultSession => Path.Combine(Home, ".ipatool", "account");
        /// <summary>Not ASCII on purpose: the iPhone tools can't open such a path directly.</summary>
        public static string Downloads => Path.Combine(Data, "Tải về");
        internal static FakeDriver Driver { get; private set; }
        /// <summary>What the window asked, and the answer it gets.</summary>
        public static readonly List<string> Questions = new List<string>();
        public static bool Answer { get; set; } = true;
        /// <summary>Something that happens while the window waits for an answer.</summary>
        public static Action WhileAsking { get; set; }
        /// <summary>What the window would have opened and copied.</summary>
        public static readonly List<string> Launched = new List<string>(), Copied = new List<string>();
        internal static MainWindow Window { get; private set; }
        private static Dispatcher _dispatcher;
        private static Thread _thread;
        private static readonly List<Exception> Crashes = new List<Exception>();

        /// <summary>The app reads its folder once, so it has to be set before any test touches it.</summary>
        [AssemblyInitialize]
        public static void Prepare(TestContext context)
        {
            Data = Path.Combine(Path.GetTempPath(), "ipatoolgui-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Data);
            Driver = new FakeDriver();
            WifiLink.Find = pair => new IPAddress[0]; // never a real phone
            WifiLink.LockdownPort = 1;
            Environment.SetEnvironmentVariable("IPATOOLGUI_DATA", Data);
            Environment.SetEnvironmentVariable("IPATOOLGUI_USBMUX_PORT", Driver.Port.ToString());
            Environment.SetEnvironmentVariable("FAKE_INSTALL_LOG", InstallLog);
            Environment.SetEnvironmentVariable("FAKE_COMMAND_LOG", CommandLog);
            Environment.SetEnvironmentVariable("HOMEDRIVE", Path.GetPathRoot(Home).TrimEnd('\\'));
            Environment.SetEnvironmentVariable("HOMEPATH", Home.Substring(2));
            foreach (var name in new[] { "XDG_STATE_HOME", "XDG_DATA_HOME" }) Environment.SetEnvironmentVariable(name, null);
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSession));
            File.WriteAllLines(DefaultSession, new[] { "Demo User", "demo@example.com", "*" }); // "*": opens with any passphrase
        }

        [AssemblyCleanup]
        public static void Cleanup()
        {
            if (_dispatcher != null)
            {
                Answer = true; // yes, also when a failed test left something running
                _dispatcher.Invoke(() => Window.Close());
                _dispatcher.InvokeShutdown();
                _thread.Join(TimeSpan.FromSeconds(10));
            }
            for (int i = 0; i < 20 && Directory.Exists(Data); i++)
            {
                try { Directory.Delete(Data, true); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Thread.Sleep(200); } // a stand-in is still ending
            }
        }

        public static void Start(string apps)
        {
            if (Window != null) return;

            var fake = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FakeTools.exe");
            foreach (var (dir, name) in new[] { ("bin", "ipatool.exe"), ("device-tools", "ideviceinfo.exe"), ("device-tools", "ideviceinstaller.exe") })
            {
                Directory.CreateDirectory(Path.Combine(Data, dir));
                File.Copy(fake, Path.Combine(Data, dir, name));
            }
            Directory.CreateDirectory(Downloads);
            File.WriteAllText(Path.Combine(Data, "bin", "version.txt"), "2.8.3");
            File.WriteAllText(Path.Combine(Data, "fake-apps.txt"), apps, Encoding.UTF8);
            File.WriteAllText(Path.Combine(Data, "settings.json"), Json.Serialize(new Dictionary<string, object>
            {
                ["AutoUpdate"] = false, ["AutoPurchase"] = true, ["Language"] = "en", ["Theme"] = "dark", ["Country"] = "us",
                ["DownloadFolder"] = Downloads,
            }), Encoding.UTF8);

            var ready = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                Application.ResourceAssembly = typeof(MainWindow).Assembly;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                foreach (var name in new[] { "Colors.Dark", "Theme" })
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/IpaToolGui;component/Themes/" + name + ".xaml") });
                _dispatcher = Dispatcher.CurrentDispatcher;
                _dispatcher.UnhandledException += (s, e) =>
                {
                    lock (Crashes) Crashes.Add(e.Exception);
                    e.Handled = true;
                };
                Notifier.Muted = true;
                MainWindow.UseRecycleBin = false;
                MainWindow.Launch = Launched.Add;
                MainWindow.SetClipboard = Copied.Add;
                MainWindow.Answer = question =>
                {
                    Questions.Add(question);
                    WhileAsking?.Invoke();
                    return Answer;
                };
                Window = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
                Window.Show();
                ready.Set();
                Dispatcher.Run();
            }) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(30)), "the window didn't open");
        }

        public static T Get<T>(Func<T> read) => _dispatcher.Invoke(read);

        public static void Do(Action action) => _dispatcher.Invoke(action);

        internal static T Named<T>(string name) where T : FrameworkElement => (T)Window.FindName(name) ?? throw new AssertFailedException("no element " + name);

        public static void Click(string button) => Do(() =>
        {
            var b = Named<ButtonBase>(button);
            Assert.IsTrue(b.IsVisible && b.IsEnabled, button + " can't be clicked now");
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        });

        public static void Open(string page) => Do(() => Named<RadioButton>(page).IsChecked = true);

        public static string Text(string block) => Get(() => Named<TextBlock>(block).Text);

        public static bool Visible(string name) => Get(() => Named<FrameworkElement>(name).IsVisible);

        /// <summary>Waits until something is true; the message says what the window showed instead.</summary>
        public static void Until(Func<bool> condition, string what, Func<string> actual = null, int seconds = 20)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!Get(condition))
            {
                NoCrashes();
                if (DateTime.UtcNow > end) Assert.Fail("Timed out waiting until " + what + ". " + (actual == null ? "" : Get(actual)));
                Thread.Sleep(40);
            }
            NoCrashes();
        }

        public static void NoCrashes()
        {
            lock (Crashes) if (Crashes.Count > 0) Assert.Fail("Unhandled exception in the window: " + Crashes[0]);
        }
    }
}
