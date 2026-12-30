using System.Windows;
using IpaToolGui.Services;

namespace IpaToolGui.Controls
{
    /// <summary>
    /// A question in the app's own language and theme. A system message box has neither, and its buttons only say "Yes" and
    /// "No"; here the button says what is going to happen.
    /// </summary>
    public partial class ConfirmDialog : Window
    {
        /// <param name="action">What the button does, e.g. "Sign out".</param>
        /// <param name="danger">Something gets lost: the button is red, and Enter means "Cancel".</param>
        /// <param name="otherwise">What the other button says, when "Cancel" doesn't fit.</param>
        public ConfirmDialog(string question, string action, bool danger, string otherwise = null)
        {
            InitializeComponent();
            Title = "IPA Tool GUI";
            Question.Text = question;
            Yes.Content = action;
            if (otherwise != null) No.Content = otherwise;
            if (danger) Yes.Style = (Style)FindResource("DangerButton");
            Yes.IsDefault = !danger;
            SourceInitialized += (s, e) => ThemeManager.ApplyTitleBar(this);
            Loaded += (s, e) => (danger ? No : Yes).Focus();
        }

        private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
