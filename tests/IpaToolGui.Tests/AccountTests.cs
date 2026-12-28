using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>
    /// Several Apple IDs. Above all: no session is lost, replaced or used for another account. The stand-in ipatool keeps
    /// its session per folder like the real one, and its log says which folder every command used.
    /// </summary>
    [TestClass]
    public class AccountTests
    {
        private const string Demo = "demo@example.com", Two = "two@example.com";
        private readonly MainWindowTests _base = new MainWindowTests();
        private string _apps;

        private static AccountStore Store => (AccountStore)Field("_accounts");
        private static AppSettings Settings => (AppSettings)Field("_settings");
        private static string AccountsDir => Path.Combine(Data, "accounts");
        private static string[] Folders => Directory.Exists(AccountsDir) ? Directory.GetDirectories(AccountsDir).Select(Path.GetFileName).ToArray() : new string[0];
        private static string[] Log => File.Exists(CommandLog) ? File.ReadAllLines(CommandLog) : new string[0];
        private static string[] LogOf(string command) => Log.Where(l => l.Contains(" " + command)).Select(l => l.Split(' ')[0]).ToArray();
        private static DownloadJob JobOf(string bundle) => Get(() => Jobs.First(j => j.App.BundleId == "com.example." + bundle));
        private static string States() => string.Join(" | ", Jobs.Select(j => j.App.BundleText + ": " + j.State + "/" + j.Install + " " + j.StatusText));

        [TestInitialize]
        public void Start_with_one_Apple_ID()
        {
            _base.Open_owned_apps_with_phone_A();
            _apps = File.ReadAllText(AppsFile, Encoding.UTF8);
            File.WriteAllText(AppsFile, _apps + @"
99000000201|com.example.foreign|Foreign|1.0||only:two@example.com
99000000202|com.example.signed|Signed|1.0||signed:two@example.com", Encoding.UTF8);
            File.Delete(CommandLog);
        }

        [TestCleanup]
        public void Back_to_one_Apple_ID()
        {
            foreach (var f in Directory.GetFiles(Data, "expired-*").Concat(Directory.GetFiles(Data, "hold-*")).Concat(Directory.GetFiles(Data, "ignore-home"))) File.Delete(f);
            File.WriteAllText(AppsFile, _apps, Encoding.UTF8);
            Do(() => Invoke("LoginClose_Click", null, null));
            Do(() => Invoke("CancelQueued", new Func<DownloadJob, bool>(j => true)));
            _base.Clear_the_queue();
            foreach (var other in Get(() => Store.All.Where(a => !a.IsDefault).ToList())) SignOut(other);
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSession));
            File.WriteAllLines(DefaultSession, new[] { "Demo User", Demo, "*" });
            Refresh();
            Open("NavPurchases");
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "no list is being loaded");
            Await(() => Call("LoadPurchasesAsync"));
            Assert.AreEqual(8, Get(() => Owned.Count()), "the list of the first Apple ID is as before");
            Assert.AreEqual(Demo, Get(() => Store.All.Single().Email));
            Assert.AreEqual(0, Folders.Length, "no folder is left behind");
        }

        private static string AppsFile => Path.Combine(Data, "fake-apps.txt");

        // ------------------------------------------------------------------ what a user does

        private static void Await(Func<Task> action)
        {
            Task task = null;
            Do(() => task = action());
            Until(() => task.IsCompleted, "it is done");
            task.GetAwaiter().GetResult();
        }

        private static Task Call(string method, params object[] args) =>
            (Task)typeof(MainWindow).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(Window, args);

        private static void Refresh() => Await(() => Call("RefreshAccountsAsync"));
        private static void SignOut(Account account) => Await(() => Call("SignOutAsync", account));
        private static void Use(string email) => Do(() => Invoke("Use", Store.Find(email)));

        /// <summary>Fills in the sign-in window and submits it; doesn't wait for the result.</summary>
        private static void Submit(string email, string password = "right", bool add = true)
        {
            Do(() =>
            {
                Invoke("ShowLogin", null, add);
                Named<TextBox>("LoginEmail").Text = email;
                Named<PasswordBox>("LoginPassword").Password = password;
            });
            Click("LoginSubmit");
        }

        private static Account SignIn(string email, bool add = true)
        {
            Submit(email, add: add);
            Until(() => !Named<Grid>("LoginOverlay").IsVisible, "signed in as " + email, () => Named<TextBox>("LoginErrorText").Text);
            return Get(() => Store.Active);
        }

        private static string LoginError()
        {
            Until(() => Named<Border>("LoginErrorBox").IsVisible, "the sign-in window shows an error");
            return Get(() => Named<TextBox>("LoginErrorText").Text);
        }

        private static DownloadJob Download(string name, long id)
        {
            Do(() => Invoke("EnqueueDownload", new AppItem { Id = id, BundleId = "com.example." + name, Name = name }, null, "latest", false));
            return Get(() => JobOf(name));
        }

        private sealed class Flagged : IDisposable
        {
            private readonly string _file;
            public Flagged(string name) => File.WriteAllText(_file = Path.Combine(Data, name), "");
            public void Dispose() => File.Delete(_file);
        }

        // ------------------------------------------------------------------ adding and switching

        [TestMethod]
        public void A_second_Apple_ID_gets_a_folder_and_a_key_of_its_own()
        {
            var before = File.ReadAllText(DefaultSession);
            Environment.SetEnvironmentVariable("XDG_STATE_HOME", Path.Combine(Data, "xdg"));
            Account two;
            try
            {
                two = SignIn(Two);
                Refresh();
            }
            finally { Environment.SetEnvironmentVariable("XDG_STATE_HOME", null); }

            Assert.AreEqual(Two, Text("AccountEmail"));
            Assert.AreEqual("Name of two", Text("AccountName"));
            CollectionAssert.AreEqual(new[] { Demo, Two }, Get(() => Store.All.Select(a => a.Email).ToArray()));
            Assert.AreEqual(before, File.ReadAllText(DefaultSession), "the first session is untouched");
            CollectionAssert.AreEqual(new[] { two.Id }, Folders);
            Assert.AreNotEqual(Settings.GetPassphrase(), File.ReadAllLines(two.SessionFile)[2], "the key that users copy to a terminal doesn't open it");
            Assert.IsTrue(Log.Where(l => l.StartsWith(two.Id)).All(l => !l.Contains("XDG")), "its folder counts, whatever the user has set");
            Assert.IsTrue(Log.Any(l => l.StartsWith("home ") && l.Contains("XDG")), "ipatool's own folder is found the way a terminal finds it");
            Assert.IsFalse(File.ReadAllText(Path.Combine(Data, "accounts.json")).Contains(File.ReadAllLines(two.SessionFile)[2]));
        }

        [TestMethod]
        public void The_code_from_Apple_is_used_in_the_folder_of_the_first_step()
        {
            Submit("2fa@example.com");
            Until(() => Named<StackPanel>("Login2faPanel").IsVisible, "the code is asked for");
            CollectionAssert.AreEqual(new[] { Demo }, Get(() => Store.All.Select(a => a.Email).ToArray()), "not signed in yet");
            Do(() => Named<TextBox>("Login2faCode").Text = "123456");
            Click("LoginSubmit");
            Until(() => !Named<Grid>("LoginOverlay").IsVisible, "signed in");
            Assert.AreEqual("2fa@example.com", Text("AccountEmail"));
            var logins = LogOf("auth login");
            Assert.AreEqual(2, logins.Length);
            Assert.AreEqual(logins[0], logins[1]);
        }

        [TestMethod]
        public void A_sign_in_that_fails_or_is_given_up_leaves_nothing_behind()
        {
            var before = File.ReadAllText(DefaultSession);
            void Nothing(string when)
            {
                Until(() => Folders.Length == 0, "the folder is gone " + when);
                Assert.AreEqual(1, Get(() => Store.All.Count));
                Assert.AreEqual(Demo, Text("AccountEmail"));
                Assert.AreEqual(before, File.ReadAllText(DefaultSession));
            }

            Submit(Two, "wrong");
            StringAssert.StartsWith(LoginError(), "Apple didn't accept this Apple ID or password.");
            Do(() => Invoke("LoginClose_Click", null, null));
            Nothing("after a wrong password");

            Submit("2fa@example.com");
            Until(() => Named<StackPanel>("Login2faPanel").IsVisible, "the code is asked for");
            Do(() => Invoke("LoginClose_Click", null, null));
            Nothing("after closing at the code");

            using (new Flagged("hold-login"))
            {
                Submit(Two);
                Until(() => LogOf("auth login").Length == 3, "ipatool is signing in");
                Do(() => Invoke("LoginClose_Click", null, null));
                Nothing("after cancelling");
                Submit(Two); // the cancelled one must not disturb this one
            }
            Until(() => !Named<Grid>("LoginOverlay").IsVisible, "signed in");
            Assert.AreEqual(Two, Text("AccountEmail"));
        }

        [TestMethod]
        public void Every_Apple_ID_is_listed_once()
        {
            var two = SignIn(Two);
            SignIn("TWO@example.com");
            Assert.AreEqual(2, Get(() => Store.All.Count));
            Assert.AreSame(two, Get(() => Store.Active));

            var id = two.Id;
            File.AppendAllText(two.SessionFile, "dead\n"); // Apple has ended the session, and nobody has noticed yet
            SignIn("alias-two@example.com"); // Apple says that this is two@example.com
            Assert.AreEqual(2, Get(() => Store.All.Count));
            Assert.AreNotEqual(id, two.Id, "the session that was just made is the one that works");
            CollectionAssert.AreEqual(new[] { two.Id }, Folders);
            Assert.AreSame(two, Get(() => Store.Active));
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "its apps are loaded");
            Assert.IsFalse(Get(() => two.Expired));
        }

        [TestMethod]
        public void A_download_that_is_running_keeps_its_folder_when_the_session_moves()
        {
            var two = SignIn(Two);
            var old = two.Id;
            using (new Flagged("hold-download"))
            {
                Download("beta", 99000000102);
                Until(() => JobOf("beta").State == JobState.Running, "Beta is being downloaded", States);
                SignIn("alias-two@example.com");
                Assert.AreEqual(2, Folders.Length, "not pulled away under it");
            }
            Until(() => JobOf("beta").State == JobState.Done, "Beta is downloaded", States);
            Assert.IsTrue(Directory.Exists(Path.Combine(AccountsDir, old)));
            Assert.AreEqual(0, AccountStore.Load().LostFolders().Count(a => a.Id != old), "the next start finds it");
            Directory.Delete(Path.Combine(AccountsDir, old), true);
        }

        [TestMethod]
        public void The_store_country_belongs_to_the_Apple_ID()
        {
            Do(() =>
            {
                Invoke("ShowLogin", null, true);
                var box = Named<ComboBox>("LoginCountryBox");
                Assert.AreEqual("us", ((StoreCountry)box.SelectedItem).Value, "starts with the one in use");
                box.SelectedItem = ((IEnumerable<StoreCountry>)box.ItemsSource).Single(s => s.Value == "jp");
                Named<TextBox>("LoginEmail").Text = Two;
                Named<PasswordBox>("LoginPassword").Password = "right";
            });
            Click("LoginSubmit");
            Until(() => !Named<Grid>("LoginOverlay").IsVisible, "signed in");
            string Picked() => Get(() => ((StoreCountry)Named<ComboBox>("SearchCountryBox").SelectedItem).Value);
            Assert.AreEqual("jp", Picked());
            Use(Demo);
            Assert.AreEqual("us", Picked());
            Assert.AreEqual("us", Settings.Country);
            Use(Two);
            Assert.AreEqual("jp", Picked());
            Use(Demo);
        }

        [TestMethod]
        public void Switching_changes_the_lists_and_leaves_no_app_ticked()
        {
            Do(() => Owned.First().IsSelected = true);
            SignIn(Two);
            Until(() => Owned.Count() == 10 && Named<Button>("PurchaseLoadButton").IsEnabled, "the apps of the second Apple ID are loaded");
            Assert.AreEqual(0, Get(() => Owned.Count(a => a.IsSelected)));
            Do(() => Invoke("ToggleFavorite", Owned.First()));
            Assert.IsTrue(Get(() => Owned.First().IsFavorite));
            Use(Demo);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "loaded");
            Assert.IsFalse(Get(() => Owned.First().IsFavorite), "favorites are kept apart");
            Assert.AreEqual(2, Directory.GetDirectories(Path.Combine(Data, "purchases")).Length, "one cached list per Apple ID");
            Use(Two);
            Do(() => Invoke("ToggleFavorite", Owned.First()));
        }

        // ------------------------------------------------------------------ an ipatool that can't do it

        [TestMethod]
        public void An_ipatool_that_ignores_the_folder_can_not_replace_the_first_session()
        {
            var before = File.ReadAllText(DefaultSession);
            using (new Flagged("ignore-home"))
            {
                Submit(Two);
                StringAssert.StartsWith(LoginError(), "This version of ipatool doesn't keep several Apple IDs apart");
                Assert.AreEqual(0, LogOf("auth login").Length, "it didn't even try");
                Do(() => Invoke("LoginClose_Click", null, null));
            }
            Assert.AreEqual(before, File.ReadAllText(DefaultSession));
            Assert.AreEqual(0, Folders.Length);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Signing_in_again_with_such_an_ipatool_keeps_the_first_session(bool atTheCode)
        {
            SignIn(Demo, add: false); // a real passphrase, which doesn't open with the key of another account
            var two = atTheCode ? null : SignIn(Two);
            var before = File.ReadAllText(DefaultSession);
            if (atTheCode)
            {
                Submit("2fa@example.com");
                Until(() => Named<StackPanel>("Login2faPanel").IsVisible, "the code is asked for");
            }
            using (new Flagged("ignore-home")) // ipatool has been updated
            {
                if (atTheCode)
                {
                    Do(() => Named<TextBox>("Login2faCode").Text = "123456");
                    Click("LoginSubmit");
                }
                else
                {
                    Refresh();
                    StringAssert.StartsWith(Text("ToastText"), "This version of ipatool doesn't keep several Apple IDs apart");
                    Assert.IsTrue(Get(() => two.Expired));
                    Submit(Two);
                }
                StringAssert.StartsWith(LoginError(), "This version of ipatool doesn't keep several Apple IDs apart");
                Do(() => Invoke("LoginClose_Click", null, null));
            }
            Assert.AreEqual(before, File.ReadAllText(DefaultSession));
            if (two == null) return;
            Refresh();
            Assert.IsFalse(Get(() => two.Expired), "it works again with the next ipatool");
        }

        [TestMethod]
        public void An_update_of_ipatool_that_ignores_the_folder_costs_no_session()
        {
            var two = SignIn(Two);
            var sessions = File.ReadAllText(DefaultSession) + File.ReadAllText(two.SessionFile);
            using (new Flagged("ignore-home"))
            {
                Refresh();
                Assert.IsTrue(Get(() => two.Expired), "it can't be used now");
                CollectionAssert.AreEqual(new[] { Demo, Two }, Get(() => Store.All.Select(a => a.Email).ToArray()));
                SignOut(two); // deletes its folder only: `auth revoke` would sign out the first Apple ID
                Assert.AreEqual(0, LogOf("auth revoke").Length);
                Assert.IsTrue(File.Exists(DefaultSession));
            }
            Assert.IsTrue(sessions.StartsWith(File.ReadAllText(DefaultSession)));
        }

        // ------------------------------------------------------------------ downloads

        [TestMethod]
        public void A_download_keeps_the_Apple_ID_it_was_started_with()
        {
            var two = SignIn(Two);
            Use(Demo);
            using (new Flagged("hold-download"))
            {
                Download("theta", 99000000108);
                Download("zeta", 99000000106); // waits
                Until(() => JobOf("theta").State == JobState.Running, "Theta is being downloaded", States);
                Use(Two);
                Download("beta", 99000000102);
            }
            Until(() => Jobs.All(j => j.State == JobState.Done), "all are downloaded", States);
            CollectionAssert.AreEqual(new[] { "home", "home", two.Id }, LogOf("download"));
            Assert.AreEqual(Demo, JobOf("zeta").Account);
            StringAssert.EndsWith(Get(() => JobOf("beta").Detail), Two, "the row says which one it is for");
        }

        [TestMethod]
        public void A_download_never_runs_with_an_Apple_ID_that_a_terminal_signed_in_meanwhile()
        {
            Download("zeta", 99000000106);
            Until(() => JobOf("zeta").State == JobState.Done, "the first one is downloaded", States);
            File.Delete(CommandLog);

            File.WriteAllLines(DefaultSession, new[] { "Two", Two, "*" }); // `ipatool auth login` in a terminal
            Download("beta", 99000000102);
            Until(() => JobOf("beta").State == JobState.Failed, "it stops", States);
            Assert.AreEqual(0, LogOf("download").Length, "nothing was downloaded, or licensed, with the other Apple ID");
            StringAssert.Contains(Get(() => JobOf("beta").StatusText), "a terminal has signed in to two@example.com in the folder that demo@example.com used");
            Until(() => Store.Default?.Email == Two, "the list says who is signed in there now");
        }

        [TestMethod]
        public void An_expired_session_holds_its_downloads_until_the_next_sign_in()
        {
            using (new Flagged("expired-" + Demo))
            {
                Download("beta", 99000000102);
                Download("theta", 99000000108);
                Until(() => Store.Active.Expired && !Flag("_queueRunning"), "the end of the session is noticed", States);
                Assert.IsTrue(Get(() => Jobs.All(j => j.State == JobState.Queued && j.StatusText == "Waiting until you sign in to demo@example.com again.")), Get(States));
                Assert.AreEqual(1, LogOf("download").Length, "one failure is enough");
                Assert.AreEqual("The session of demo@example.com has ended. Please sign in again.", Text("ToastText"));
                Assert.AreEqual(Demo, Text("AccountEmail"));
                Assert.IsTrue(Visible("AccountExpired"));
                Assert.AreEqual("Sign in again", Get(() => (string)Named<Button>("AccountButton").Content));
                Assert.AreEqual(8, Get(() => Owned.Count()), "its apps stay on screen");
            }
            Click("AccountButton");
            Assert.AreEqual(Demo, Get(() => Named<TextBox>("LoginEmail").Text));
            SignIn(Demo, add: false);
            Until(() => Jobs.All(j => j.State == JobState.Done), "both go on by themselves", States);
            Assert.IsFalse(Visible("AccountExpired"));
            Assert.AreEqual(0, Folders.Length, "signed in to its own folder again");
        }

        [TestMethod]
        public void An_Apple_ID_that_expires_in_the_background_does_not_stop_the_other_one()
        {
            var two = SignIn(Two);
            using (new Flagged("expired-" + Two))
            {
                using (new Flagged("hold-download"))
                {
                    Use(Demo);
                    Download("beta", 99000000102);
                    Use(Two);
                    Download("theta", 99000000108);
                    Use(Demo);
                    Download("zeta", 99000000106);
                }
                Until(() => two.Expired && JobOf("zeta").State == JobState.Done, "Zeta is downloaded although Theta has to wait", States);
                Assert.AreEqual(JobState.Queued, Get(() => JobOf("theta").State));
                Assert.IsTrue(Get(() => (bool)typeof(MainWindow).GetProperty("_loggedIn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(Window)));
                Assert.IsTrue(Get(() => JobOf("theta").OfferSignIn), "its row offers the sign-in");
                Assert.IsFalse(Get(() => JobOf("zeta").OfferSignIn));
            }
            // From the row: the sign-in is for the Apple ID of that download, not the one in use.
            Do(() => Invoke("JobSignIn_Click", new Button { Tag = JobOf("theta") }, null));
            Assert.AreEqual(Two, Get(() => Named<TextBox>("LoginEmail").Text));
            Do(() => Named<PasswordBox>("LoginPassword").Password = "right");
            Click("LoginSubmit");
            Until(() => JobOf("theta").State == JobState.Done, "Theta goes on", States);
            Assert.IsFalse(Get(() => JobOf("theta").OfferSignIn));
            Assert.AreEqual(Demo, Text("AccountEmail"), "the Apple ID in use is still the same");
        }

        [TestMethod]
        public void The_command_line_uses_the_session_of_the_Apple_ID_it_is_given()
        {
            var two = SignIn(Two);
            Use(Demo);
            File.Delete(CommandLog);
            // A command the window doesn't run by itself meanwhile.
            Assert.AreEqual(0, CliTests.Cli("run", "--account", Two.ToUpperInvariant(), "--", "list-versions", "-i", "99000000102").Code);
            Assert.AreEqual(0, CliTests.Cli("run", "--", "list-versions", "-i", "99000000102").Code, "the one in use");
            CollectionAssert.AreEqual(new[] { two.Id, "home" }, LogOf("list-versions"), "each in its own folder, with its own key");
            Assert.AreEqual(Demo, Text("AccountEmail"), "the window still uses the same one");
        }

        [TestMethod]
        public void An_app_that_waits_for_a_sign_in_can_be_had_with_another_Apple_ID()
        {
            SignIn(Two);
            Use(Demo);
            using (new Flagged("expired-" + Demo))
            {
                Download("beta", 99000000102);
                Until(() => JobOf("beta").State == JobState.Queued && Store.Active.Expired, "it waits", States);
                Use(Two);
                Do(() => Invoke("InstallApp", new AppItem { Id = 99000000102, BundleId = "com.example.beta", Name = "Beta", Version = "1.0" }, null, null));
                Until(() => JobOf("beta").Install == InstallState.Done && !Flag("_installing"), "the other Apple ID gets it", States);
                Assert.AreEqual(1, Get(() => Jobs.Count()), "one job for one file");
                Assert.AreEqual(Two, JobOf("beta").Account);
            }
        }

        [TestMethod]
        public void Signing_out_the_last_Apple_ID_clears_its_apps()
        {
            Assert.AreEqual(8, Get(() => Owned.Count()));
            SignOut(Get(() => Store.Active));
            Assert.AreEqual(0, Get(() => Owned.Count()));
            Assert.AreEqual("Not signed in", Text("AccountName"));
        }

        [TestMethod]
        public void Apps_that_wait_for_a_sign_in_do_not_hold_back_the_summary()
        {
            SignIn(Two);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled && Owned.Count() == 10, "loaded");
            Use(Demo);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "loaded");
            using (new Flagged("expired-" + Demo))
            {
                Do(() => Invoke("InstallMany", Owned.Where(a => a.Name == "Beta" || a.Name == "Theta").ToList()));
                Until(() => Named<Border>("BatchBanner").IsVisible, "the summary says that they wait", States);
                StringAssert.StartsWith(Text("BatchText"), "0 of 2 ");
                StringAssert.Contains(Text("BatchText"), "Waiting until you sign in to demo@example.com again.");
                Assert.IsFalse(Visible("BatchRetry"), "there is nothing to retry");

                Click("BatchClose");
                Use(Two);
                Do(() => Named<TextBlock>("ToastText").Text = "");
                Do(() => Invoke("InstallApp", new AppItem { Id = 99000000106, BundleId = "com.example.zeta", Name = "Zeta", Version = "1.0" }, null, null));
                Until(() => Named<TextBlock>("ToastText").Text == "“Zeta” is now on your iPhone.", "the end of an installation is announced", () => Named<TextBlock>("ToastText").Text);
                Assert.AreEqual(0, Get(() => ((List<DownloadJob>)Field("_sinceIdle")).Count), "and a notification was due");
            }
        }

        [TestMethod]
        public void Trying_another_Apple_ID_keeps_the_file_that_is_there()
        {
            SignIn(Two);
            Use(Demo);
            Do(() => Invoke("InstallApp", new AppItem { Id = 99000000202, BundleId = "com.example.signed", Name = "Signed", Version = "1.0" }, null, null));
            Until(() => JobOf("signed").Install == InstallState.Failed && !Flag("_installing"), "the phone refuses the signature", States);
            var file = Get(() => JobOf("signed").OutputPath);
            using (new Flagged("expired-" + Two))
            {
                Do(() => Invoke("RetryWith", JobOf("signed"), Store.Find(Two)));
                Until(() => Store.Find(Two).Expired && JobOf("signed").State == JobState.Queued, "it waits for the other one", States);
                Do(() => Invoke("LoginClose_Click", null, null));
                Do(() => Invoke("JobCancel_Click", new Button { Tag = JobOf("signed") }, null));
                Assert.IsFalse(Get(() => JobOf("signed").OfferSignIn), "a cancelled download doesn't wait for a sign-in");
            }
            Open("NavSettings");
            Open("NavDownloads");
            Assert.IsTrue(Get(() => Jobs.Any(j => j.OutputPath == file && j.CanInstall)), "the file can still be used: " + Get(States));
        }

        [TestMethod]
        public void An_old_version_from_disk_is_not_replaced_by_the_newest_one()
        {
            DownloadJob Refused(string version, string account) => new DownloadJob(new AppItem { Id = 1, BundleId = "a.b", Version = "2.0" }, null, "v" + version)
                { State = JobState.Done, WrongAccount = true, Install = InstallState.Failed, FileVersion = version, Account = account };
            Assert.IsTrue(Refused("2.0", null).OfferOtherAccount);
            Assert.IsFalse(Refused("1.0", null).OfferOtherAccount, "its version can't be asked for again");
            Assert.IsTrue(Refused("1.0", Demo).OfferOtherAccount, "the store's current version was asked for, whatever that is");
        }

        [TestMethod]
        public void A_list_that_was_still_loading_is_loaded_again()
        {
            SignIn(Two);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "loaded");
            Environment.SetEnvironmentVariable("FAKE_PURCHASES", "250");
            try
            {
                Use(Demo);
                Do(() => Invoke("LoadPurchasesAsync"));
                Open("NavSearch");
                Use(Two);
                SignOut(Get(() => Store.Find(Two)));
                Open("NavPurchases");
                Until(() => Owned.Count() == 260 && Named<Button>("PurchaseLoadButton").IsEnabled, "all apps are listed", () => Owned.Count() + " apps");
            }
            finally { Environment.SetEnvironmentVariable("FAKE_PURCHASES", null); }
        }

        [TestMethod]
        public void A_waiting_download_never_moves_to_another_Apple_ID_by_itself()
        {
            using (new Flagged("hold-download"))
            {
                Download("beta", 99000000102);
                var theta = Download("theta", 99000000108);
                Do(() => theta.Account = "gone@example.com"); // the terminal has signed in to another one meanwhile
            }
            Until(() => JobOf("theta").State == JobState.Failed, "it fails", States);
            StringAssert.StartsWith(Get(() => JobOf("theta").StatusText), "gone@example.com is no longer signed in");
            Assert.AreEqual(1, LogOf("download").Length);
            Do(() => Invoke("JobRetry_Click", new Button { Tag = JobOf("theta") }, null));
            Until(() => JobOf("theta").State == JobState.Done, "the user has asked for it", States);
            Assert.AreEqual(Demo, JobOf("theta").Account);
        }

        [TestMethod]
        public void A_failed_app_can_be_tried_with_another_Apple_ID()
        {
            SignIn(Two);
            Use(Demo);
            Download("foreign", 99000000201);
            Until(() => JobOf("foreign").State == JobState.Failed, "it needs a license", States);
            Assert.IsTrue(Get(() => JobOf("foreign").OfferOtherAccount));
            Do(() => Invoke("RetryWith", JobOf("foreign"), Store.Find(Two)));
            Until(() => JobOf("foreign").State == JobState.Done, "the other Apple ID can get it", States);
            Assert.IsFalse(Get(() => JobOf("foreign").OfferOtherAccount));
            Assert.AreEqual(Demo, Text("AccountEmail"), "the Apple ID in use is still the same");
        }

        [TestMethod]
        public void An_app_the_phone_refuses_can_be_installed_with_another_Apple_ID()
        {
            SignIn(Two);
            Use(Demo);
            Do(() => Invoke("InstallApp", new AppItem { Id = 99000000202, BundleId = "com.example.signed", Name = "Signed", Version = "1.0" }, null, null));
            Until(() => JobOf("signed").Install == InstallState.Failed && !Flag("_installing"), "the phone refuses the signature", States);
            Assert.IsTrue(Get(() => JobOf("signed").OfferOtherAccount));

            Do(() => Invoke("RetryWith", JobOf("signed"), Store.Find(Two)));
            Until(() => JobOf("signed").Install == InstallState.Done && !Flag("_installing"), "it is downloaded again and installed", States);
            Assert.AreEqual(1, Get(() => Jobs.Count()));
        }

        [TestMethod]
        public void Files_of_two_Apple_IDs_are_kept_apart()
        {
            SignIn(Two);
            void InstallAs(string email, int jobs, string what)
            {
                Use(email);
                Do(() => Invoke("InstallApp", new AppItem { Id = 99000000108, BundleId = "com.example.theta", Name = "Theta", Version = "1.0" }, null, null));
                Until(() => Jobs.All(j => !j.CanCancel), "Theta is installed", States);
                Assert.AreEqual(jobs, Get(() => Jobs.Count()), what);
            }

            InstallAs(Demo, 1, "downloaded");
            InstallAs(Demo, 1, "the same file is used");
            InstallAs(Two, 2, "the other Apple ID needs its own");
            InstallAs(Demo, 3, "which has replaced the first file");
        }

        // ------------------------------------------------------------------ signing out

        [TestMethod]
        public void Signing_out_one_Apple_ID_leaves_the_other()
        {
            var two = SignIn(Two);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled && Owned.Count() == 10, "its apps are loaded");
            using (new Flagged("hold-download"))
            {
                Download("beta", 99000000102);
                Until(() => JobOf("beta").State == JobState.Running, "Beta is being downloaded", States);
                SignOut(two);
                Assert.IsTrue(File.Exists(two.SessionFile), "not while it is downloading");
                Assert.AreEqual("A task is running; wait for it to finish and try again.", Text("ToastText"));
            }
            Until(() => JobOf("beta").State == JobState.Done, "Beta is downloaded", States);

            Use(Demo);
            using (new Flagged("hold-download"))
            {
                Download("zeta", 99000000106);
                Use(Two);
                Download("theta", 99000000108); // waits
                SignOut(two);
                Assert.AreEqual(JobState.Cancelled, Get(() => JobOf("theta").State));
            }
            Assert.AreEqual(0, Folders.Length);
            Assert.AreEqual(Demo, Text("AccountEmail"));
            Assert.AreEqual(1, Directory.GetDirectories(Path.Combine(Data, "purchases")).Length, "its list of apps is gone");
            Until(() => JobOf("zeta").State == JobState.Done, "the download of the other one goes on", States);
        }

        [TestMethod]
        public void Signing_out_the_first_Apple_ID_keeps_the_others_and_frees_its_folder()
        {
            var two = SignIn(Two);
            SignOut(Get(() => Store.Default));
            Assert.AreEqual(1, LogOf("auth revoke").Length);
            Assert.IsFalse(File.Exists(DefaultSession));
            Assert.AreEqual(Two, Get(() => Store.All.Single().Email));
            Refresh();
            Assert.IsFalse(Get(() => two.Expired));
            SignIn("three@example.com");
            Assert.IsTrue(Get(() => Store.Active.IsDefault), "a terminal gets the next one");
        }

        /// <summary>The same Apple ID can also be in ipatool's own folder, where nobody in the list stands for it.</summary>
        [DataTestMethod]
        [DataRow("the first one, signed in again with its phone number")]
        [DataRow("signed in with its phone number after the first one was signed out")]
        [DataRow("signed in from a terminal")]
        public void Signing_out_leaves_no_session_of_that_Apple_ID(string how)
        {
            var email = Two;
            if (how.StartsWith("the first"))
            {
                email = Demo;
                Do(() => Store.Active.Expired = true);
                SignIn("alias-" + Demo, add: false);
                Assert.IsFalse(Get(() => Store.Find(Demo).IsDefault));
            }
            else
            {
                SignIn(Two);
                if (how.EndsWith("terminal")) File.WriteAllLines(DefaultSession, new[] { "Two", Two, "*" });
                else
                {
                    SignOut(Get(() => Store.Default));
                    SignIn("alias-" + Two);
                }
                Refresh();
            }
            SignOut(Get(() => Store.Find(email)));
            Assert.IsFalse(File.Exists(DefaultSession));
            Refresh();
            Assert.AreEqual(0, Get(() => Store.All.Count), "it doesn't come back");
        }

        [TestMethod]
        public void Resetting_signs_everybody_out()
        {
            SignIn(Two);
            Until(() => Named<Button>("PurchaseLoadButton").IsEnabled, "nothing is running");
            Do(() => Invoke("ResetSession_Click", null, null));
            Until(() => Store.All.Count == 0, "nobody is signed in");
            StringAssert.Contains(Get(() => Questions.Last()), "every Apple ID on this computer (2)");
            Assert.IsFalse(Directory.Exists(AccountsDir));
            Assert.IsFalse(File.Exists(DefaultSession));
            Assert.AreEqual("Not signed in", Text("AccountName"));
            Assert.AreEqual(0, Get(() => Owned.Count()));
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSession));
        }

        // ------------------------------------------------------------------ passphrase and files

        [TestMethod]
        public void A_wrong_passphrase_changes_nothing()
        {
            SignIn(Demo, add: false); // from now on its session has a real passphrase
            SignIn(Two);
            var right = Settings.GetPassphrase();
            void Try(string passphrase)
            {
                Do(() =>
                {
                    Named<TextBlock>("ToastText").Text = "";
                    Named<PasswordBox>("PassphraseBox").Password = passphrase;
                    Invoke("SavePassphrase_Click", null, null);
                });
                Until(() => Named<TextBlock>("ToastText").Text.Length > 0, "the answer is shown");
            }

            Try("something else");
            StringAssert.EndsWith(Text("ToastText"), "Nothing was changed.");
            Assert.AreEqual(right, Settings.GetPassphrase());
            Assert.AreEqual(Two, Text("AccountEmail"));

            var lines = File.ReadAllLines(DefaultSession);
            File.WriteAllLines(DefaultSession, new[] { lines[0], lines[1], "from the terminal" });
            Try("from the terminal");
            Assert.AreEqual("from the terminal", Settings.GetPassphrase());
            Assert.AreEqual(Demo, Text("AccountEmail"), "the session it belongs to is in use");
            Refresh();
            Assert.IsFalse(Get(() => Store.Find(Two).Expired), "the other one has its own key");
        }

        [TestMethod]
        public void The_terminal_can_sign_in_to_another_Apple_ID()
        {
            File.WriteAllLines(DefaultSession, new[] { "Three", "three@example.com", "*" });
            Refresh();
            Assert.AreEqual("three@example.com", Get(() => Store.All.Single().Email));

            SignIn(Two);
            Do(() => { Store.Find(Two).Country = "jp"; Invoke("Use", Store.Default); });
            File.WriteAllLines(DefaultSession, new[] { "Two", Two, "*" }); // now both folders hold the same one
            Refresh();
            Assert.AreEqual(Two, Get(() => Store.All.Single().Email));
            Assert.AreEqual("jp", Settings.Country, "the one in use brings its country");
            Assert.AreEqual(1, Folders.Length, "its own session stays");
            Assert.IsTrue(File.Exists(DefaultSession));
        }

        [TestMethod]
        public void A_lost_list_is_rebuilt_from_the_folders()
        {
            var two = SignIn(Two);
            Directory.CreateDirectory(Path.Combine(AccountsDir, "0123abcd", ".ipatool")); // a sign-in that never finished
            Directory.CreateDirectory(Path.Combine(AccountsDir, "not ours"));
            var saved = File.ReadAllText(AppPaths.AccountsFile);
            try
            {
                File.WriteAllText(AppPaths.AccountsFile, "{ broken");
                var store = AccountStore.Load();
                Assert.AreEqual(0, store.All.Count);
                Assert.IsNotNull(store.LoadError);
                Assert.AreEqual(1, Directory.GetFiles(Data, "accounts.json.*.bad").Length, "the unreadable file is kept");
                var lost = store.LostFolders();
                Assert.AreEqual(two.Id, lost.Single().Id);
                Assert.AreEqual(File.ReadAllLines(two.SessionFile)[2], lost.Single().ReadPassphrase(), "the folder brings its key");
                CollectionAssert.AreEquivalent(new[] { two.Id, "not ours" }, Folders);
                Do(() => Store.Remove(two));
                Await(() => Call("RecoverAsync", lost.Single()));
                Assert.AreEqual(two.Id, Get(() => Store.Find(Two).Id));
                Assert.AreEqual("Name of two", Get(() => Store.Find(Two).Name));
                Assert.IsTrue(File.Exists(two.SessionFile));

                var second = new Account { Id = "0123abcd" }; // what a crash right after signing in again leaves behind
                second.Prepare();
                Directory.CreateDirectory(Path.GetDirectoryName(second.SessionFile));
                File.WriteAllLines(second.SessionFile, new[] { "Two", Two, second.ReadPassphrase() });
                Await(() => Call("RecoverAsync", second));
                Assert.IsFalse(Directory.Exists(second.Home), "one session is enough");
                Assert.IsTrue(File.Exists(two.SessionFile));
            }
            finally
            {
                Directory.Delete(Path.Combine(AccountsDir, "not ours"));
                foreach (var f in Directory.GetFiles(Data, "accounts.json.*.bad")) File.Delete(f);
                File.WriteAllText(AppPaths.AccountsFile, saved);
            }
        }

        [TestMethod]
        public void Folder_names_in_the_list_are_not_trusted()
        {
            var saved = File.Exists(AppPaths.AccountsFile) ? File.ReadAllText(AppPaths.AccountsFile) : "{}";
            try
            {
                File.WriteAllText(AppPaths.AccountsFile, @"{""Version"":1,""Active"":""0123abcd"",""Accounts"":[
                    {""Id"":"""",""Email"":""a@b.c""},{""Id"":"""",""Email"":""second@default.c""},{""Id"":"".."",""Email"":""x@y.z""},{""Id"":""C:\\Windows"",""Email"":""w@y.z""},
                    {""Id"":""0123abcd"",""Email"":""d@e.f""},{""Id"":""0123abce"",""Email"":""D@E.F ""},{""Id"":""0123abcf"",""Email"":"" ""},null]}");
                var store = AccountStore.Load();
                Assert.IsNull(store.LoadError);
                CollectionAssert.AreEqual(new[] { "a@b.c", "d@e.f" }, store.All.Select(a => a.Email).ToArray());
                Assert.AreEqual("d@e.f", store.Active.Email);
            }
            finally { File.WriteAllText(AppPaths.AccountsFile, saved); }
        }

        [TestMethod]
        public void The_folder_of_ipatool_is_found_like_ipatool_finds_it()
        {
            var home = Environment.GetEnvironmentVariable("HOMEPATH");
            var empty = Path.Combine(Data, "empty");
            var xdg = Path.Combine(Data, "xdg");
            void Set(string path, string state, string data)
            {
                Environment.SetEnvironmentVariable("HOMEPATH", path);
                Environment.SetEnvironmentVariable("XDG_STATE_HOME", state);
                Environment.SetEnvironmentVariable("XDG_DATA_HOME", data);
            }
            try
            {
                Assert.AreEqual(Path.Combine(Home, ".ipatool"), AppPaths.IpaToolStateDir);
                Set(home, xdg, null);
                Assert.AreEqual(Path.Combine(Home, ".ipatool"), AppPaths.IpaToolStateDir, "a folder that exists wins");
                Set(empty.Substring(2), xdg, null);
                Assert.AreEqual(Path.Combine(xdg, "ipatool"), AppPaths.IpaToolStateDir);
                Set(empty.Substring(2), "relative", xdg);
                Assert.AreEqual(Path.Combine(xdg, "ipatool"), AppPaths.IpaToolStateDir);
                Set(empty.Substring(2), null, null);
                Assert.AreEqual(Path.Combine(empty, ".ipatool"), AppPaths.IpaToolStateDir);
            }
            finally { Set(home, null, null); }
        }

        [DataTestMethod]
        [DataRow("auth code is required", true, false)]
        [DataRow("password token is expired", true, false)]
        [DataRow("license is required", false, true)]
        [DataRow("app not found", false, true)]
        [DataRow("received error: This item is not available in your country", false, true)]
        [DataRow("failed to accept App Store terms", false, false)]
        [DataRow("dial tcp: no such host", false, false)]
        [DataRow(null, false, false)]
        public void Errors_that_another_sign_in_can_solve(string error, bool signIn, bool otherAccount)
        {
            Assert.AreEqual(signIn, Errors.IsNotLoggedIn(error));
            Assert.AreEqual(otherAccount, Errors.IsWrongAccount(error));
        }
    }
}
