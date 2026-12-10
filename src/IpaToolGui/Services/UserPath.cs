using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Adds or removes a folder in the current user's PATH (HKCU\Environment), so terminals and
    /// AI agents can run ipatool by name. No admin rights; the machine PATH is never written.
    /// </summary>
    public static class UserPath
    {
        private const string EnvKey = "Environment";
        private const string ValueName = "Path";

        public static bool Contains(string dir)
        {
            var target = Normalize(dir);
            return ReadEntries().Any(e => Normalize(e) == target);
        }

        public static void Add(string dir)
        {
            if (Contains(dir)) return;
            var entries = ReadEntries();
            entries.Add(dir.TrimEnd('\\'));
            Write(entries);
        }

        public static void Remove(string dir)
        {
            var target = Normalize(dir);
            var entries = ReadEntries();
            if (entries.RemoveAll(e => Normalize(e) == target) == 0) return;
            Write(entries);
        }

        /// <summary>
        /// Another <paramref name="exeName"/> found on the machine or user PATH outside <paramref name="ownDir"/>,
        /// which a shell could run instead of ours; null if none.
        /// </summary>
        public static string FindOther(string exeName, string ownDir)
        {
            var own = Normalize(ownDir);
            var machine = Environment.GetEnvironmentVariable(ValueName, EnvironmentVariableTarget.Machine) ?? "";
            foreach (var entry in Split(machine).Concat(ReadEntries()))
            {
                var dir = Normalize(entry);
                if (dir.Length == 0 || dir == own) continue;
                try
                {
                    var candidate = Path.Combine(dir, exeName);
                    if (File.Exists(candidate)) return candidate;
                }
                catch
                {
                    // malformed PATH entry
                }
            }
            return null;
        }

        private static List<string> ReadEntries()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(EnvKey))
            {
                // Keep %VAR% entries unexpanded so writing the value back does not freeze them.
                var raw = key?.GetValue(ValueName, "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                return Split(raw).ToList();
            }
        }

        private static void Write(List<string> entries)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(EnvKey))
            {
                if (entries.Count == 0) key.DeleteValue(ValueName, false);
                else key.SetValue(ValueName, string.Join(";", entries), RegistryValueKind.ExpandString);
            }
            Task.Run(() => BroadcastChange());
        }

        private static IEnumerable<string> Split(string value) =>
            (value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Trim())
                .Where(e => e.Length > 0);

        private static string Normalize(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            var d = Environment.ExpandEnvironmentVariables(dir.Trim().Trim('"')).TrimEnd('\\');
            return d.ToLowerInvariant();
        }

        // Tells Explorer and other top-level windows to reload the environment, so apps started
        // from now on see the new PATH. Shells that are already open keep their old copy.
        private static void BroadcastChange()
        {
            try
            {
                SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, UIntPtr.Zero, EnvKey, 0x0002, 2000, out _);
            }
            catch
            {
                // non-fatal: a sign-out applies it anyway
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam,
            uint flags, uint timeout, out UIntPtr result);
    }
}
