using System;
using System.Linq;
using System.Windows;
using IpaToolGui.Services;

namespace IpaToolGui
{
    /// <summary>"Update &amp; restart" in Settings → About: this app replaces its own exe and starts it again.</summary>
    public partial class MainWindow
    {
        /// <summary>The version that was replaced just before this start, or null.</summary>
        internal static string UpdatedFrom { get; set; }

        /// <summary>Closes this window, then starts the given exe. Tests only look at which one.</summary>
        internal static Action<string> Restart { get; set; } = exe => ((App)Application.Current).RestartAs(exe, AppVersion);

        private bool _guiUpdating;

        private void UpdateGuiUpdateText()
        {
            if (_guiRelease == null) return;
            GuiUpdateText.Text = _guiUpdating ? Loc.F("tool_status_updating", _guiRelease.Version) : Loc.F("about_update_available", _guiRelease.Version, AppVersion);
        }

        private void GuiNotes_Click(object sender, RoutedEventArgs e) => OpenGuiReleasePage();
        private void OpenGuiReleasePage() => OpenPath(_guiRelease?.PageUrl ?? Updater.GuiRepoUrl + "/releases/latest");

        /// <summary>Restarting now would break something off: a download, an installation, or the setup of the tools.</summary>
        private bool TooBusyToRestart()
        {
            if (!_jobs.Any(j => j.CanCancel) && !_installing && !_uninstalling && !_updating && !_deviceToolsBusy) return false;
            ShowToast(Loc.T("toast_gui_busy"), ToastKind.Warning);
            return true;
        }

        private async void GuiUpdate_Click(object sender, RoutedEventArgs e)
        {
            var rel = _guiRelease;
            if (rel == null || _guiUpdating || TooBusyToRestart()) return;

            _guiUpdating = true;
            GuiUpdateButton.IsEnabled = false;
            GuiUpdateProgress.Visibility = Visibility.Visible;
            GuiUpdateProgress.IsIndeterminate = true;
            UpdateGuiUpdateText();
            try
            {
                var exe = SelfUpdate.ExePath;
                var fresh = await SelfUpdate.DownloadAsync(rel, exe, new Progress<double>(p =>
                {
                    GuiUpdateProgress.IsIndeterminate = p < 0;
                    if (p >= 0) GuiUpdateProgress.Value = p * 100;
                }));
                if (_closing || TooBusyToRestart()) return; // started meanwhile; the file is deleted at the next start

                SelfUpdate.Swap(exe, fresh);
                Restart(exe);
            }
            catch (UnauthorizedAccessException ex)
            {
                AppendLog(Loc.F("toast_gui_update_failed", ex.Message));
                ShowToast(Loc.T("toast_gui_no_access"), ToastKind.Warning);
                OpenGuiReleasePage();
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("toast_gui_update_failed", ex.Message));
                ShowToast(Loc.F("toast_gui_update_failed", ex.Message), ToastKind.Error);
            }
            finally
            {
                _guiUpdating = false;
                GuiUpdateButton.IsEnabled = true;
                GuiUpdateProgress.Visibility = Visibility.Collapsed;
                UpdateGuiUpdateText();
            }
        }

        /// <summary>At every start: says that the update worked, and deletes the exe from before.</summary>
        private void AfterGuiUpdate()
        {
            _ = SelfUpdate.CleanupAsync(SelfUpdate.ExePath);
            if (UpdatedFrom == null) return;
            AppendLog(Loc.F("toast_gui_updated", UpdatedFrom, AppVersion));
            ShowToast(Loc.F("toast_gui_updated", UpdatedFrom, AppVersion), ToastKind.Success);
        }
    }
}
