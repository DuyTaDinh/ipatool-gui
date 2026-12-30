using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Puts the `ipatool-gui` command next to ipatool, so the "Start menu and PATH" setting makes it available too.
    /// It is a small console program carried inside this exe; it loads this exe from the path written next to it,
    /// so a moved or updated exe is found again at its next start. The app is a window program, which a terminal
    /// wouldn't wait for, so the command can't be the exe itself.
    /// </summary>
    public static class CliCommand
    {
        public const string ExeName = "ipatool-gui.exe";
        public const string ResourceName = "cli." + ExeName;

        public static string ExePath => Path.Combine(AppPaths.BinDir, ExeName);
        /// <summary>Says where IpaToolGui.exe is. Read by the console program.</summary>
        public static string PathFile => Path.Combine(AppPaths.BinDir, "ipatool-gui.path");

        /// <summary>Where the app was at its last start; null when it never wrote that down.</summary>
        public static string AppExe() => File.Exists(PathFile) ? File.ReadAllText(PathFile).Trim() : null;

        /// <summary>Writes what changed. False when nothing was carried (a build without it) or a file is in use.</summary>
        public static bool Deploy(string appExe)
        {
            byte[] program;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (s == null) return false;
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    program = m.ToArray();
                }
            }

            Directory.CreateDirectory(AppPaths.BinDir);
            // First: the program changes with every release, and can't be replaced while a terminal runs it.
            if (AppExe() != appExe) File.WriteAllText(PathFile, appExe);
            if (!File.Exists(ExePath) || !File.ReadAllBytes(ExePath).SequenceEqual(program))
            {
                // Through a temporary file: a terminal may be starting the old one right now.
                var tmp = ExePath + ".tmp";
                File.WriteAllBytes(tmp, program);
                if (File.Exists(ExePath)) File.Replace(tmp, ExePath, null);
                else File.Move(tmp, ExePath);
            }
            return true;
        }
    }
}
