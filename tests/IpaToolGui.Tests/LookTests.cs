using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using IpaToolGui.Controls;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static IpaToolGui.Tests.UiHost;

namespace IpaToolGui.Tests
{
    /// <summary>Whether everybody can read and use the window: contrast, the keyboard, and screen readers.</summary>
    [TestClass]
    public class LookTests
    {
        [TestInitialize]
        public void Open_the_window() => new MainWindowTests().Open_owned_apps_with_phone_A();

        [TestCleanup]
        public void Clear() => new MainWindowTests().Clear_the_queue();

        // ------------------------------------------------------------------ colours

        private static ResourceDictionary Palette(string name) =>
            new ResourceDictionary { Source = new Uri("pack://application:,,,/IpaToolGui;component/Themes/Colors." + name + ".xaml") };

        private static double Luminance(Color c)
        {
            double Part(byte v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            double x = Luminance(a), y = Luminance(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        [TestMethod]
        public void Texts_can_be_read_in_both_themes()
        {
            // Text on its background, as used in the window. WCAG asks for 4.5 : 1, and 3 : 1 for the outline of a control.
            var texts = new[]
            {
                "White AccentBrush", "White AccentHoverBrush", "White AccentPressedBrush", "AccentTextBrush CardBrush", "AccentTextBrush AccentSoftBrush", "AccentTextBrush PageBrush",
                "TextBrush CardBrush", "TextBrush PageBrush", "SubtleTextBrush CardBrush", "SubtleTextBrush PageBrush", "SubtleTextBrush AccentSoftBrush", "SubtleTextBrush SoftFillBrush",
                "SubtleTextBrush RowBrush", "ChipTextBrush SoftFillBrush", "FieldLabelBrush SoftFillBrush", "PlaceholderBrush InputBrush",
                "SuccessBrush SuccessSoftBrush", "WarningBrush WarningSoftBrush", "DangerBrush DangerSoftBrush", "DangerBrush DangerHoverBrush", "DangerBrush CardBrush", "WarningBrush CardBrush",
                "ErrorTextBrush DangerSoftBrush", "WarningTextBrush WarningSoftBrush", "InfoTextBrush AccentSoftBrush",
                "SidebarTextBrush SidebarBrush", "SidebarMutedBrush SidebarBrush", "SidebarMutedBrush SidebarCardBrush", "LogTextBrush LogBrush", "White TooltipBrush",
            };
            var outlines = new[] { "CheckBorderBrush InputBrush", "CheckBorderBrush CardBrush", "AccentTextBrush CardBrush", "AccentTextBrush PageBrush" };
            var bad = Get(() => new[] { "Light", "Dark" }.SelectMany(theme =>
            {
                var palette = Palette(theme);
                Color Of(string key) => key == "White" ? Colors.White : ((SolidColorBrush)palette[key]).Color;
                IEnumerable<string> Check(string[] pairs, double least) => pairs.Select(p => p.Split(' '))
                    .Where(p => Contrast(Of(p[0]), Of(p[1])) < least).Select(p => $"{theme}: {p[0]} on {p[1]} {Contrast(Of(p[0]), Of(p[1])):0.00}");
                return Check(texts, 4.5).Concat(Check(outlines, 3)).ToList();
            }).ToList());
            Assert.AreEqual(0, bad.Count, string.Join("\n", bad));
        }

        [TestMethod]
        public void Both_palettes_have_the_same_colours() =>
            Assert.AreEqual("", Get(() => string.Join(", ", Palette("Light").Keys.Cast<string>().OrderBy(k => k).Except(Palette("Dark").Keys.Cast<string>())
                .Concat(Palette("Dark").Keys.Cast<string>().Except(Palette("Light").Keys.Cast<string>())))));

        // ------------------------------------------------------------------ keyboard

        [TestMethod]
        public void Everything_shows_where_the_keyboard_is()
        {
            var without = Get(() => new[] { "PrimaryButton", "SecondaryButton", "GhostButton", "DangerButton", "IconButton", "ActionTile", "SidebarButton", "SidebarIconButton", "LinkArea", "SidebarCardButton", "NavButton", "Pill", "Check", "Switch", "SelectBox" }
                .Where(key =>
                {
                    for (var style = (Style)Application.Current.FindResource(key); style != null; style = style.BasedOn)
                        if (style.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == FrameworkElement.FocusVisualStyleProperty) is Setter setter) return !(setter.Value is Style);
                    return true;
                }).ToList());
            Assert.AreEqual("", string.Join(", ", without));
        }

        private static string Focused => Get(() => (FocusManager.GetFocusedElement(UiHost.Window) as FrameworkElement)?.Name);

        [TestMethod]
        public void A_dialog_takes_the_keyboard_and_gives_it_back()
        {
            Open("NavPurchases");
            Do(() => Named<TextBox>("PurchaseFilterBox").Focus());
            Do(() => MainWindowTests.Invoke("ShowDetailAsync", MainWindowTests.Owned.First()));
            Assert.IsTrue(Visible("DetailOverlay"), "it opens at once, whatever the store is doing");
            Do(() =>
            {
                MainWindowTests.Invoke("CloseDetail");
                MainWindowTests.Invoke("ShowDetailAsync", MainWindowTests.Owned.First());
                MainWindowTests.Invoke("RefreshDeviceFlags"); // refreshes the details, too
                Assert.AreEqual(Visibility.Collapsed, Named<Border>("DetailNoInfo").Visibility, "the store hasn't answered yet");
                Assert.AreEqual(Visibility.Visible, Named<Spinner>("DetailLoading").Visibility);
            });
            Until(() => (FocusManager.GetFocusedElement(UiHost.Window) as FrameworkElement)?.Name == "DetailScroll", "the keyboard is in the dialog");
            Do(() => MainWindowTests.Invoke("CloseDetail"));
            Assert.AreEqual("PurchaseFilterBox", Focused);

            Do(() => MainWindowTests.Invoke("OpenVersionsAsync", MainWindowTests.Owned.First()));
            Until(() => (FocusManager.GetFocusedElement(UiHost.Window) as FrameworkElement)?.Name == "VersionsInstallCheck", "the keyboard is in the list of versions");
            Open("NavSettings"); // the box is gone when the dialog closes
            Do(() => MainWindowTests.Invoke("CloseVersions"));
            Assert.AreEqual("NavSettings", Focused);
            Do(() => MainWindowTests.Invoke("ShowDetailAsync", MainWindowTests.Owned.First()));
            Do(() => MainWindowTests.Invoke("ShowLogin", null, true));
            Do(() => MainWindowTests.Invoke("LoginClose_Click", null, null));
            Assert.AreEqual("DetailScroll", Focused, "the dialog below gets it");
            Do(() => MainWindowTests.Invoke("CloseDetail"));
            foreach (var overlay in new[] { "DetailOverlay", "VersionsOverlay", "LoginOverlay", "SetupOverlay" })
                Assert.AreEqual(KeyboardNavigationMode.Cycle, Get(() => KeyboardNavigation.GetTabNavigation(Named<Grid>(overlay))), overlay + ": Tab stays inside");
        }

        [TestMethod]
        public void A_message_that_is_gone_is_gone_for_the_keyboard_too()
        {
            Open("NavPurchases");
            Do(() => MainWindowTests.Invoke("InstallApp", MainWindowTests.Owned.First(a => a.Name == "Beta"), null, null));
            Assert.IsTrue(Visible("ToastView"));
            Until(() => !Named<Button>("ToastView").IsVisible && Named<Border>("Toast").Opacity == 0, "it has faded out", seconds: 12);
        }

        // ------------------------------------------------------------------ screen readers

        private static IEnumerable<FrameworkElement> Below(DependencyObject o)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                var child = VisualTreeHelper.GetChild(o, i);
                if (child is FrameworkElement e && e.IsVisible) yield return e;
                foreach (var x in Below(child)) yield return x;
            }
        }

        /// <summary>Controls that a screen reader would only call "button", or read as an unknown character.</summary>
        private static string Nameless(string where) => Get(() =>
        {
            UiHost.Window.UpdateLayout();
            return string.Join("\n", Below((DependencyObject)UiHost.Window.Content)
                .Where(e => e.TemplatedParent == null || e.TemplatedParent is ContentPresenter)
                .Where(e => e is Button || e is RadioButton || e is CheckBox || e is ComboBox || e is PasswordBox || (e is TextBox t && !t.IsReadOnly))
                .Where(e =>
                {
                    var name = UIElementAutomationPeer.CreatePeerForElement(e)?.GetName() ?? "";
                    return name.Trim().Length == 0 || name.Any(c => c >= '\uE000' && c <= '\uF8FF') || name.StartsWith("IpaToolGui.") || name.StartsWith("System.");
                })
                .Select(e => $"{where}: {e.GetType().Name} {e.Name} {(e as ButtonBase)?.Content}"));
        });

        [TestMethod]
        public void Every_control_has_a_name()
        {
            var bad = new List<string>();
            foreach (var page in new[] { "NavSearch", "NavFavorites", "NavPurchases", "NavDevice", "NavDownloads", "NavLog", "NavSettings" })
            {
                Open(page);
                bad.Add(Nameless(page));
            }
            Open("NavPurchases");
            Do(() => MainWindowTests.Owned.First().IsSelected = true);
            bad.Add(Nameless("ticked"));
            Do(() => MainWindowTests.Owned.First().IsSelected = false);
            Do(() => MainWindowTests.Invoke("InstallApp", MainWindowTests.Owned.First(a => a.Name == "Delta"), null, null)); // the phone refuses it, so its row has all the buttons
            Until(() => MainWindowTests.Jobs.Any(j => j.Install == InstallState.Failed), "a row in Downloads");
            Open("NavDownloads");
            bad.Add(Nameless("a failed installation"));
            Do(() => MainWindowTests.Invoke("ShowDetailAsync", MainWindowTests.Owned.First()));
            bad.Add(Nameless("details"));
            Do(() => MainWindowTests.Invoke("CloseDetail"));
            Do(() => MainWindowTests.Invoke("OpenVersionsAsync", MainWindowTests.Owned.First()));
            Until(() => Named<ItemsControl>("VersionsList").Items.Count == 3, "the versions are listed");
            bad.Add(Nameless("versions"));
            Do(() => MainWindowTests.Invoke("CloseVersions"));
            Do(() => MainWindowTests.Invoke("ShowLogin", null, true));
            bad.Add(Nameless("sign-in"));
            Do(() => MainWindowTests.Invoke("SetLogin2fa", true));
            bad.Add(Nameless("code"));
            Do(() => MainWindowTests.Invoke("LoginClose_Click", null, null));
            Assert.AreEqual("", string.Join("\n", bad.Where(b => b.Length > 0)));
        }

        // ------------------------------------------------------------------ words

        [TestMethod]
        public void A_question_says_what_its_button_does()
        {
            Do(() =>
            {
                var harmless = new ConfirmDialog("Install it there?", "Install on iPad", danger: false);
                var danger = new ConfirmDialog("Sign out?", "Sign out", danger: true);
                Assert.AreEqual("Install on iPad", ((Button)harmless.FindName("Yes")).Content);
                Assert.IsTrue(((Button)harmless.FindName("Yes")).IsDefault);
                Assert.IsFalse(((Button)danger.FindName("Yes")).IsDefault, "Enter doesn't lose anything");
                Assert.IsTrue(((Button)danger.FindName("No")).IsCancel);
                Assert.AreSame(Application.Current.FindResource("DangerButton"), ((Button)danger.FindName("Yes")).Style);
                harmless.Close();
                danger.Close();
            });
        }

        [TestMethod]
        public void The_button_of_a_card_stays_narrow_in_every_language()
        {
            var wide = Get(() =>
            {
                var bad = new List<string>();
                foreach (var lang in new[] { "en", "vi", "zh-Hans", "ko", "tr", "ru" })
                {
                    Loc.Instance.SetLanguage(lang);
                    foreach (var text in new[] { "card_install_short", "card_update_short", "card_download", "job_state_queued", "job_state_running", "job_state_installing" }.Select(Loc.T))
                    {
                        var label = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, FontFamily = (FontFamily)Application.Current.FindResource("UiFont") };
                        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        var width = label.DesiredSize.Width + 13 + 8 + 34; // icon, its margin, padding and border
                        if (width > 150) bad.Add($"{lang} \"{text}\" {width:0}");
                    }
                }
                Loc.Instance.SetLanguage("en");
                return bad;
            });
            Assert.AreEqual("", string.Join(", ", wide));
        }
    }
}
