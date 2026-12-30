using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>Bug reports are public: what is copied for them must not say who the user is.</summary>
    [TestClass]
    public class FeedbackTests
    {
        private static string Redact(string log, string[] ids = null, string[] names = null) =>
            Feedback.Redact(log, ids ?? new string[0], names ?? new string[0], @"D:\Profiles\Jane.Doe");

        [DataTestMethod]
        [DataRow("INF  name=Jane Doe  email=jane.doe+store@mail.example.com  success=true", "INF  name=<name>  email=<Apple ID 1>  success=true")]
        [DataRow("INF  email=+84912345678  name=Jane Doe", "INF  email=<Apple ID 1>  name=<name>")]
        [DataRow("> ipatool auth login -e +84912345678 -p ••••", "> ipatool auth login -e <Apple ID 1> -p ••••")]
        [DataRow(@"app data: d:\profiles\jane.doe\AppData\Local\IpaToolGui", @"app data: %USERPROFILE%\AppData\Local\IpaToolGui")]
        [DataRow(@"{""path"":""D:\\Profiles\\Jane.Doe\\Downloads""}", @"{""path"":""%USERPROFILE%\\Downloads""}")]
        [DataRow(@"open C:\Users\Jane Doe\a.ipa: file C:/Users/jane/b.ipa", @"open %USERPROFILE%\a.ipa: file %USERPROFILE%/b.ipa")]
        [DataRow("device 00008120-000A1B2C3D4E5F60 and a94a8fe5ccb19ba61c4c0873d391e987982fbbd3", "device <device> and <device>")]
        public void The_log_does_not_say_who_the_user_is(string line, string expected) => Assert.AreEqual(expected, Redact(line));

        [TestMethod]
        public void What_a_report_is_about_stays()
        {
            const string log = "[10:00:00] > ipatool download -b com.example.alpha -o D:\\Apps\\Alpha.ipa\r\n[10:00:01] INF  name=Alpha  bundleID=com.example.alpha  version=2.0\r\n[10:00:02] ERR  error=license is missing\r\n";
            Assert.AreEqual(log, Redact(log, new[] { "a@example.com", null }, new[] { "Al", "", null }));
        }

        [TestMethod]
        public void Several_Apple_IDs_can_still_be_told_apart()
        {
            Assert.AreEqual("<Apple ID 1>, <Apple ID 2>, <Apple ID 1>, <Apple ID 3>, <name>",
                Redact("one@example.com, two@example.com, One@Example.com, +84912345678, Jane Doe", new[] { "one@example.com", "+84912345678" }, new[] { "Jane Doe" }));
        }

        [TestMethod]
        public void A_long_log_keeps_its_end_and_whole_lines()
        {
            var log = string.Concat(Enumerable.Range(0, 20_000).Select(i => "line " + i + "\r\n"));
            var tail = Feedback.Tail(log);
            Assert.IsTrue(tail.Length <= Feedback.MaxLog + 10);
            StringAssert.Matches(tail, new Regex(@"^\[\.\.\.\]\r\nline \d+\r\n"));
            StringAssert.EndsWith(tail, "line 19999\r\n");
            Assert.AreEqual("short", Feedback.Tail("short"));
        }

        [TestMethod]
        public void The_links_fit_the_forms_in_the_repository()
        {
            var root = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, ".github"))) root = root.Parent;
            Assert.IsNotNull(root, "the tests run inside the repository");
            var forms = Path.Combine(root.FullName, ".github", "ISSUE_TEMPLATE");

            var url = Feedback.BugUrl("1.3.0", "2.8.3", "Windows 11 & more", "iPhone 15, iOS 18.2");
            StringAssert.EndsWith(url, "&gui=1.3.0&ipatool=2.8.3&windows=Windows%2011%20%26%20more&device=iPhone%2015%2C%20iOS%2018.2");
            var ids = Regex.Matches(File.ReadAllText(Path.Combine(forms, "bug_report.yml")), @"^\s+id: (\w+)", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            foreach (Match field in Regex.Matches(url, @"&(\w+)=")) CollectionAssert.Contains(ids, field.Groups[1].Value);
            foreach (var link in new[] { url, Feedback.IdeaUrl }) Assert.IsTrue(File.Exists(Path.Combine(forms, Regex.Match(link, @"template=([\w.]+)").Groups[1].Value)), link);

            StringAssert.EndsWith(Feedback.BugUrl("1.3.0", null, "", null), "&gui=1.3.0", "what isn't known is left out");
            StringAssert.Matches(Feedback.WindowsVersion(), new Regex(@"^Windows 1[01] (\w+ )?\(\d{5}\) (x64|arm64)$"));
        }

        [TestMethod]
        public void The_buttons_open_the_form_and_copy_a_clean_log()
        {
            new MainWindowTests().Open_owned_apps_with_phone_A();
            Do(() => MainWindowTests.Invoke("AppendLog", "INF  name=Demo User  email=demo@example.com  phone=" + MainWindowTests.PhoneA));

            foreach (var (page, button) in new[] { ("NavLog", "LogReportButton"), ("NavSettings", "ReportBugButton") })
            {
                Launched.Clear();
                Copied.Clear();
                Open(page);
                Until(() => Visible(button), button + " is there"); // a page is laid out when it is opened for the first time
                Click(button);
                StringAssert.Contains(Launched.Single(), "template=bug_report.yml&gui=");
                StringAssert.Contains(Launched.Single(), "&ipatool=2.8.3&");
                StringAssert.EndsWith(Launched.Single(), "&device=iPhone%2015%2C%20iOS%2018.2");
                var log = Copied.Single();
                StringAssert.Contains(log, "name=<name>  email=<Apple ID 1>  phone=<device>");
                foreach (var secret in new[] { "demo@", "Demo User", MainWindowTests.PhoneA, Environment.UserName + "\\" })
                    Assert.IsTrue(log.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0, secret + " is in:\n" + log);
                Assert.AreEqual(Loc.T("toast_report"), Text("ToastText"));
            }

            Launched.Clear();
            Copied.Clear();
            Click("SuggestIdeaButton");
            Assert.AreEqual(Feedback.IdeaUrl, Launched.Single());
            Assert.AreEqual(0, Copied.Count, "an idea needs no log");

            Do(() => MainWindowTests.Invoke("CopyLog_Click", null, null));
            Assert.IsFalse(Copied.Single().Contains("demo@"), "the log is also pasted by hand");
        }

        [TestMethod]
        public void The_form_opens_although_the_clipboard_is_in_use()
        {
            new MainWindowTests().Open_owned_apps_with_phone_A();
            var before = MainWindow.SetClipboard;
            MainWindow.SetClipboard = text => throw new System.Runtime.InteropServices.COMException("CLIPBRD_E_CANT_OPEN");
            try
            {
                Launched.Clear();
                Open("NavLog");
                Do(() => MainWindowTests.Invoke("AppendLog", "something"));
                Click("LogReportButton");
                Assert.AreEqual(1, Launched.Count);
                Assert.AreEqual(Loc.T("toast_clipboard"), Text("ToastText"));
            }
            finally { MainWindow.SetClipboard = before; }
        }
    }
}
