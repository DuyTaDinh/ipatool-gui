using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>
    /// Uses the window at random (installs, cancels, clears, retries, unplugs and swaps phones...) and checks after every
    /// step that the rules of the queues and the summary hold. For changes there: the order of events matters, and there
    /// are more orders than anyone thinks of. It takes its time, so it only runs when asked to:
    ///   $env:RANDOM_USE_SECONDS = 60; $env:RANDOM_USE_SEED = 7; dotnet test tests/IpaToolGui.Tests --filter RandomUse
    /// </summary>
    [TestClass]
    public class RandomUseTests
    {
        private const string Apps = @"
99000000101|com.example.alpha|Alpha|2.0|1.0
99000000102|com.example.beta|Beta|1.0
99000000103|com.example.gamma|Gamma|1.0||download-fails
99000000104|com.example.delta|Delta|1.0||too-new
99000000105|com.example.epsilon|Epsilon|1.0||unplugged
99000000106|com.example.zeta|Zeta|1.0
99000000107|com.example.eta|Eta|1.0|1.0
99000000108|com.example.theta|Theta|1.0
99000000109|com.example.iota|Iota|1.0
99000000110|com.example.kappa|Kappa|1.0";

        private static readonly string[] Holds = { "hold-download", "hold-copy", "hold-info", "hold-list", "no-answer" };
        private static readonly string[] Pages = { "NavSearch", "NavFavorites", "NavPurchases", "NavDevice", "NavDownloads", "NavSettings" };
        private static readonly string[][] Phones =
        {
            new[] { PhoneA }, new[] { PhoneA }, new[] { PhoneB }, new string[0], new[] { PhoneA, PhoneB }, new[] { PhoneB, PhoneA },
            new[] { RefusedPhone }, new[] { LockedPhone, RefusedPhone }, new[] { RefusedPhone, PhoneB, PhoneA },
        };

        private readonly List<string> _log = new List<string>();
        private Random _random;
        private int _files;
        private FakePhone _wifi, _wifiB;

        // ------------------------------------------------------------------ what a user can do

        private (int Weight, Action Do)[] Actions => new (int, Action)[]
        {
            (4, InstallSelected),
            (2, DropFiles),
            (3, () => ClickOn("NavDownloads", "BatchRetry")),
            (1, () => ClickOn("NavDownloads", "BatchClose")),
            (1, () => ClickOn("NavPurchases", "UpdateAllButton")),
            (1, () => { Note("clear finished"); Do(() => Invoke("ClearFinished_Click", null, null)); }),
            (1, () => OnRow("JobRemove_Click", j => j.CanRemove)),
            (2, () => OnRow("JobCancel_Click", j => j.CanCancel)),
            (2, () => OnRow("JobInstall_Click", j => j.OfferInstall)),
            (1, () => OnRow("JobRetry_Click", j => j.CanRetry)),
            (3, () => OnCard("InstallApp", null, null)),
            (2, () => OnCard("InstallApp", "80" + _random.Next(1, 4), null)),
            (1, () => OnCard("EnqueueDownload", null, "latest", false)),
            (1, () => OnCard(app => app.SizeBytes = app.SizeBytes > 0 ? 0 : 1L << 60, "too big for the drive, or not")),
            (3, () => { Driver.Phones = Pick(Phones); Note("phones: " + string.Join(", ", Driver.Phones)); }),
            (1, () => { Driver.Connection++; Note("quick reconnect"); }),
            (2, () => Toggle("phone A is on Wi-Fi", !_wifi.Present, on => _wifi.Present = on)),
            (1, () => Toggle("phone B is on Wi-Fi", !_wifiB.Present, on => _wifiB.Present = on)),
            (2, SwitchWifi),
            (1, () => { Note("check again"); Do(() => Poll("User")); }),
            (1, () => { Note("refresh"); Do(() => Poll("Refresh")); }),
            (1, () => Toggle("the phone is silent", Environment.GetEnvironmentVariable("FAKE_UNTRUSTED") == null, on => Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", on ? "1" : null))),
            (3, () => ToggleHold(Pick(Holds))),
            (1, () => Toggle("answers yes", !Answer, on => Answer = on)),
            (1, () => { var page = Pick(Pages); Note(page); Open(page); }),
            (1, DeleteAFile),
        };

        private void InstallSelected()
        {
            Open("NavPurchases");
            Do(() => { foreach (var a in Owned.OrderBy(_ => _random.Next()).Take(_random.Next(1, 5))) a.IsSelected = true; });
            Note("select " + string.Join(", ", Get(() => Owned.Where(a => a.IsSelected).Select(a => a.Name).ToList())));
            ClickOn("NavPurchases", "SelectionInstall");
            Do(() => { foreach (var a in Owned) a.IsSelected = false; });
        }

        private void DropFiles()
        {
            var files = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => Path.Combine(Downloads, "file" + ++_files + ".ipa")).ToArray();
            foreach (var f in files) File.WriteAllText(f, Pick(new[] { "", "", "too-new", "unplugged" }));
            Note("drop " + string.Join(", ", files.Select(Path.GetFileName)));
            Do(() => Invoke("InstallFiles", new object[] { files }));
        }

        private void ClickOn(string page, string button)
        {
            Open(page);
            Do(() =>
            {
                var b = Named<Button>(button);
                if (!b.IsVisible || !b.IsEnabled) return;
                Note(button);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            });
        }

        private void OnRow(string handler, Func<DownloadJob, bool> offered)
        {
            Open("NavDownloads");
            Do(() =>
            {
                if (!(Pick(Jobs.Where(offered).ToList()) is DownloadJob job)) return;
                Note(handler + " " + Show(job));
                Invoke(handler, new Button { Tag = job }, null);
            });
        }

        private void OnCard(string method, params object[] args) => OnCard(app => Invoke(method, new object[] { app }.Concat(args).ToArray()), method + " " + args[0]);

        private void OnCard(Action<AppItem> action, string what) => Do(() =>
        {
            var app = Pick(Owned.ToList());
            Note(app.Name + ": " + what);
            action(app);
        });

        /// <summary>The check box on the page of the phone, or the button on the page that looks for it.</summary>
        private void SwitchWifi()
        {
            Open("NavDevice");
            Do(() =>
            {
                var box = Named<CheckBox>("DeviceWifi");
                if (!box.IsVisible || !box.IsEnabled) return;
                box.IsChecked = box.IsChecked != true;
                Note("use Wi-Fi: " + box.IsChecked);
                box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            });
            if (_random.Next(3) == 0) ClickOn("NavDevice", "DeviceWifiStop");
        }

        private void Toggle(string what, bool on, Action<bool> set)
        {
            Note(what + ": " + on);
            set(on);
        }

        private void ToggleHold(string name)
        {
            var file = Path.Combine(Data, name);
            Toggle(name, !File.Exists(file), on => { if (on) File.WriteAllText(file, ""); else File.Delete(file); });
        }

        private void DeleteAFile()
        {
            Do(() =>
            {
                if (!(Pick(Jobs.Where(j => !j.CanCancel && File.Exists(j.OutputPath)).ToList()) is DownloadJob job)) return;
                Note("delete the file of " + Show(job));
                File.Delete(job.OutputPath);
            });
            Open("NavSettings");
            Open("NavDownloads");
        }

        // ------------------------------------------------------------------ the rules

        private static List<DownloadJob> Batch => (List<DownloadJob>)Field("_batch");
        private static bool Shown => Named<Border>("BatchBanner").Visibility == Visibility.Visible;
        private static bool Ended(DownloadJob j) => !j.CanCancel;

        /// <summary>What must be true whenever the window has nothing to do. Null when it is.</summary>
        private static string BrokenRule()
        {
            var jobs = Jobs.ToList();
            foreach (var j in jobs)
            {
                if ((j.Install == InstallState.Waiting || j.Install == InstallState.Running) && !Flag("_installing") && !(bool)Invoke("IsPaused", j)) return "nothing installs " + Show(j);
                if ((j.State == JobState.Queued || j.State == JobState.Running) && !Flag("_queueRunning")) return "nothing downloads " + Show(j);
            }
            if (jobs.Count(j => j.Install == InstallState.Running) > 1) return "two installs at the same time";

            var failed = Batch.Where(j => !j.Succeeded && Ended(j)).ToList();
            if (failed.FirstOrDefault(j => !jobs.Contains(j)) is DownloadJob lost) return "the batch holds a job that left the list: " + Show(lost);
            // Two versions of an app can be on their way at the same time, and are two things to report.
            if (failed.Where(j => j.App.HasBundle).GroupBy(j => j.App.BundleId + " " + (j.VersionId ?? j.FileVersion)).FirstOrDefault(g => g.Count() > 1) is var twice && twice != null) return "counted twice: " + twice.Key;
            if (!Shown) return null;

            if (Batch.Count == 1) return "a summary about one app";
            var retry = Named<Button>("BatchRetry");
            var retryable = failed.Count(j => !j.IsCancelled);
            if (retry.Visibility == Visibility.Visible && retryable == 0) return "a retry button that does nothing";
            if (Batch.Count == 0 || Flag("_installing") || Flag("_queueRunning")) return null; // reported as a success, or not up to date yet
            if (!Named<TextBlock>("BatchText").Text.StartsWith($"{Batch.Count(j => j.Succeeded)} of {Batch.Count} ")) return "wrong numbers in the summary";
            return (string)retry.Content == $"Retry failed ({retryable})" ? null : "a wrong number on the retry button";
        }

        private void Check()
        {
            NoCrashes();
            if (!(Get(BrokenRule) is string problem)) return;
            // A phone comes back on another thread, and the window hears of it a moment later.
            for (int i = 0; i < 10 && problem?.StartsWith("nothing installs") == true; i++)
            {
                Thread.Sleep(100);
                problem = Get(BrokenRule);
            }
            if (problem != null) Fail(problem);
        }

        private void Fail(string problem) => Assert.Fail(problem + Environment.NewLine + Get(() =>
            $"summary shown: {Shown}, text: {Named<TextBlock>("BatchText").Text}\nbatch: {string.Join(", ", Batch.Select(Show))}\njobs: {string.Join(", ", Jobs.Select(Show))}\n" +
            $"device: {((DeviceInfo)Field("_device"))?.Udid} {Field("_deviceStatus")}") + "\nlast steps:\n  " + string.Join("\n  ", _log.Skip(Math.Max(0, _log.Count - 40))));

        /// <summary>Lets everything go on: all jobs must end, the summary must appear, and the app must know what is on the phone.</summary>
        private void Settle()
        {
            Note("--- settle");
            foreach (var f in Holds) File.Delete(Path.Combine(Data, f));
            Environment.SetEnvironmentVariable("FAKE_UNTRUSTED", null);
            Answer = true;
            Driver.Phones = new[] { PhoneA };
            _wifiB.Present = true; // apps for it wait until it is back, however long that takes

            var end = DateTime.UtcNow.AddSeconds(45);
            while (!Get(() => Jobs.All(Ended) && !Flag("_installing") && !Flag("_queueRunning")))
            {
                Check();
                if (DateTime.UtcNow > end) Fail("jobs that never end");
                Thread.Sleep(40);
            }
            Check();
            if (Get(() => Batch.Count > 0 && !Shown)) Fail("the batch has ended without a summary");

            Look("User");
            if (Get(() => ((DeviceInfo)Field("_device"))?.Udid) != PhoneA) Fail("the phone isn't used");
            var onPhone = new Dictionary<string, string> { ["com.example.alpha"] = "1.0", ["com.example.eta"] = "1.0" };
            var file = Path.Combine(Data, "phone-" + PhoneA + ".txt");
            if (File.Exists(file)) foreach (var l in File.ReadAllLines(file).Select(l => l.Split('|'))) onPhone[l[0]] = l[2];
            foreach (var a in Get(() => Owned.ToList()))
                if (a.OnDevice?.Version != (onPhone.TryGetValue(a.BundleId, out var v) ? v : null)) Fail(a.Name + ": the app is wrong about what is on the phone");
        }

        // ------------------------------------------------------------------ run

        [TestMethod]
        public void Random_use_keeps_the_rules()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("RANDOM_USE_SECONDS"), out var seconds)) Assert.Inconclusive("RANDOM_USE_SECONDS isn't set");
            var seed = int.TryParse(Environment.GetEnvironmentVariable("RANDOM_USE_SEED"), out var s) ? s : Environment.TickCount;
            _random = new Random(seed);
            Note("seed " + seed);
            var unobserved = new List<Exception>();
            TaskScheduler.UnobservedTaskException += (o, e) => { lock (unobserved) unobserved.Add(e.Exception); };

            using (_wifi = new FakePhone())
            using (_wifiB = new FakePhone())
            using (_wifi.Announce(PhoneA))
            using (_wifiB.Announce(PhoneB)) UseIt(seconds);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(200);
            lock (unobserved) Assert.AreEqual(0, unobserved.Count, string.Join("\n", unobserved));
        }

        private void UseIt(int seconds)
        {
            Start(Apps);
            Until(() => Named<TextBlock>("AccountEmail").Text == "demo@example.com", "signed in");
            Driver.Phones = new[] { PhoneA };
            Look();
            Open("NavPurchases");
            Until(() => Owned.Count() == 10 && Named<Button>("PurchaseLoadButton").IsEnabled, "10 owned apps are loaded");

            var actions = Actions.SelectMany(a => Enumerable.Repeat(a.Do, a.Weight)).ToList();
            for (var end = DateTime.UtcNow.AddSeconds(seconds); DateTime.UtcNow < end;)
            {
                for (int i = _random.Next(8, 22); i > 0; i--)
                {
                    Pick(actions)();
                    Check();
                    Thread.Sleep(_random.Next(0, 350));
                    Check();
                }
                Settle();
            }
        }

        private void Note(string what) => _log.Add(DateTime.Now.ToString("mm:ss.f ") + what);

        private T Pick<T>(IList<T> list) => list.Count == 0 ? default : list[_random.Next(list.Count)];

        private static string Show(DownloadJob j) => $"{j.App.DisplayName} {j.State}/{j.Install}" + (j.CanCancel && j.Target != null ? " for " + j.Target.Udid.Substring(j.Target.Udid.Length - 2) : "");
    }
}
