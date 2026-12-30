using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace IpaToolGui.Services
{
    /// <summary>
    /// A shortcut in the current user's Start menu (no admin, no registry), so Windows Search finds the app.
    /// The app is portable, so the shortcut follows the exe: <see cref="Refresh"/> repoints it after a move.
    /// </summary>
    public static class StartMenuShortcut
    {
        public static string LinkPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), "IPA Tool GUI.lnk");

        private static string ExePath => Assembly.GetExecutingAssembly().Location;

        public static bool Exists => File.Exists(LinkPath);

        public static void Create()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LinkPath));
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object link = null;
            try
            {
                link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { LinkPath });
                var t = link.GetType();
                t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { ExePath });
                t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(ExePath) });
                t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { ExePath + ",0" });
                t.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "App Store IPA downloader (ipatool GUI)" });
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                Marshal.FinalReleaseComObject(shell);
            }
        }

        public static void Remove()
        {
            if (File.Exists(LinkPath)) File.Delete(LinkPath);
        }

        /// <summary>Repoints an existing shortcut at this exe when it was moved. Returns true if it changed.</summary>
        public static bool Refresh()
        {
            if (!Exists || string.Equals(Target(), ExePath, StringComparison.OrdinalIgnoreCase)) return false;
            Create();
            return true;
        }

        /// <summary>The exe it starts. Only call this when it <see cref="Exists"/>.</summary>
        public static string Target()
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object link = null;
            try
            {
                link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { LinkPath });
                return link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string;
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
