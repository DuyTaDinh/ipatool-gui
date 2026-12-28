using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>What a click leads to: the state on the cards, the messages, the older versions and "Update all".</summary>
    public partial class MainWindowTests
    {
        private static bool IsStyle(string button, string style) => Get(() => Named<Button>(button).Style == (Style)Application.Current.FindResource(style));

        [TestMethod]
        public void Flow_the_card_shows_what_happens_to_its_app()
        {
            Assert.AreEqual("Install", Get(() => App("Beta").ActionText));
            Assert.AreEqual("Install on iPhone", Get(() => App("Beta").ActionTooltip), "the whole text is in the tooltip");
            Assert.AreEqual("Update", Get(() => App("Alpha").ActionText));
            Assert.AreEqual("Download IPA", Get(() => App("Eta").ActionText));
            using (new Hold("hold-copy"))
            {
                using (new Hold("hold-download"))
                {
                    InstallCard("Beta");
                    InstallCard("Zeta");
                    Until(() => App("Beta").ActionText == "80%", "it says how far the download is", () => App("Beta").ActionText);
                    Assert.AreEqual("Downloading  80%", Get(() => App("Beta").ActionName));
                    Assert.AreEqual("Queued", Get(() => App("Zeta").ActionText));
                    Assert.AreEqual("Install", Get(() => App("Theta").ActionText));
                    InstallCard("Beta"); // clicked again
                    Assert.AreEqual(2, Get(() => Jobs.Count()), "nothing is started twice");
                    StringAssert.EndsWith(Text("ToastText"), "is already in the queue.");
                }
                Until(() => App("Beta").ActionText == "Installing", "it is being installed", () => App("Beta").ActionText);
                Assert.IsTrue(Get(() => App("Beta").IsBusy));
            }
            Until(() => Jobs.All(j => j.Install == InstallState.Done), "both are installed", AllJobs);
            Until(() => App("Beta").ActionText == "Download IPA" && !App("Beta").IsBusy, "the card is back to normal", () => App("Beta").ActionText);
        }

        [TestMethod]
        public void Flow_a_message_leads_to_the_downloads()
        {
            Open("NavPurchases");
            using (new Hold("hold-download"))
            {
                InstallCard("Beta");
                Assert.IsTrue(Visible("ToastView"));
                Assert.IsFalse(Get(() => Named<Border>("Toast").IsHitTestVisible), "the second click of a double click isn't meant for it");
                Until(() => Named<Border>("Toast").IsHitTestVisible, "it can be clicked");
                Do(() => App("Zeta").IsSelected = true);
                Do(() => UiHost.Window.UpdateLayout());
                Assert.IsTrue(Get(() => Named<Border>("SelectionBar").ActualHeight) > 30);
                Assert.IsTrue(Get(() => Named<Border>("Toast").Margin.Bottom) > Get(() => Named<Border>("SelectionBar").ActualHeight + 18), "it doesn't cover the buttons for the ticked apps");
                Do(() => App("Zeta").IsSelected = false);
                Click("ToastView");
                Assert.IsTrue(Visible("PageDownloads"));

                InstallCard("Zeta");
                Assert.IsFalse(Visible("ToastView"), "the page is open already");
                Assert.IsFalse(Get(() => Named<Border>("Toast").IsHitTestVisible), "clicks go through it");
            }
            Until(() => Jobs.All(j => !j.CanCancel), "both have ended", AllJobs);
        }

        [TestMethod]
        public void Flow_a_mouse_click_on_the_card_leaves_an_older_version_alone()
        {
            using (new Hold("hold-download"))
            {
                InstallCard("Beta", "802");
                Until(() => App("Beta").IsBusy, "the card shows it");
                Do(() => Invoke("Primary_Click", new Button { Tag = App("Beta") }, null));
                Assert.AreEqual("802", Get(() => Jobs.Single().VersionId), "the newest version would be put on top of it");
                StringAssert.EndsWith(Text("ToastText"), "is already in the queue.");

                using (new Hold("hold-copy"))
                {
                    Drop(Ipa("com.example.theta_99000000108_0.9.ipa")); // an older file from the PC
                    Until(() => App("Theta").IsBusy, "the card shows it", AllJobs);
                    Do(() => Invoke("Primary_Click", new Button { Tag = App("Theta") }, null));
                    Assert.AreEqual(2, Get(() => Jobs.Count()), Get(AllJobs));
                }
                Do(() => Invoke("Primary_Click", new Button { Tag = App("Zeta") }, null));
                Assert.AreEqual(3, Get(() => Jobs.Count()), "other cards are not affected");
            }
            Until(() => Jobs.All(j => j.Install == InstallState.Done), "all are installed", AllJobs);
        }

        [TestMethod]
        public void Flow_an_older_version_is_installed_with_two_clicks()
        {
            Open("NavPurchases");
            Do(() => Invoke("OpenVersionsAsync", App("Beta")));
            var list = Get(() => Named<ItemsControl>("VersionsList"));
            Until(() => list.Items.Count == 3, "the versions are listed");
            VersionItem Version(int i) => (VersionItem)list.Items[i];
            Assert.IsTrue(Get(() => Enumerable.Range(0, 3).All(i => Version(i).ActionText == "Install")));
            Until(() => Version(1).DisplayVersion == "1.802", "its number is known");
            Assert.AreEqual("Install v1.802", Get(() => Version(1).ActionName));

            Do(() => Named<CheckBox>("VersionsInstallCheck").IsChecked = false);
            Assert.IsTrue(Get(() => Enumerable.Range(0, 3).All(i => Version(i).ActionText == "Download this")));
            Do(() => Invoke("VersionDownload_Click", new Button { Tag = Version(2) }, null));
            Assert.IsTrue(Visible("VersionsOverlay"), "some people keep several versions");

            Do(() => Named<CheckBox>("VersionsInstallCheck").IsChecked = true);
            Do(() => Invoke("VersionDownload_Click", new Button { Tag = Version(1) }, null));
            Assert.IsFalse(Visible("VersionsOverlay"), "that was all");
            Until(() => Jobs.Count() == 2 && Jobs.All(j => !j.CanCancel), "both have ended", AllJobs);
            Assert.AreEqual(InstallState.Done, Get(() => Jobs.Single(j => j.VersionId == "802").Install));
            Assert.AreEqual(InstallState.None, Get(() => Jobs.Single(j => j.VersionId == "801").Install));
        }

        [TestMethod]
        public void Flow_a_list_of_versions_that_fails_can_be_tried_again()
        {
            using (new Hold("versions-fail"))
            {
                Do(() => Invoke("OpenVersionsAsync", App("Beta")));
                Until(() => Named<Border>("VersionsError").IsVisible, "it says that it failed");
                Assert.AreNotEqual("", Get(() => Named<TextBox>("VersionsErrorText").Text));
                Assert.IsFalse(Visible("VersionsSpinner"));
            }
            Do(() => Named<Button>("VersionsRetry").Focus());
            Click("VersionsRetry");
            Assert.AreSame(Get(() => Named<Button>("VersionsCloseButton")), Get(() => System.Windows.Input.FocusManager.GetFocusedElement(UiHost.Window)), "the keyboard stays in the dialog");
            Until(() => Named<ItemsControl>("VersionsList").Items.Count == 3, "the versions are listed");
            Assert.IsFalse(Visible("VersionsError"));
            Do(() => Invoke("CloseVersions"));
        }

        [TestMethod]
        public void Flow_update_all_is_on_the_page_of_the_phone()
        {
            Open("NavDevice");
            Assert.AreEqual("Update all (1)", Get(() => (string)Named<Button>("DeviceUpdateAll").Content));
            Assert.IsTrue(IsStyle("DevicePick", "SecondaryButton"), "one main button");
            Click("DeviceUpdateAll");
            Until(() => Jobs.Any(j => j.App.Name == "Alpha" && j.Install == InstallState.Done), "Alpha is updated", AllJobs);
            Open("NavDevice");
            Until(() => !Named<Button>("DeviceUpdateAll").IsVisible, "nothing is left to update");
            Assert.IsTrue(IsStyle("DevicePick", "PrimaryButton"));
        }

        [TestMethod]
        public void Flow_the_lists_end_where_the_card_above_them_ends()
        {
            Open("NavPurchases");
            Do(() => UiHost.Window.UpdateLayout());
            var (card, row) = Get(() =>
            {
                double Right(FrameworkElement e) => e.TransformToAncestor(Named<Grid>("PagePurchases")).Transform(new Point(e.ActualWidth, 0)).X;
                var box = (FrameworkElement)Named<TextBox>("PurchaseFilterBox");
                while (!(box is Border b && b.Parent == Named<Grid>("PagePurchases"))) box = (FrameworkElement)box.Parent;
                var list = Named<ItemsControl>("PurchaseResults");
                return (Right(box), Right((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(0)));
            });
            Assert.AreEqual(card, row, 0.6);
        }
    }
}
