using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using IpaToolGui.Cli;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The `ipatool-gui` command: sessions without passphrases, and the device over the cable.</summary>
    [TestClass]
    public class CliTests
    {
        private readonly MainWindowTests _base = new MainWindowTests();

        [TestInitialize]
        public void Start() => _base.Open_owned_apps_with_phone_A();

        [TestCleanup]
        public void End()
        {
            Driver.Phones = new[] { PhoneA };
            _base.Clear_the_queue();
        }

        internal static (int Code, string Out, string Err) Cli(params string[] args)
        {
            var output = new StringWriter();
            var error = new StringWriter();
            var code = CliMain.Run(args, output, error);
            return (code, output.ToString(), error.ToString());
        }

        private static Dictionary<string, object> JsonOf(string text) => Json.ParseObject(text.Trim()) ?? throw new AssertFailedException("not JSON: " + text);
        private static Dictionary<string, object>[] Items(Dictionary<string, object> json, string key) => ((object[])json[key]).Cast<Dictionary<string, object>>().ToArray();
        private static string[] Log => File.Exists(CommandLog) ? File.ReadAllLines(CommandLog) : new string[0];

        private static string Ipa(string name, string content)
        {
            var path = Path.Combine(Downloads, name);
            File.WriteAllText(path, content);
            return path;
        }

        [TestMethod]
        public void Help_and_wrong_usage()
        {
            var r = Cli();
            Assert.AreEqual(0, r.Code);
            StringAssert.Contains(r.Out, "ipatool-gui run [--account EMAIL]");
            Assert.AreEqual(2, Cli("frobnicate").Code);
            Assert.AreEqual(2, Cli("devices", "--extra").Code);
        }

        [TestMethod]
        public void Accounts_says_which_Apple_ID_is_in_use()
        {
            var r = Cli("accounts", "--json");
            Assert.AreEqual(0, r.Code, r.Err);
            var account = Items(JsonOf(r.Out), "accounts").Single();
            Assert.AreEqual("demo@example.com", account["email"]);
            Assert.AreEqual(true, account["inUse"]);
            Assert.AreEqual(true, account["plainIpatool"]);
            StringAssert.StartsWith(Cli("accounts").Out, "* demo@example.com");
        }

        [TestMethod]
        public void Run_passes_ipatool_its_output_and_exit_code_with_the_session_of_the_Apple_ID_in_use()
        {
            File.Delete(CommandLog);
            var r = Cli("run", "--", "search", "beta", "--limit", "1", "--format", "json");
            Assert.AreEqual(0, r.Code, r.Err);
            StringAssert.Contains(r.Out, "com.example.beta");
            CollectionAssert.AreEqual(new[] { "home auth info", "home search" }, Log, "ipatool's own folder, as the window uses it, after asking who is there");

            // The environment is left as the window leaves it for the first Apple ID, or the two would use different folders.
            Environment.SetEnvironmentVariable("XDG_STATE_HOME", Path.Combine(Data, "xdg"));
            try { Assert.AreEqual(0, Cli("run", "--", "search", "beta").Code); }
            finally { Environment.SetEnvironmentVariable("XDG_STATE_HOME", null); }
            Assert.AreEqual("home search XDG", Log.Last());

            r = Cli("run", "list-versions", "-i", "1"); // "--" may be left out
            Assert.AreNotEqual(2, r.Code, r.Err);
        }

        [TestMethod]
        public void Run_refuses_what_belongs_to_the_window()
        {
            File.Delete(CommandLog);
            var r = Cli("run", "--", "auth", "login", "-e", "demo@example.com", "-p", "x");
            Assert.AreEqual(2, r.Code);
            StringAssert.Contains(r.Err, "sign in and out in IPA Tool GUI");
            Assert.AreEqual(2, Cli("run", "--", "auth", "revoke").Code);
            Assert.AreEqual(2, Cli("run", "--", "search", "x", "--keychain-passphrase", "guess").Code);
            Assert.AreEqual(2, Cli("run", "--", "--format", "json", "auth", "login", "-e", "demo@example.com").Code, "also after a global flag");
            Assert.AreEqual(2, Cli("run", "--", "--verbose", "auth", "revoke").Code);
            r = Cli("run", "--account", "nobody@example.com", "--", "search", "x");
            Assert.AreEqual(2, r.Code);
            StringAssert.Contains(r.Err, "Signed in: demo@example.com.");
            Assert.AreEqual(0, Log.Length, "ipatool never ran");
        }

        [TestMethod]
        public void Run_does_nothing_when_a_terminal_signed_in_another_Apple_ID_in_the_shared_folder()
        {
            File.Delete(CommandLog);
            var before = File.ReadAllLines(DefaultSession);
            File.WriteAllLines(DefaultSession, new[] { "Two", "two@example.com", "*" }); // plain `ipatool auth login`
            try
            {
                var r = Cli("run", "--account", "demo@example.com", "--", "download", "-i", "99000000102", "-o", Downloads);
                Assert.AreEqual(1, r.Code);
                StringAssert.Contains(r.Err, "the folder of demo@example.com is signed in to two@example.com now");
                CollectionAssert.AreEqual(new[] { "home auth info" }, Log, "only asked who is there");
            }
            finally { File.WriteAllLines(DefaultSession, before); }
        }

        [TestMethod]
        public void Devices_lists_the_phone_on_the_cable()
        {
            var r = Cli("devices", "--json");
            Assert.AreEqual(0, r.Code, r.Err);
            var phone = Items(JsonOf(r.Out), "devices").Single();
            Assert.AreEqual(PhoneA, phone["udid"]);
            Assert.AreEqual("Demo’s iPhone", phone["name"]);
            Assert.AreEqual("iPhone", phone["kind"]);
            Assert.AreEqual("ready", phone["status"]);

            Driver.Phones = new string[0];
            StringAssert.StartsWith(Cli("devices").Out, "No iPhone or iPad is connected");
        }

        [TestMethod]
        public void Install_updates_an_app_that_is_there_and_reports_a_refusal()
        {
            var file = Ipa("com.example.alpha_99000000101_2.0.ipa", "\ncom.example.alpha|Alpha|2.0");
            var r = Cli("install", file, "--json");
            Assert.AreEqual(0, r.Code, r.Err);
            var result = JsonOf(r.Out);
            Assert.AreEqual(true, result["ok"]);
            Assert.AreEqual(true, result["updated"], "Alpha is on the phone: updated, keeping its data");
            StringAssert.StartsWith(File.ReadAllLines(InstallLog).Last(), PhoneA + " "); // under an ASCII name: the folder isn't

            r = Cli("install", Ipa("theirs.ipa", "other-account"));
            Assert.AreEqual(1, r.Code);
            StringAssert.Contains(r.Err, "refused the app's signature");
            Assert.AreEqual(2, Cli("install", Path.Combine(Downloads, "missing.ipa")).Code);
        }

        [TestMethod]
        public void Install_asks_which_device_when_there_are_two()
        {
            Driver.Phones = new[] { PhoneB, PhoneA };
            var file = Ipa("mine.ipa", "");
            var r = Cli("install", file);
            Assert.AreEqual(2, r.Code);
            StringAssert.Contains(r.Err, "--device");
            r = Cli("install", file, "--device", PhoneA.Substring(0, 16)); // the start of the ID is enough
            Assert.AreEqual(0, r.Code, r.Err);
            StringAssert.StartsWith(File.ReadAllLines(InstallLog).Last(), PhoneA + " ");
        }

        /// <summary>The real thing: the program the window put in its bin folder, in a process of its own.</summary>
        [TestMethod]
        public void The_window_puts_the_command_in_place_and_it_finds_the_app()
        {
            var exe = Path.Combine(Data, "bin", "ipatool-gui.exe");
            Assert.IsTrue(File.Exists(exe));
            Assert.AreEqual(typeof(MainWindow).Assembly.Location, File.ReadAllText(Path.Combine(Data, "bin", "ipatool-gui.path")).Trim());

            var psi = new ProcessStartInfo(exe, "devices --json")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            psi.EnvironmentVariables.Remove("IPATOOLGUI_DATA"); // it finds the data folder by itself
            using (var p = Process.Start(psi))
            {
                var output = p.StandardOutput.ReadToEnd();
                var error = p.StandardError.ReadToEnd();
                Assert.IsTrue(p.WaitForExit(30000));
                Assert.AreEqual(0, p.ExitCode, error);
                Assert.AreEqual("Demo’s iPhone", Items(JsonOf(output), "devices").Single()["name"], "UTF-8 when it is read by a program");
            }

            // run as a terminal starts it: ipatool writes to the same output, and a literal "--" in its arguments changes nothing.
            psi.Arguments = "run -- search beta --limit 1 --format json --";
            using (var p = Process.Start(psi))
            {
                var output = p.StandardOutput.ReadToEnd();
                var error = p.StandardError.ReadToEnd();
                Assert.IsTrue(p.WaitForExit(30000));
                Assert.AreEqual(0, p.ExitCode, error);
                StringAssert.Contains(output, "com.example.beta");
            }

            File.WriteAllText(Path.Combine(Data, "bin", "ipatool-gui.path"), Path.Combine(Data, "moved.exe"));
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(exe, "devices") { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true }))
                {
                    StringAssert.Contains(p.StandardError.ReadToEnd(), "Open IPA Tool GUI once");
                    p.WaitForExit();
                    Assert.AreEqual(3, p.ExitCode);
                }
            }
            finally
            {
                CliCommand.Deploy(typeof(MainWindow).Assembly.Location);
            }
        }
    }
}
