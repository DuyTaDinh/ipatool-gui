using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IpaToolGui.Models;

namespace IpaToolGui.Services
{
    /// <summary>A download that hadn't finished when the app was closed.</summary>
    public sealed class SavedJob
    {
        public PurchaseEntry App { get; set; }
        public string VersionId { get; set; }
        public string VersionLabel { get; set; }
        /// <summary>The Apple ID it was started with. Never another one: a download can add a license to an Apple ID.</summary>
        public string Account { get; set; }
        /// <summary>It was to be installed on this device when done.</summary>
        public string DeviceUdid { get; set; }

        public static SavedJob From(DownloadJob job) => new SavedJob
        {
            App = PurchaseEntry.From(job.App),
            VersionId = job.VersionId,
            VersionLabel = job.VersionLabel,
            Account = job.Account,
            DeviceUdid = job.InstallWhenDone ? job.Target?.Udid : null,
        };
    }

    /// <summary>
    /// The downloads that are waiting or under way, so that they can be continued after a restart. ipatool continues
    /// a download from its .tmp file, so nothing is downloaded twice. Losing this file only loses that offer.
    /// </summary>
    public static class QueueStore
    {
        public const int FormatVersion = 1;

        public sealed class FileData
        {
            public int Version { get; set; }
            public List<SavedJob> Jobs { get; set; }
        }

        /// <summary>Only what still has to be downloaded. A finished file is listed from the download folder anyway.</summary>
        public static bool Unfinished(DownloadJob job) =>
            (job.State == JobState.Queued || job.State == JobState.Running) && (job.App.Id > 0 || job.App.HasBundle);

        /// <summary>Oldest first. Never throws: a missing or broken file means there is nothing to continue.</summary>
        public static List<SavedJob> Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return new List<SavedJob>();
                var data = Json.Deserialize<FileData>(File.ReadAllText(path, Encoding.UTF8));
                if (data?.Version != FormatVersion || data.Jobs == null) return new List<SavedJob>();
                return data.Jobs.Where(j => j?.App != null && (j.App.Id > 0 || !string.IsNullOrEmpty(j.App.BundleId))).ToList();
            }
            catch (Exception)
            {
                return new List<SavedJob>();
            }
        }

        /// <summary>Writes them oldest first, or removes the file when there are none.</summary>
        public static void Save(string path, IEnumerable<SavedJob> jobs)
        {
            var list = jobs.ToList();
            if (list.Count == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, Json.Serialize(new FileData { Version = FormatVersion, Jobs = list }), Encoding.UTF8);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
