using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using IpaToolGui.Models;
using IpaToolGui.Services;

namespace IpaToolGui
{
    /// <summary>
    /// Downloads that survive a restart. The queue is written whenever it changes; the next start offers to continue
    /// what hadn't finished, and doesn't start it unasked: quitting stopped those downloads on purpose.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>From the last session, until the user continues or discards them. Saved again with the queue meanwhile.</summary>
        private List<SavedJob> _restorable;
        private DispatcherTimer _queueSaveTimer;

        /// <summary>Read before anything is queued: a save before the offer is shown keeps what the last session left.</summary>
        private void InitQueueStore()
        {
            var saved = QueueStore.Load(AppPaths.QueueFile);
            _restorable = saved.Count > 0 ? saved : null;
            _queueSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _queueSaveTimer.Tick += (s, e) =>
            {
                _queueSaveTimer.Stop();
                if (!_closing) SaveQueueNow();
            };
            _jobs.CollectionChanged += (s, e) =>
            {
                foreach (var job in e.NewItems?.OfType<DownloadJob>() ?? Enumerable.Empty<DownloadJob>())
                    PropertyChangedEventManager.AddHandler(job, Job_SavedPartChanged, "");
                SaveQueueSoon();
            };
        }

        private void Job_SavedPartChanged(object sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(DownloadJob.State) || e.PropertyName == nameof(DownloadJob.Account)) SaveQueueSoon();
        }

        private void SaveQueueSoon()
        {
            if (_closing || _queueSaveTimer == null) return;
            _queueSaveTimer.Stop();
            _queueSaveTimer.Start();
        }

        /// <summary>Oldest first, like the queue runs. What the last session left waits in the file until it is decided on.</summary>
        private void SaveQueueNow()
        {
            _queueSaveTimer?.Stop();
            // What was queued again meanwhile is saved once, as part of the queue.
            var jobs = (_restorable ?? new List<SavedJob>()).Where(s => !InQueue(s)).Concat(_jobs.Where(QueueStore.Unfinished).Reverse().Select(SavedJob.From));
            try { QueueStore.Save(AppPaths.QueueFile, jobs); }
            catch (Exception ex) { AppendLog(Loc.F("log_queue_save_failed", ex.Message)); }
        }

        /// <summary>At start, once the Apple IDs are known.</summary>
        private void OfferRestoredQueue()
        {
            var saved = (_restorable ?? new List<SavedJob>()).Where(s => !InQueue(s)).ToList();
            _restorable = saved.Count > 0 ? saved : null;
            UpdateRestoreBanner();
            if (_restorable != null) ShowToast(Loc.F("toast_queue_restored", saved.Count), ToastKind.Info, inDownloads: true);
            SaveQueueSoon(); // without what was asked for again meanwhile, or a file that couldn't be read
        }

        private bool InQueue(SavedJob s) => _jobs.Any(j => j.CanCancel && j.App.Platform == (s.App.Platform ?? "") && j.VersionId == s.VersionId &&
            (s.App.Id > 0 ? j.App.Id == s.App.Id : j.App.BundleId == s.App.BundleId));

        private void UpdateRestoreBanner()
        {
            RestoreBanner.Visibility = _restorable != null ? Visibility.Visible : Visibility.Collapsed;
            if (_restorable == null) return;
            var names = _restorable.Select(s => s.App.ToAppItem().DisplayName).ToList();
            var shown = string.Join(", ", names.Take(3)) + (names.Count > 3 ? ", …" : "");
            RestoreText.Text = Loc.F("queue_restore_text", names.Count, shown);
        }

        private void RestoreContinue_Click(object sender, RoutedEventArgs e)
        {
            var saved = _restorable ?? new List<SavedJob>();
            _restorable = null;
            UpdateRestoreBanner();
            foreach (var s in saved.Where(s => !InQueue(s)))
            {
                // Installed only on the device it was meant for, and only if that one is here now. Otherwise it is downloaded,
                // and its row offers the installation as soon as a device is ready.
                var target = s.DeviceUdid != null && _device?.Udid == s.DeviceUdid ? _device : null;
                var app = s.App.ToAppItem();
                // The job keeps its Apple ID. One that was removed meanwhile makes it fail with that reason, never use another.
                _jobs.Insert(0, new DownloadJob(app, s.VersionId, s.VersionLabel ?? app.VersionText)
                {
                    State = JobState.Queued, InstallWhenDone = target != null, Target = target, DeviceKind = _device?.Kind, Account = s.Account,
                });
            }
            UpdateWaitingJobs();
            UpdateDownloadBadge();
            SaveQueueSoon();
            _ = ProcessQueueAsync();
        }

        private void RestoreDiscard_Click(object sender, RoutedEventArgs e)
        {
            _restorable = null;
            UpdateRestoreBanner();
            SaveQueueNow();
        }
    }
}
