using System;
using System.IO;
using System.Reflection;

namespace IpaToolGui.Cli
{
    /// <summary>
    /// The `ipatool-gui` command. IPA Tool GUI writes this program into its bin folder (on the user's PATH when that
    /// setting is on) with a file that says where IpaToolGui.exe is. All the work is done by the CliMain class in that
    /// exe, so this program stays the same from one release to the next (only its version number changes).
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            var bin = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string gui = null;
            try { gui = File.ReadAllText(Path.Combine(bin, "ipatool-gui.path")).Trim(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { /* reported below */ }
            if (string.IsNullOrEmpty(gui) || !File.Exists(gui))
            {
                Console.Error.WriteLine("ipatool-gui: IpaToolGui.exe isn't where it was. Open IPA Tool GUI once, then run this again.");
                return 3;
            }

            // The app's data folder is the one this program lies in, also for a trial copy in another folder.
            Environment.SetEnvironmentVariable("IPATOOLGUI_DATA", Path.GetDirectoryName(bin));

            MethodInfo run;
            try
            {
                // Unsafe: a downloaded exe is marked as coming from the internet, which a normal load refuses.
                run = Assembly.UnsafeLoadFrom(gui).GetType("IpaToolGui.Cli.CliMain", true).GetMethod("Run", new[] { typeof(string[]) });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ipatool-gui: " + gui + " can't be used (" + ex.Message + "). Update IPA Tool GUI and open it once.");
                return 3;
            }

            try { return (int)run.Invoke(null, new object[] { args }); }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                Console.Error.WriteLine("ipatool-gui: " + ex.InnerException);
                return 1;
            }
        }
    }
}
