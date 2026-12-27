using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using IpaToolGui.Services;

namespace IpaToolGui.Cli
{
    /// <summary>
    /// The `ipatool-gui` command, for terminals and AI agents. A small console program in the bin folder (see
    /// <see cref="CliCommand"/>) loads this exe and calls <see cref="Run(string[])"/>, so the logic lives here once.
    /// It adds what ipatool lacks: the sessions of every Apple ID without handing out passphrases, and the device.
    /// It never signs in or out, and never changes the app's settings or lists: the window owns those.
    /// </summary>
    public static class CliMain
    {
        public const int Done = 0, Failed = 1, Usage = 2, Setup = 3;

        private static readonly Regex IpaFileName = new Regex(@"^(.+)_(\d+)_([^_]+)\.ipa$", RegexOptions.IgnoreCase);

        internal const string Help = @"ipatool-gui: the command line of IPA Tool GUI, for terminals and AI agents.

  ipatool-gui accounts [--json]
      The Apple IDs signed in to the app. The one marked ""in use"" is what run uses by default.

  ipatool-gui run [--account EMAIL] [--] <ipatool arguments>
      Runs ipatool with the session of that Apple ID. No passphrase needed, and nothing to sign in to.
        ipatool-gui run -- search ""wikipedia"" --limit 5 --format json
        ipatool-gui run --account me@example.com -- download -i 284882215 -o . --format json
      Sign in and out in the app: auth login and auth revoke are refused here.

  ipatool-gui devices [--json]
      iPhones and iPads connected with a cable.

  ipatool-gui install <file.ipa> [--device UDID] [--json]
      Installs the file on a connected device, or updates the app on it (its data is kept).
      An App Store IPA installs only on a device signed in with the Apple ID that downloaded it.

Exit codes: 0 done, 1 failed, 2 wrong usage, 3 open IPA Tool GUI first (to sign in, or to get its tools).";

        /// <summary>Entry point for the console program. Errors go to stderr; with --json the result is one JSON object on stdout.</summary>
        public static int Run(string[] args)
        {
            // Piped (an agent reading JSON): UTF-8, which device and app names need. A console keeps its own code page.
            var output = Console.IsOutputRedirected ? new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true } : Console.Out;
            var error = Console.IsErrorRedirected ? new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true } : Console.Error;
            using (var cts = new CancellationTokenSource())
            {
                ConsoleCancelEventHandler stop = (s, e) => { e.Cancel = true; cts.Cancel(); }; // finish cleanly: ipatool gets Ctrl+C too
                Console.CancelKeyPress += stop;
                try { return Run(args, output, error, inheritConsole: true, cts.Token); }
                finally { Console.CancelKeyPress -= stop; }
            }
        }

        /// <param name="inheritConsole">ipatool writes straight to the console (its progress bar too); otherwise its output is copied.</param>
        internal static int Run(string[] args, TextWriter output, TextWriter error, bool inheritConsole = false, CancellationToken ct = default)
        {
            Loc.Instance.SetLanguage("en"); // agents parse it, and the same words are easier to search for
            var list = args.ToList();
            var command = list.Count > 0 ? list[0].ToLowerInvariant() : "help";
            var rest = list.Skip(1).ToList();
            try
            {
                switch (command)
                {
                    case "accounts": return Accounts(rest, output, error);
                    case "run": return RunIpaTool(rest, output, error, inheritConsole, ct);
                    case "devices": return Devices(rest, output, error, ct).GetAwaiter().GetResult();
                    case "install": return Install(rest, output, error, ct).GetAwaiter().GetResult();
                    case "help": case "--help": case "-h": case "/?":
                        output.WriteLine(Help);
                        return Done;
                    case "--version":
                        output.WriteLine(typeof(CliMain).Assembly.GetName().Version.ToString(3));
                        return Done;
                    default:
                        error.WriteLine("ipatool-gui: unknown command \"" + list[0] + "\". Run ipatool-gui help.");
                        return Usage;
                }
            }
            catch (UsageException ex)
            {
                error.WriteLine("ipatool-gui: " + ex.Message);
                return Usage;
            }
        }

        private sealed class UsageException : Exception
        {
            public UsageException(string message) : base(message) { }
        }

        /// <summary>Takes "--name value" out of the arguments; null when it isn't there.</summary>
        private static string Option(List<string> args, string name)
        {
            var i = args.IndexOf(name);
            if (i < 0) return null;
            if (i + 1 >= args.Count) throw new UsageException(name + " needs a value.");
            var value = args[i + 1];
            args.RemoveRange(i, 2);
            return value;
        }

        private static bool Flag(List<string> args, string name) => args.Remove(name);

        private static void NoMore(List<string> args)
        {
            if (args.Count > 0) throw new UsageException("unexpected \"" + args[0] + "\". Run ipatool-gui help.");
        }

        /// <summary>A failure: in JSON on stdout when asked for, and always as text on stderr.</summary>
        private static int Fail(TextWriter output, TextWriter error, bool json, int code, string message, string detail = null)
        {
            error.WriteLine("ipatool-gui: " + message + (string.IsNullOrEmpty(detail) ? "" : Environment.NewLine + "  " + detail));
            if (json) output.WriteLine(Json.Serialize(new Dictionary<string, object> { ["ok"] = false, ["error"] = message, ["detail"] = detail }));
            return code;
        }

        // ------------------------------------------------------------------ accounts

        private static int Accounts(List<string> args, TextWriter output, TextWriter error)
        {
            var json = Flag(args, "--json");
            NoMore(args);
            var store = AccountStore.Load(readOnly: true);
            if (store.LoadError != null) return Fail(output, error, json, Failed, "the list of Apple IDs can't be read now. Try again.", store.LoadError);

            var active = store.Active;
            if (json)
            {
                output.WriteLine(Json.Serialize(new Dictionary<string, object>
                {
                    ["accounts"] = store.All.Select(a => new Dictionary<string, object>
                    {
                        ["email"] = a.Email, ["name"] = a.Name, ["inUse"] = a == active,
                        ["plainIpatool"] = a.IsDefault, // the session a bare `ipatool` on the PATH uses
                    }).ToList(),
                }));
                return Done;
            }

            if (store.All.Count == 0) output.WriteLine("No Apple ID is signed in. Sign in in IPA Tool GUI.");
            foreach (var a in store.All)
                output.WriteLine((a == active ? "* " : "  ") + a.Email + (string.IsNullOrWhiteSpace(a.Name) ? "" : "  (" + a.Name + ")") + (a == active ? "  in use" : ""));
            return Done;
        }

        // ------------------------------------------------------------------ run

        private static int RunIpaTool(List<string> args, TextWriter output, TextWriter error, bool inheritConsole, CancellationToken ct)
        {
            // Options of this command come first; everything after them (or after "--") is ipatool's.
            string email = null;
            while (args.Count > 0 && args[0] == "--account")
            {
                if (args.Count < 2) throw new UsageException("--account needs an email.");
                email = args[1];
                args.RemoveRange(0, 2);
            }
            if (args.Count > 0 && args[0] == "--") args.RemoveAt(0);
            if (args.Count == 0) throw new UsageException("run needs ipatool arguments, for example: ipatool-gui run -- search \"wikipedia\"");

            // Anywhere, not only first: ipatool's global flags may come before the command (run -- --format json auth login).
            var lower = args.Select(a => a.ToLowerInvariant()).ToList();
            var auth = lower.IndexOf("auth");
            if (auth >= 0 && lower.Skip(auth + 1).Any(a => a == "login" || a == "revoke"))
                throw new UsageException("sign in and out in IPA Tool GUI. It keeps the session of every Apple ID in its own folder, and a sign-in here could replace another one's.");
            if (args.Any(a => a == "--keychain-passphrase" || a.StartsWith("--keychain-passphrase=")))
                throw new UsageException("leave out --keychain-passphrase: ipatool-gui adds the right one.");

            if (!File.Exists(AppPaths.IpaToolExe)) return Fail(output, error, false, Setup, "ipatool isn't installed yet. Open IPA Tool GUI once.");

            var store = AccountStore.Load(readOnly: true);
            if (store.LoadError != null) return Fail(output, error, false, Failed, "the list of Apple IDs can't be read now. Try again.", store.LoadError);
            Account account;
            if (email != null)
            {
                account = store.Find(email);
                if (account == null)
                    throw new UsageException("no Apple ID " + email + " is signed in to the app." + (store.All.Count > 0 ? " Signed in: " + string.Join(", ", store.All.Select(a => a.Email)) + "." : ""));
            }
            else account = store.Active ?? new Account(); // no list yet: ipatool's own folder, as before several Apple IDs

            var passphrase = account.IsDefault ? AppSettings.Load().ReadPassphrase() : account.ReadPassphrase();
            if (passphrase == null)
                return Fail(output, error, false, Setup, "the session of " + (account.Email ?? "this Apple ID") + " can't be opened. Sign in again in IPA Tool GUI.");

            // ipatool's own folder is shared with plain ipatool, which may have signed in to another Apple ID there since. A
            // download would then take a license for that one.
            if (account.IsDefault && account.Email != null)
            {
                var info = new IpaTool(_ => passphrase).AuthInfo(account).GetAwaiter().GetResult();
                var there = info.Ok ? info.Last("email")?.Str("email") : null;
                if (there != null && FavoritesStore.Key(there) != FavoritesStore.Key(account.Email))
                    return Fail(output, error, false, Failed, "the folder of " + account.Email + " is signed in to " + there + " now, from a terminal. " +
                        "Nothing was run. Open IPA Tool GUI so that its list follows, then choose the Apple ID with --account.");
            }

            // First, before the command: after the user's arguments a literal "--" or a flag without its value would swallow it,
            // and ipatool would ask for it on the console. Without a person at the console, ipatool must not ask or draw its
            // progress bar into what a program reads.
            var full = new List<string> { "--keychain-passphrase", passphrase };
            if ((!inheritConsole || Console.IsOutputRedirected || Console.IsInputRedirected) && !lower.Contains("--non-interactive")) full.Add("--non-interactive");
            full.AddRange(args);
            var psi = new ProcessStartInfo(AppPaths.IpaToolExe, string.Join(" ", full.Select(IpaTool.Quote)))
            {
                UseShellExecute = false,
                RedirectStandardOutput = !inheritConsole,
                RedirectStandardError = !inheritConsole,
                StandardOutputEncoding = inheritConsole ? null : Encoding.UTF8,
                StandardErrorEncoding = inheritConsole ? null : Encoding.UTF8,
            };
            if (!account.IsDefault) IpaTool.SetHome(psi, account.Home); // the first one runs as the window runs it: environment untouched

            using (var p = new Process { StartInfo = psi })
            {
                try { p.Start(); }
                catch (Exception ex) { return Fail(output, error, false, Setup, "ipatool can't be started.", ex.Message); }

                Task copyOut = Task.CompletedTask, copyErr = Task.CompletedTask;
                if (!inheritConsole)
                {
                    copyOut = p.StandardOutput.BaseStream.CopyToAsync(new WriterStream(output));
                    copyErr = p.StandardError.BaseStream.CopyToAsync(new WriterStream(error));
                }
                using (ct.Register(() => { try { if (!p.HasExited && !inheritConsole) p.Kill(); } catch { /* it ended */ } }))
                {
                    p.WaitForExit();
                    Task.WaitAll(copyOut, copyErr);
                }
                return p.ExitCode;
            }
        }

        /// <summary>Copies bytes (UTF-8) to a writer, for running ipatool inside tests.</summary>
        private sealed class WriterStream : Stream
        {
            private readonly TextWriter _writer;
            private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
            public WriterStream(TextWriter writer) => _writer = writer;
            public override void Write(byte[] buffer, int offset, int count)
            {
                var chars = new char[_decoder.GetCharCount(buffer, offset, count)];
                _decoder.GetChars(buffer, offset, count, chars, 0);
                lock (_writer) _writer.Write(chars);
            }
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() => _writer.Flush();
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        // ------------------------------------------------------------------ devices

        private sealed class Found
        {
            public string Udid;
            public DeviceStatus Status;
            public DeviceInfo Info;
            public string Detail;
            public string Kind => Info?.Kind ?? "device";
            public string Label => (Info?.Name ?? Udid) + (Info == null ? "" : " (" + Info.Kind + ", " + Info.OsName + " " + Info.OsVersion + ")");
        }

        /// <summary>Null with a reason when the tools or Apple's service are missing. Over the cable only: Wi-Fi needs the window.</summary>
        private static async Task<(DeviceTools Tools, List<Found> Devices, string Problem)> FindDevicesAsync(CancellationToken ct)
        {
            var tools = new DeviceTools(AppPaths.DeviceToolsDir);
            if (!tools.IsInstalled) return (null, null, "the iPhone tools aren't installed yet. Open IPA Tool GUI and its iPhone page once.");
            var listed = await Usbmux.ListAsync().ConfigureAwait(false);
            if (listed == null) return (null, null, "Apple's device service isn't running. Install Apple Devices (Microsoft Store) or iTunes.");

            var found = new List<Found>();
            foreach (var udid in listed.Where(d => d.IsUsb).Select(d => d.Udid).Distinct())
            {
                var (status, info, detail) = await tools.GetInfoAsync(udid, ct).ConfigureAwait(false);
                found.Add(new Found { Udid = udid, Status = status, Info = info, Detail = detail });
            }
            return (tools, found, null);
        }

        private static string StatusName(DeviceStatus s) => s == DeviceStatus.Ready ? "ready" : s == DeviceStatus.NotTrusted ? "not-trusted" : "error";

        private static async Task<int> Devices(List<string> args, TextWriter output, TextWriter error, CancellationToken ct)
        {
            var json = Flag(args, "--json");
            NoMore(args);
            var (_, devices, problem) = await FindDevicesAsync(ct).ConfigureAwait(false);
            if (problem != null) return Fail(output, error, json, Setup, problem);

            if (json)
            {
                output.WriteLine(Json.Serialize(new Dictionary<string, object>
                {
                    ["devices"] = devices.Select(d => new Dictionary<string, object>
                    {
                        ["udid"] = d.Udid, ["name"] = d.Info?.Name, ["kind"] = d.Info?.Kind, ["osVersion"] = d.Info?.OsVersion,
                        ["status"] = StatusName(d.Status), ["detail"] = d.Status == DeviceStatus.Ready ? null : Hint(d),
                    }).ToList(),
                }));
                return Done;
            }

            if (devices.Count == 0) output.WriteLine("No iPhone or iPad is connected with a cable.");
            foreach (var d in devices)
                output.WriteLine(d.Udid + "  " + d.Label + (d.Status == DeviceStatus.Ready ? "" : "  " + Hint(d)));
            return Done;
        }

        private static string Hint(Found d) => d.Status == DeviceStatus.NotTrusted ? Loc.F("dev_err_trust", d.Kind) : d.Detail ?? Loc.F("dev_err_gone", d.Kind);

        // ------------------------------------------------------------------ install

        private static async Task<int> Install(List<string> args, TextWriter output, TextWriter error, CancellationToken ct)
        {
            var json = Flag(args, "--json");
            var wanted = Option(args, "--device");
            if (args.Count != 1) throw new UsageException("install needs one .ipa file, for example: ipatool-gui install \"C:\\Downloads\\app.ipa\"");
            var file = Path.GetFullPath(args[0]);
            if (!File.Exists(file)) return Fail(output, error, json, Usage, "there is no file " + file + ".");

            var (tools, devices, problem) = await FindDevicesAsync(ct).ConfigureAwait(false);
            if (problem != null) return Fail(output, error, json, Setup, problem);

            var matches = wanted == null ? devices : devices.Where(d => d.Udid.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
                return Fail(output, error, json, Failed, wanted == null ? "no iPhone or iPad is connected with a cable." : "no connected device has the ID " + wanted + ". Run ipatool-gui devices.");
            if (matches.Count > 1)
                throw new UsageException("several devices are connected. Choose one with --device: " + string.Join(", ", matches.Select(d => d.Udid + " " + d.Label)) + ".");
            var device = matches[0];
            if (device.Status != DeviceStatus.Ready) return Fail(output, error, json, Failed, Hint(device));

            // Updating keeps the app's data. Like the window, it updates only an app the file name says is there.
            var bundle = IpaFileName.Match(Path.GetFileName(file)) is Match m && m.Success ? m.Groups[1].Value : null;
            var apps = bundle == null ? null : await tools.ListAppsAsync(device.Udid, ct).ConfigureAwait(false);
            var upgrade = apps?.Any(a => string.Equals(a.BundleId, bundle, StringComparison.OrdinalIgnoreCase)) == true;

            error.WriteLine("Installing " + Path.GetFileName(file) + " on " + device.Label + "…");
            var last = -2;
            var r = await tools.InstallAsync(device.Udid, file, upgrade, pct =>
            {
                if (pct == last || pct < 0) return;
                last = pct;
                lock (error) error.WriteLine("  " + pct + "%");
            }, ct).ConfigureAwait(false);

            if (r.Cancelled) return Fail(output, error, json, Failed, "stopped. The device may still finish the installation by itself.");
            if (!r.Ok) return Fail(output, error, json, Failed, Loc.F(r.ErrorKey ?? "dev_err_install", device.Kind), r.Detail);

            var done = "Installed " + Path.GetFileName(file) + " on " + (device.Info?.Name ?? device.Udid) + ".";
            if (json) output.WriteLine(Json.Serialize(new Dictionary<string, object> { ["ok"] = true, ["device"] = device.Udid, ["file"] = file, ["updated"] = upgrade }));
            else output.WriteLine(done);
            return Done;
        }
    }
}
