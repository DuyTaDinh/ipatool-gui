using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.MainWindowTests;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The Downloads page with many files, and downloads that fail for a while.</summary>
    [TestClass]
    public class DownloadsTests
    {
        [TestInitialize]
        public void Open_the_window() => new MainWindowTests().Open_owned_apps_with_phone_A();

        [TestCleanup]
        public void Clear()
        {
            Do(() => Named<TextBox>("DownloadFilterBox").Text = "");
            Do(() => Named<RadioButton>("DownloadNewest").IsChecked = true);
            new MainWindowTests().Clear_the_queue();
        }

        private static string[] Listed => Get(() => Named<ItemsControl>("DownloadList").Items.Cast<DownloadJob>().Select(j => Path.GetFileName(j.OutputPath) ?? j.App.Name).ToArray());

        private static void Put(string name, int kilobytes, int minutesAgo)
        {
            var file = Path.Combine(Downloads, name);
            File.WriteAllBytes(file, new byte[kilobytes * 1024]);
            File.SetLastWriteTime(file, DateTime.Now.AddMinutes(-minutesAgo));
        }

        [TestMethod]
        public void Files_can_be_found_and_the_largest_come_first()
        {
            const string small = "com.example.one_99000000901_1.0.ipa", big = "com.example.two_99000000902_1.0.ipa", middle = "My own file.ipa";
            Put(small, 100, 1);
            Put(big, 3000, 2);
            Put(middle, 900, 3);
            Open("NavDownloads");
            Do(() => MainWindowTests.Invoke("ScanDownloadFolder"));

            CollectionAssert.AreEqual(new[] { small, big, middle }, Listed, "newest first");
            Assert.AreEqual(Loc.F("downloads_total", 3, Format.Size(4000 * 1024)), Text("DownloadTotal"));

            Do(() => Named<RadioButton>("DownloadLargest").IsChecked = true);
            CollectionAssert.AreEqual(new[] { big, middle, small }, Listed);

            Do(() => Named<TextBox>("DownloadFilterBox").Text = "OWN file");
            CollectionAssert.AreEqual(new[] { middle }, Listed);
            Assert.AreEqual(Loc.F("downloads_total", 1, Format.Size(900 * 1024)), Text("DownloadTotal"));

            Do(() => Named<TextBox>("DownloadFilterBox").Text = "nothing like this");
            Assert.IsTrue(Visible("DownloadEmpty") && Visible("DownloadTools"));
            Assert.AreEqual(Loc.T("purchases_nomatch_title"), Text("DownloadEmptyTitle"));
        }

        [TestMethod]
        public void Only_the_rows_in_view_are_made()
        {
            for (int i = 0; i < 200; i++) Put($"com.example.many{i}_{99000001000 + i}_1.0.ipa", 1, i);
            Open("NavDownloads");
            Do(() => MainWindowTests.Invoke("ScanDownloadFolder"));
            Assert.AreEqual(200, Listed.Length);
            Do(() => UiHost.Window.UpdateLayout());
            var made = Get(() => Enumerable.Range(0, 200).Count(i => Named<ItemsControl>("DownloadList").ItemContainerGenerator.ContainerFromIndex(i) != null));
            Assert.IsTrue(made > 0 && made < 60, made + " rows were made");
        }
    }
}
