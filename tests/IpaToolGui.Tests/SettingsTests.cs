using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using IpaToolGui.Controls;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>The Settings page says little, so what it leaves out has to be where the page says it is.</summary>
    [TestClass]
    public class SettingsTests
    {
        [TestInitialize]
        public void Open_the_page()
        {
            new MainWindowTests().Open_owned_apps_with_phone_A();
            Open("NavSettings");
            Until(() => Rows().Count() == 11, "the page is laid out");
        }

        private static IEnumerable<T> Inside<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T found) yield return found;
                foreach (var c in Inside<T>(child)) yield return c;
            }
        }

        private static IEnumerable<SettingRow> Rows() => Inside<SettingRow>(Named<ScrollViewer>("PageSettings"));

        private static Button InfoOf(SettingRow row) => (Button)row.Template.FindName("PART_Info", row);

        [TestMethod]
        public void Every_explanation_opens_with_a_click_and_closes_again()
        {
            foreach (var key in new[] { "folder_hint", "delete_after_hint", "autolicense_hint", "country_hint", "ipatool_hint", "ipatool_path_hint", "session_hint" })
            {
                var info = Get(() => InfoOf(Rows().Single(r => r.Info == Loc.T(key))));
                var tip = Get(() => (ToolTip)info.ToolTip);
                Assert.IsTrue(Get(() => info.IsVisible), key);
                Do(() => info.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
                Until(() => tip.IsOpen && ((TextBlock)tip.Content).Text == Loc.T(key), key + " is shown", () => ((TextBlock)tip.Content).Text);
                Assert.IsTrue(Get(() => ((TextBlock)tip.Content).ActualWidth <= 380), "long texts wrap");
                Assert.AreEqual(Loc.T(key), Get(() => UIElementAutomationPeer.CreatePeerForElement(info).GetName()), "a screen reader reads it without opening it");
                Do(() => info.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, info, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent }));
                Assert.IsFalse(Get(() => tip.IsOpen), key + " stays open");
            }
            Assert.IsTrue(Get(() => Rows().Where(r => r.Info == null).All(r => !InfoOf(r).IsVisible)), "nothing to explain, no button");
        }

        [TestMethod]
        public void The_language_is_chosen_from_a_list()
        {
            var box = Get(() => Named<ComboBox>("LanguageBox"));
            CollectionAssert.AreEqual(new[] { Loc.Auto }.Concat(Loc.Languages.Select(l => l.Code)).ToList(), Get(() => box.Items.Cast<ComboBoxItem>().Select(i => (string)i.Tag).ToList()));
            Assert.AreEqual("en", Get(() => box.SelectedValue));
            try
            {
                Do(() => box.SelectedValue = "vi");
                Assert.AreEqual("vi", Loc.Instance.Code);
                Assert.IsTrue(Get(() => Rows().Any(r => r.Title == "Ngôn ngữ")), "the page follows at once");
                Assert.AreEqual("Tự động (theo Windows)", Get(() => ((ComboBoxItem)box.Items[0]).Content));
                StringAssert.Contains(File.ReadAllText(Path.Combine(Data, "settings.json")), "\"Language\":\"vi\"");
            }
            finally { Do(() => box.SelectedValue = "en"); }
            Assert.AreEqual("en", Loc.Instance.Code);
        }

        [TestMethod]
        public void The_wheel_scrolls_the_page_and_changes_no_value()
        {
            var page = Get(() => Named<ScrollViewer>("PageSettings"));
            foreach (var name in new[] { "LanguageBox", "CountryBox" })
            {
                Do(() =>
                {
                    page.ScrollToTop();
                    page.UpdateLayout(); // it only scrolls then, which could be after the wheel and undo it
                });
                Assert.AreEqual(0, Get(() => page.VerticalOffset));
                var before = Get(() => Named<ComboBox>(name).SelectedIndex);
                Do(() =>
                {
                    Named<ComboBox>(name).Focus();
                    Named<ComboBox>(name).RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
                });
                Until(() => page.VerticalOffset > 0, "the page scrolls");
                Assert.AreEqual(before, Get(() => Named<ComboBox>(name).SelectedIndex), name);
            }
        }

        [TestMethod]
        public void The_rows_show_the_folder_and_the_versions()
        {
            Assert.AreEqual(Downloads, Get(() => Named<SettingRow>("FolderRow").Hint));
            StringAssert.StartsWith(Get(() => Named<SettingRow>("ToolRow").Hint), "2.8.3  ·  ");
            StringAssert.StartsWith(Get(() => Named<SettingRow>("AboutRow").Title), "IPA Tool GUI 1.");
        }

        [TestMethod]
        public void The_menus_have_what_left_the_page()
        {
            Launched.Clear();
            Choose("AboutMore", "about_project");
            Choose("AboutMore", "about_ipatool_repo");
            Choose("ToolMore", "ipatool_notes");
            Choose("ToolMore", "ipatool_open_folder");
            CollectionAssert.AreEqual(new[] { Updater.GuiRepoUrl, "https://github.com/" + Updater.Repo, Updater.ReleasesPage, AppPaths.BinDir }, Launched);

            Choose("SessionMore", "session_other");
            Until(() => Named<StackPanel>("PassphraseEditPanel").IsVisible, "the field for another passphrase is there");
            Choose("SessionMore", "session_other");
            Until(() => !Named<StackPanel>("PassphraseEditPanel").IsVisible, "and gone again");
        }

        private static ContextMenu _menu;

        [ClassInitialize]
        public static void Watch_the_menus(TestContext context) =>
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((s, e) => _menu = (ContextMenu)s));

        private static void Choose(string button, string key)
        {
            _menu = null;
            Click(button);
            Until(() => _menu != null, "the menu of " + button + " opens");
            Do(() =>
            {
                _menu.Items.Cast<MenuItem>().Single(i => (string)i.Header == Loc.T(key)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                _menu.IsOpen = false;
            });
        }
    }
}
