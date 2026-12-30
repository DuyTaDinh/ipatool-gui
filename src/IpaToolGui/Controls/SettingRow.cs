using System.Windows;
using System.Windows.Controls;

namespace IpaToolGui.Controls
{
    /// <summary>
    /// One line of the Settings page: an icon, what it is, and its control on the right (the content).
    /// The explanation waits behind an info button, so that the page can be read at a glance. Looks: Themes/Theme.xaml.
    /// </summary>
    public sealed class SettingRow : ContentControl
    {
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(SettingRow));
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingRow));
        public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string), typeof(SettingRow));
        public static readonly DependencyProperty InfoProperty = DependencyProperty.Register(nameof(Info), typeof(string), typeof(SettingRow));

        public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        /// <summary>A few words under the title: the current value, or what somebody has to know before using it.</summary>
        public string Hint { get => (string)GetValue(HintProperty); set => SetValue(HintProperty, value); }
        /// <summary>The whole explanation, for the info button. Without it there is no button.</summary>
        public string Info { get => (string)GetValue(InfoProperty); set => SetValue(InfoProperty, value); }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (!(GetTemplateChild("PART_Info") is Button info) || !(info.ToolTip is ToolTip tip)) return;
            // A tooltip only comes with the mouse, and a click hides it: with a click, Enter or a finger it opens and stays.
            info.Click += (s, e) =>
            {
                tip.PlacementTarget = info;
                tip.IsOpen = true;
            };
            info.MouseLeave += (s, e) => tip.IsOpen = false;
            info.LostKeyboardFocus += (s, e) => tip.IsOpen = false;
            Unloaded += (s, e) => tip.IsOpen = false;
        }
    }
}
