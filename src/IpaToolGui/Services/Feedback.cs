using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Bug reports and ideas go through the GitHub forms, opened in the browser: the app itself never sends anything.
    /// Issues are public, so <see cref="Redact"/> takes out who the user is before the log is copied.
    /// </summary>
    public static class Feedback
    {
        /// <summary>GitHub refuses an issue of more than 65,536 characters, and the other fields need some of them.</summary>
        public const int MaxLog = 50_000;

        private static readonly string NewIssue = Updater.GuiRepoUrl + "/issues/new?template=";

        public static string IdeaUrl => NewIssue + "feature_request.yml";

        /// <summary>The names are the ids of the fields in .github/ISSUE_TEMPLATE/bug_report.yml.</summary>
        public static string BugUrl(string gui, string ipatool, string windows, string device) =>
            NewIssue + "bug_report.yml" + string.Concat(new[] { ("gui", gui), ("ipatool", ipatool), ("windows", windows), ("device", device) }
                .Where(f => !string.IsNullOrWhiteSpace(f.Item2)).Select(f => "&" + f.Item1 + "=" + Uri.EscapeDataString(f.Item2)));

        /// <summary>For example "Windows 11 25H2 (26200) x64".</summary>
        public static string WindowsVersion()
        {
            var build = Environment.OSVersion.Version.Build;
            string release = null;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    release = key?.GetValue("DisplayVersion") as string;
            }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException) { /* the build says enough */ }
            return $"Windows {(build >= 22000 ? "11" : "10")} {(string.IsNullOrEmpty(release) ? "" : release + " ")}({build}) {(Updater.Arch == "arm64" ? "arm64" : "x64")}";
        }

        private static readonly Regex UserFolder = new Regex(@"\b[A-Z]:[\\/]+Users[\\/]+[^\\/\r\n"":*?<>|]+(?=[\\/])", RegexOptions.IgnoreCase);
        /// <summary>An Apple ID can also be a phone number, so what ipatool was told or answers counts too.</summary>
        private static readonly Regex AppleId = new Regex(@"(?<=\blogin -e |\bemail=)[^\s""]+|[\w.%+-]+@[\w-]+(?:\.[\w-]+)+");
        /// <summary>ipatool prints whose session it is next to the email: the fields of a line are two spaces apart.</summary>
        private static readonly Regex Owner = new Regex(@"(?<=\bname=)\S.*?(?=  |\r|$)");
        private static readonly Regex Udid = new Regex(@"\b(?:[0-9A-F]{8}-[0-9A-F]{16}|[0-9A-F]{40})\b", RegexOptions.IgnoreCase);

        /// <summary>The log without Apple IDs, names, the Windows user name and device IDs. App names stay: a report is about them.</summary>
        /// <param name="ids">The Apple IDs in use.</param>
        /// <param name="names">The names of their owners.</param>
        public static string Redact(string log, IEnumerable<string> ids, IEnumerable<string> names, string profile = null)
        {
            if (string.IsNullOrEmpty(log)) return "";
            profile = profile ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (profile.Length > 3) // not a whole drive
                log = Regex.Replace(log, string.Join(@"[\\/]+", profile.Split('\\').Select(Regex.Escape)) + @"(?![\w.-])", "%USERPROFILE%", RegexOptions.IgnoreCase);
            log = UserFolder.Replace(log, "%USERPROFILE%");

            log = string.Join("\n", log.Split('\n').Select(l => l.Contains(" email=") ? Owner.Replace(l, "<name>") : l));

            // Numbered, so that a report about several Apple IDs still shows which is which.
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string Number(Match m) => seen.TryGetValue(m.Value, out var known) ? known : seen[m.Value] = "<Apple ID " + (seen.Count + 1) + ">";
            log = AppleId.Replace(log, Number);
            foreach (var id in Whole(ids)) log = Regex.Replace(log, id, Number, RegexOptions.IgnoreCase);
            foreach (var name in Whole(names)) log = Regex.Replace(log, name, "<name>");
            return Udid.Replace(log, "<device>");
        }

        /// <summary>Patterns that find these texts, but not inside a longer word.</summary>
        private static IEnumerable<string> Whole(IEnumerable<string> texts) =>
            texts.Where(t => t != null && t.Trim().Length > 1).Select(t => t.Trim()).Distinct().OrderByDescending(t => t.Length)
                .Select(t => @"(?<!\w)" + Regex.Escape(t) + @"(?!\w)");

        /// <summary>The newest part of a long log, from the start of a line.</summary>
        public static string Tail(string log, int max = MaxLog)
        {
            if (log.Length <= max) return log;
            var start = log.IndexOf('\n', log.Length - max);
            return "[...]" + Environment.NewLine + log.Substring(start < 0 ? log.Length - max : start + 1);
        }
    }
}
