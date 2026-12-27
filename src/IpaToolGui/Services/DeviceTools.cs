using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace IpaToolGui.Services
{
    /// <summary>Outcome of a device command. <see cref="ErrorKey"/> is a string-table key for the friendly message.</summary>
    public sealed class DeviceResult
    {
        public bool Ok { get; set; }
        public bool Cancelled { get; set; }
        public string ErrorKey { get; set; }
        /// <summary>The tool's own error line, shown under the friendly message.</summary>
        public string Detail { get; set; }
    }

    /// <summary>
    /// Runs the libimobiledevice command-line tools (ideviceinfo, ideviceinstaller) that talk to an iPhone or iPad.
    /// They are separate programs, built from pinned sources by this repo's CI and downloaded on first use.
    /// </summary>
    public sealed class DeviceTools
    {
        // Published by .github/workflows/device-tools.yml. Bump all three together: the hash is what makes the
        // download trustworthy, so an empty one blocks the download instead of skipping the check.
        public const string PackageVersion = "1";
        public const string PackageUrl = "https://github.com/" + Updater.GuiRepo + "/releases/download/device-tools-" + PackageVersion + "/device-tools-win-x64.zip";
        public const string PackageSha256 = "5d3373900cc1c7a84b9972ef86055575bea759d78cdc36e67cb906778d88f390";

        public const string AppleDevicesStoreUrl = "ms-windows-store://pdp/?ProductId=9NP83LWLPZ9K";

        private static readonly string[] RequiredFiles = { "ideviceinfo.exe", "ideviceinstaller.exe" };
        private static readonly Regex Completed = new Regex(@"^\w+: Complete\b", RegexOptions.Compiled | RegexOptions.Multiline);
        private static readonly Regex Progress = new Regex(@"^\w+: (?<step>\w+)(?: \((?<pct>\d{1,3})%\))?", RegexOptions.Compiled);

        private readonly string _dir;

        public DeviceTools(string dir) => _dir = dir;

        /// <summary>Raised (on a background thread) for every command and error line worth logging.</summary>
        public event Action<string> Output;

        /// <summary>Says how to reach a device that is on Wi-Fi. Null, or a null answer: over the cable, through Apple's service.</summary>
        public Func<string, Task<WifiRoute>> Route { get; set; }

        private string Exe(string name) => Path.Combine(_dir, name);
        private string VersionFile => Path.Combine(_dir, "version.txt");

        /// <summary>Hand-copied tools have no version file and are used as they are.</summary>
        public bool IsInstalled
        {
            get
            {
                if (!RequiredFiles.All(f => File.Exists(Exe(f)))) return false;
                try { return !File.Exists(VersionFile) || File.ReadAllText(VersionFile).Trim() == PackageVersion; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return true; }
            }
        }

        public async Task InstallPackageAsync(IProgress<double> progress, CancellationToken ct = default)
        {
            if (PackageSha256.Length != 64) throw new InvalidOperationException(Loc.T("dev_tools_unpublished"));

            var tmp = Path.Combine(Path.GetTempPath(), "IpaToolGui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var zip = Path.Combine(tmp, "device-tools.zip");
                await Updater.DownloadAsync(PackageUrl, zip, progress, ct).ConfigureAwait(false);
                progress?.Report(-1);
                if (!string.Equals(Updater.Sha256(zip), PackageSha256, StringComparison.OrdinalIgnoreCase))
                    throw new Exception(Loc.T("upd_checksum"));
                await Task.Run(() => Extract(zip), ct).ConfigureAwait(false);
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { /* temp folder, cleaned by Windows */ }
            }
        }

        /// <summary>The package is flat; only file names are used, so an entry can't write outside the folder.</summary>
        internal void Extract(string zip)
        {
            Directory.CreateDirectory(_dir);
            // Written last: until then a half-extracted folder counts as "not installed".
            File.WriteAllText(VersionFile, "incomplete");
            using (var stream = File.OpenRead(zip))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries.Where(e => e.Name.Length > 0))
                    using (var src = entry.Open())
                    using (var dst = File.Create(Exe(entry.Name)))
                        src.CopyTo(dst);
            }

            var missing = RequiredFiles.FirstOrDefault(f => !File.Exists(Exe(f)));
            if (missing != null) throw new FileNotFoundException(Loc.F("dev_tools_incomplete", missing));
            File.WriteAllText(VersionFile, PackageVersion);
        }

        // ------------------------------------------------------------------ device info

        /// <summary>
        /// Reads name, model, OS and storage. The first call on a new PC makes the iPhone ask
        /// "Trust This Computer?"; until that is answered this returns <see cref="DeviceStatus.NotTrusted"/>.
        /// </summary>
        public async Task<(DeviceStatus Status, DeviceInfo Info, string Detail)> GetInfoAsync(string udid, CancellationToken ct = default)
        {
            var r = await RunAsync("ideviceinfo.exe", new[] { "-u", udid, "-x" }, TimeSpan.FromSeconds(25), null, ct, log: false).ConfigureAwait(false);
            var values = Plist.ParseDictionary(r.Out);
            if (r.ExitCode != 0 || values.Count == 0)
            {
                var detail = r.LastError;
                // After "Don't Trust" waiting is useless, and asking again would show the prompt again.
                var waiting = ErrorKey(detail) == "dev_err_trust" && detail.IndexOf("denied", StringComparison.OrdinalIgnoreCase) < 0;
                return (waiting ? DeviceStatus.NotTrusted : DeviceStatus.Error, null, detail);
            }

            var info = new DeviceInfo
            {
                Udid = udid,
                Name = values.Str("DeviceName"),
                ProductType = values.Str("ProductType"),
                OsVersion = values.Str("ProductVersion"),
            };

            var disk = await RunAsync("ideviceinfo.exe", new[] { "-u", udid, "-q", "com.apple.disk_usage", "-x" }, TimeSpan.FromSeconds(20), null, ct, log: false)
                .ConfigureAwait(false);
            var usage = Plist.ParseDictionary(disk.Out);
            info.DiskTotal = usage.Long("TotalDiskCapacity");
            info.DiskFree = usage.Long("AmountDataAvailable");
            if (info.DiskFree <= 0) info.DiskFree = usage.Long("TotalDataAvailable");
            return (DeviceStatus.Ready, info, null);
        }

        /// <summary>User apps on the device, or null when the list couldn't be read (never an empty list by mistake).</summary>
        public async Task<List<DeviceApp>> ListAppsAsync(string udid, CancellationToken ct = default)
        {
            var args = new[]
            {
                "-u", udid, "list", "--user", "--xml", "-a", "CFBundleIdentifier", "-a", "CFBundleShortVersionString",
                "-a", "CFBundleVersion", "-a", "CFBundleDisplayName", "-a", "CFBundleName",
            };
            var r = await RunAsync("ideviceinstaller.exe", args, TimeSpan.FromSeconds(90), null, ct).ConfigureAwait(false);
            return r.ExitCode == 0 ? ParseApps(r.Out) : null;
        }

        internal static List<DeviceApp> ParseApps(string xml)
        {
            if (!(Plist.Parse(xml) is object[] items)) return null;
            return items.OfType<Dictionary<string, object>>()
                .Where(d => !string.IsNullOrEmpty(d.Str("CFBundleIdentifier")))
                .Select(d => new DeviceApp
                {
                    BundleId = d.Str("CFBundleIdentifier"),
                    Name = d.Str("CFBundleDisplayName") ?? d.Str("CFBundleName"),
                    Version = d.Str("CFBundleShortVersionString") ?? d.Str("CFBundleVersion"),
                })
                .ToList();
        }

        // ------------------------------------------------------------------ install

        /// <summary>
        /// Copies the IPA to the device and installs it, or updates the installed copy (its data is kept).
        /// Progress is 0-100, or -1 while the file is being copied: the tool prints nothing during the copy.
        /// Over Wi-Fi the app sees what goes through, so <paramref name="copying"/> gets 0-99.
        /// </summary>
        public async Task<DeviceResult> InstallAsync(string udid, string ipa, bool upgrade, Action<int> progress, CancellationToken ct, Action<int> copying = null)
        {
            string shortcut = null;
            Timer meter = null;
            try
            {
                var path = ipa;
                if (!IsAscii(ipa)) path = shortcut = await Task.Run(() => AsciiCopy(ipa), ct).ConfigureAwait(false);

                progress?.Invoke(-1);
                var route = await RouteAsync(udid).ConfigureAwait(false);
                if (route != null && copying != null)
                {
                    var before = route.Sent();
                    var size = File.Exists(path) ? Math.Max(1, new FileInfo(path).Length) : 1;
                    meter = new Timer(_ => copying((int)Math.Min(99, 100 * (route.Sent() - before) / size)), null, 1000, 1000);
                }
                var r = await RunAsync("ideviceinstaller.exe", new[] { "-u", udid, upgrade ? "upgrade" : "install", path }, Timeout.InfiniteTimeSpan,
                    line => { if (ParseProgress(line) is int pct) { meter?.Dispose(); progress?.Invoke(pct); } }, ct, route: route).ConfigureAwait(false);

                if (r.Cancelled) return new DeviceResult { Cancelled = true };
                // "Complete" is the only proof. Exit code 0 isn't: unplugging the cable halfway ends with 0 as well.
                if (r.ExitCode == 0 && Completed.IsMatch(r.Out)) return new DeviceResult { Ok = true };
                // A failed copy says why on one line ("AFC Write error: 18") and ends with a vaguer one.
                var error = r.Errors.LastOrDefault(l => l.StartsWith("AFC Write error")) ?? r.LastError;
                var key = ErrorKey(error.Replace(path, "")); // a file name can contain "trust"
                // On a cable these are faults worth reading. On Wi-Fi they are what a connection that went away looks like.
                if (r.Lost || (route != null && key == "dev_err_install" && Regex.IsMatch(error, "Could not (connect|start)|SSL error|timed? ?out|AFC Write error", RegexOptions.IgnoreCase)))
                    key = "dev_err_gone";
                return new DeviceResult { ErrorKey = key, Detail = r.LastError };
            }
            catch (OperationCanceledException)
            {
                return new DeviceResult { Cancelled = true };
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new DeviceResult { ErrorKey = "dev_err_install", Detail = ex.Message };
            }
            finally
            {
                meter?.Dispose();
                if (shortcut != null) try { File.Delete(shortcut); } catch { /* a leftover link is harmless */ }
            }
        }

        /// <summary>Removes an app, and its data, from the device. Over Wi-Fi it goes the same way as an installation.</summary>
        public async Task<DeviceResult> UninstallAsync(string udid, string bundleId, CancellationToken ct = default)
        {
            try
            {
                var r = await RunAsync("ideviceinstaller.exe", new[] { "-u", udid, "uninstall", bundleId }, TimeSpan.FromMinutes(2), null, ct)
                    .ConfigureAwait(false);
                if (r.Cancelled) return new DeviceResult { Cancelled = true };
                // As with installing, "Complete" is the proof, not the exit code.
                if (r.ExitCode == 0 && Completed.IsMatch(r.Out)) return new DeviceResult { Ok = true };
                var key = r.Lost ? "dev_err_gone" : ErrorKey(r.LastError);
                return new DeviceResult { ErrorKey = key == "dev_err_install" ? "dev_err_uninstall" : key, Detail = r.LastError };
            }
            catch (OperationCanceledException)
            {
                return new DeviceResult { Cancelled = true };
            }
        }

        /// <summary>"Install: VerifyingApplication (40%)" → 40; null for lines without a percentage.</summary>
        internal static int? ParseProgress(string line)
        {
            var m = Progress.Match(line ?? "");
            return m.Success && m.Groups["pct"].Success ? Math.Min(100, int.Parse(m.Groups["pct"].Value)) : (int?)null;
        }

        /// <summary>Maps a libimobiledevice / installd error to a message key.</summary>
        internal static string ErrorKey(string text)
        {
            bool Has(string pattern) => Regex.IsMatch(text ?? "", pattern, RegexOptions.IgnoreCase);
            if (Has("^ERROR: (zip_open|stat):")) return "dev_err_file";
            if (Has("DeviceOSVersionTooLow")) return "dev_err_os";
            if (Has("coordinated (app )?install (already )?exists")) return "dev_err_busy"; // the device's own App Store got there first
            if (Has("ApplicationVerificationFailed|MismatchedApplicationIdentifier")) return "dev_err_verify";
            if (Has("IncorrectArchitecture|DeviceFamilyNotSupported|DeviceNotSupportedByThinning")) return "dev_err_unsupported";
            if (Has("Insufficient ?(Storage|Space)|not enough (free )?space|No space left|AFC Write error: 18\\b")) return "dev_err_space";
            // The AFC codes are what a cable pulled out during the copy looks like: unknown, I/O, timeout, no data, SSL.
            if (Has("No device found|Device .*not found|Device removed|Mux error|AFC Write error: (1|11|12|30|32|34)\\b")) return "dev_err_gone";
            if (Has("trust|pair|password|HostID")) return "dev_err_trust";
            return "dev_err_install";
        }

        /// <summary>
        /// These C tools read arguments in the ANSI code page, so a path like C:\Users\Nguyễn\... would not open.
        /// A hard link in ProgramData gives the file an ASCII path without copying it (a copy is the cross-drive fallback).
        /// </summary>
        private static string AsciiCopy(string path)
        {
            if (!Directory.Exists(AsciiFolder))
            {
                // Private: an App Store IPA contains the buyer's Apple ID, and ProgramData is readable by everyone.
                var acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(true, false);
                acl.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                // The parent keeps ProgramData's rights: CreateDirectory would give it the private ones too, and shut out other users.
                Directory.CreateDirectory(Path.GetDirectoryName(AsciiFolder));
                Directory.CreateDirectory(AsciiFolder, acl);
            }
            var target = Path.Combine(AsciiFolder, OwnProcess + "-" + Guid.NewGuid().ToString("N") + ".ipa");
            if (!CreateHardLink(target, path, IntPtr.Zero)) File.Copy(path, target);
            return target;
        }

        private static string AsciiFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "IpaToolGui", WindowsIdentity.GetCurrent().User.Value);

        /// <summary>Removes links left behind when the app was killed during an install; they keep the file's disk space in use.</summary>
        public static void CleanupLeftovers()
        {
            try
            {
                if (!Directory.Exists(AsciiFolder)) return;
                foreach (var file in Directory.GetFiles(AsciiFolder, "*.ipa").Where(f => !IsInUse(f)))
                    try { File.Delete(file); } catch (IOException) { /* next time */ }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { /* next time */ }
        }

        private static readonly int OwnProcess = Process.GetCurrentProcess().Id;

        /// <summary>A copy of the app with another data folder can be installing it right now. The name starts with the process that made it.</summary>
        private static bool IsInUse(string file)
        {
            if (!int.TryParse(Path.GetFileName(file).Split('-')[0], out var id) || id == OwnProcess) return false;
            try
            {
                using (Process.GetProcessById(id)) return true;
            }
            catch (ArgumentException)
            {
                return false; // it has ended
            }
        }

        internal static bool IsAscii(string s) => s.All(c => c < 128);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLink(string newFile, string existingFile, IntPtr security);

        // ------------------------------------------------------------------ process

        private sealed class RunResult
        {
            public int ExitCode = -1;
            public volatile bool Cancelled;
            /// <summary>The device went away from the Wi-Fi while the tool was running.</summary>
            public volatile bool Lost;
            public string Out = "";
            public readonly List<string> Errors = new List<string>();
            /// <summary>The line that says what went wrong. A failed copy only shows on stdout ("Copying ... FAILED").</summary>
            public string LastError => Errors.LastOrDefault(l => l.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase)) ?? Errors.LastOrDefault()
                                       ?? Out.TrimEnd('\n').Split('\n').Last();
        }

        private Task<WifiRoute> RouteAsync(string udid) => Route?.Invoke(udid) ?? Task.FromResult<WifiRoute>(null);

        private async Task<RunResult> RunAsync(string exe, IList<string> args, TimeSpan timeout, Action<string> onLine, CancellationToken ct, bool log = true, WifiRoute route = null)
        {
            var way = route ?? await RouteAsync(args[args.IndexOf("-u") + 1]).ConfigureAwait(false);
            return await Task.Run(() => Run(exe, args, timeout, onLine, ct, log, way), CancellationToken.None).ConfigureAwait(false);
        }

        private RunResult Run(string exe, IList<string> args, TimeSpan timeout, Action<string> onLine, CancellationToken ct, bool log, WifiRoute route)
        {
            var result = new RunResult();
            if (ct.IsCancellationRequested) { result.Cancelled = true; return result; }

            // The UDID identifies the phone, so it stays out of the log and messages users paste into bug reports.
            // The tools repeat it in their errors ("No device found with udid ...").
            var udid = args[args.IndexOf("-u") + 1];
            // The path from AsciiCopy contains the Windows account's ID.
            string Hide(string text) => text.Replace(udid, "••••").Replace(WindowsIdentity.GetCurrent().User.Value, "••••");
            if (log) Output?.Invoke("> " + Path.GetFileNameWithoutExtension(exe) + " " + Hide(string.Join(" ", args.Select(IpaTool.Quote))));

            var psi = new ProcessStartInfo(Exe(exe), string.Join(" ", args.Select(IpaTool.Quote)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = _dir,
            };
            if (route != null) psi.EnvironmentVariables["USBMUXD_SOCKET_ADDRESS"] = route.Address;

            using (var p = new Process { StartInfo = psi })
            {
                try { p.Start(); }
                catch (Exception ex)
                {
                    result.Errors.Add(ex.Message);
                    Output?.Invoke(ex.Message);
                    return result;
                }

                void Kill() { try { if (!p.HasExited) p.Kill(); } catch { /* already gone */ } }
                using (var limit = new CancellationTokenSource(timeout))
                using (limit.Token.Register(Kill))
                using (ct.Register(() => { result.Cancelled = true; Kill(); }))
                using (var gone = new CancellationTokenSource())
                using (gone.Token.Register(Kill))
                // Its connections are closed by then, and it gets a moment to say so. It can also wait forever.
                using ((route?.Lost ?? CancellationToken.None).Register(() => { result.Lost = true; try { gone.CancelAfter(3000); } catch (ObjectDisposedException) { /* it has just ended */ } }))
                {
                    var err = Task.Run(() => ReadLines(p.StandardError, l => result.Errors.Add(Hide(l))));
                    var text = new StringBuilder();
                    ReadLines(p.StandardOutput, l =>
                    {
                        text.Append(Hide(l)).Append('\n');
                        onLine?.Invoke(l);
                    });
                    err.Wait();
                    p.WaitForExit();
                    result.ExitCode = p.ExitCode;
                    result.Out = text.ToString();
                    if (limit.IsCancellationRequested) result.Errors.Add("ERROR: timed out");
                }
            }

            if (log)
            {
                foreach (var l in result.Errors) Output?.Invoke(l);
                if (result.ExitCode != 0 && result.Errors.Count == 0 && !result.Cancelled) Output?.Invoke(result.LastError);
            }
            return result;
        }

        /// <summary>Splits on '\r' as well as '\n', because progress is redrawn on one line with '\r'.</summary>
        private static void ReadLines(StreamReader reader, Action<string> line)
        {
            var sb = new StringBuilder();
            void Flush()
            {
                var t = sb.ToString().Trim();
                sb.Clear();
                if (t.Length > 0) line(t);
            }

            try
            {
                for (int c; (c = reader.Read()) >= 0;)
                {
                    if (c == '\r' || c == '\n') Flush();
                    else sb.Append((char)c);
                    // The closing ")" ends a progress update; the '\r' only arrives with the next one.
                    if (c == ')' && sb.Length < 200) { if (ParseProgress(sb.ToString().Trim()) != null) Flush(); }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
            {
                // stream closed when the process was killed
            }
            Flush();
        }
    }
}
