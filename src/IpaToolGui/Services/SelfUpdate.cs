using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Replaces IpaToolGui.exe with a newer one in the same place and under the same name, so that shortcuts, the taskbar and
    /// the `ipatool-gui` command keep working. Used by the button in Settings, and when a newer exe that the user downloaded
    /// finds an older one that was used until now.
    /// </summary>
    public static class SelfUpdate
    {
        // Not ".old" and ".new": people name their own backups like that, and these files are deleted.
        private const string Fresh = ".update", Replaced = ".replaced";

        /// <summary>Tests replace another file than the one they run from.</summary>
        internal static string ExePath { get; set; } = Assembly.GetExecutingAssembly().Location;

        /// <summary>Downloads and checks the exe of a release. Returns where it is, ready for <see cref="Swap"/>.</summary>
        public static async Task<string> DownloadAsync(ReleaseInfo rel, string exe, IProgress<double> progress, CancellationToken ct = default)
        {
            // Unlike for ipatool, a missing checksum is an error: this file runs next, and every release of this app has one.
            if (string.IsNullOrEmpty(rel.AssetUrl) || string.IsNullOrEmpty(rel.ShaUrl)) throw new Exception(Loc.T("upd_gui_incomplete"));

            // Next to the exe: a folder that can't be written to fails here, and the swap is only two renames on one disk.
            var fresh = exe + Fresh;
            try
            {
                await Updater.DownloadAsync(rel.AssetUrl, fresh, progress, ct).ConfigureAwait(false);
                progress?.Report(-1);
                if (!string.Equals(Updater.Sha256(fresh), await Updater.ChecksumAsync(rel.ShaUrl).ConfigureAwait(false), StringComparison.OrdinalIgnoreCase))
                    throw new Exception(Loc.T("upd_checksum"));
                // A release with an exe of another version would be offered again after every update.
                if (VersionOf(fresh) != rel.Version) throw new Exception(Loc.T("upd_gui_incomplete"));
                return fresh;
            }
            catch
            {
                TryDelete(fresh);
                throw;
            }
        }

        /// <summary>Puts <paramref name="fresh"/> in the place of <paramref name="exe"/>, which may be running: it can be renamed, but not overwritten.</summary>
        public static void Swap(string exe, string fresh)
        {
            var old = exe + Replaced;
            TryDelete(old);
            if (File.Exists(old)) old = exe + "." + DateTime.Now.Ticks + Replaced; // a terminal still uses the version before
            File.Move(exe, old);
            try
            {
                File.Move(fresh, exe);
            }
            catch
            {
                File.Move(old, exe);
                throw;
            }
            TryDelete(old); // when it runs: at the next start
        }

        /// <summary>Puts a copy of <paramref name="source"/> in the place of <paramref name="exe"/>.</summary>
        public static void CopyOver(string exe, string source)
        {
            var fresh = exe + Fresh;
            try
            {
                File.WriteAllBytes(fresh, File.ReadAllBytes(source));
                Swap(exe, fresh);
            }
            catch
            {
                TryDelete(fresh);
                throw;
            }
        }

        /// <summary>
        /// Deletes what an update left next to the exe. The app that was replaced may still be ending, so this tries for a while.
        /// </summary>
        public static async Task CleanupAsync(string exe)
        {
            TryDelete(exe + Fresh); // once: the user may start the next update meanwhile
            for (int i = 0; i < 10; i++)
            {
                string[] left;
                try { left = Directory.GetFiles(Path.GetDirectoryName(exe), Path.GetFileName(exe) + ".*").Where(f => IsLeftover(exe, f)).ToArray(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return; }
                foreach (var f in left) TryDelete(f);
                if (!left.Any(File.Exists)) return;
                await Task.Delay(1000).ConfigureAwait(false);
            }
        }

        /// <summary>Only the names given above: IpaToolGui.exe.sha256 from the release may lie there, too.</summary>
        private static bool IsLeftover(string exe, string file)
        {
            var end = file.Substring(exe.Length);
            return end == Replaced || (end.EndsWith(Replaced) && long.TryParse(end.Substring(1, end.Length - Replaced.Length - 1), out _));
        }

        /// <summary>
        /// The exe that was used until now, when it is an older version in another place: the user downloaded this one and opened
        /// it. Null when there is nothing to replace.
        /// </summary>
        /// <param name="known">Where the app was at its last start, as far as it wrote that down.</param>
        public static string FindOlder(string exe, params string[] known)
        {
            var mine = VersionOf(exe);
            foreach (var path in known.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                if (!File.Exists(path)) continue;
                // The first one that is there was used last. Often it is this one.
                if (string.Equals(path, exe, StringComparison.OrdinalIgnoreCase)) return null;
                var version = VersionOf(path);
                return version != null && Updater.IsNewer(mine, version) ? path : null;
            }
            return null;
        }

        /// <summary>For example "1.3.0"; null when the file isn't this app.</summary>
        public static string VersionOf(string exe)
        {
            try
            {
                var name = AssemblyName.GetAssemblyName(exe);
                return name.Name == "IpaToolGui" ? $"{name.Version.Major}.{name.Version.Minor}.{name.Version.Build}" : null;
            }
            catch (Exception ex) when (ex is BadImageFormatException || ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            {
                return null;
            }
        }

        public static bool IsRunning(string exe)
        {
            var running = Running(exe);
            foreach (var p in running) p.Dispose();
            return running.Length > 0;
        }

        /// <summary>
        /// Asks the app at this path to close, like its X button, so that it can ask about unfinished downloads and save them.
        /// False when it is still open after <paramref name="wait"/>.
        /// </summary>
        public static bool Close(string exe, TimeSpan wait)
        {
            var end = DateTime.UtcNow + wait;
            foreach (var p in Running(exe))
                using (p)
                {
                    try
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit((int)Math.Max(0, (end - DateTime.UtcNow).TotalMilliseconds))) return false;
                    }
                    catch (InvalidOperationException) { /* it has ended already */ }
                    catch (Win32Exception) { return false; } // it runs as administrator
                }
            return true;
        }

        private static Process[] Running(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Where(p =>
        {
            try
            {
                if (string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { /* another user's, or it has just ended */ }
            p.Dispose();
            return false;
        }).ToArray();

        private static void TryDelete(string file)
        {
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { /* in use: at the next start */ }
        }
    }
}
