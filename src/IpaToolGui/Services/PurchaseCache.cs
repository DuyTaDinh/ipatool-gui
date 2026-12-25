using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IpaToolGui.Models;

namespace IpaToolGui.Services
{
    /// <summary>One owned app as last seen, with enough store info to show and filter it before the next refresh.</summary>
    public sealed class PurchaseEntry
    {
        public long Id { get; set; }
        public string BundleId { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public double Price { get; set; }
        public string FormattedPrice { get; set; }
        public string Platform { get; set; }
        public List<string> Platforms { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public string Seller { get; set; }
        public string Genre { get; set; }
        public string IconUrl { get; set; }
        public string MinOs { get; set; }
        public long SizeBytes { get; set; }

        public static PurchaseEntry From(AppItem a) => new PurchaseEntry
        {
            Id = a.Id, BundleId = a.BundleId, Name = a.Name, Version = a.Version, Price = a.Price, FormattedPrice = a.FormattedPrice,
            Platform = a.Platform, Platforms = a.Platforms, PurchaseDate = a.PurchaseDate, Seller = a.Seller, Genre = a.Genre,
            IconUrl = a.IconUrl, MinOs = a.MinOs, SizeBytes = a.SizeBytes,
        };

        public AppItem ToAppItem()
        {
            var a = new AppItem
            {
                Id = Id, BundleId = BundleId, Name = Name, Version = Version, Price = Price, FormattedPrice = FormattedPrice,
                Platform = Platform ?? "", Platforms = Platforms ?? new List<string>(), PurchaseDate = PurchaseDate?.ToUniversalTime(),
                Seller = Seller, Genre = Genre, MinOs = MinOs, SizeBytes = SizeBytes,
            };
            a.SetIcon(IconUrl);
            return a;
        }
    }

    /// <summary>
    /// The owned-apps lists of an Apple ID, one file per platform filter. It is only a cache: a missing, old or
    /// unreadable file means "load it again", never an error. The folder name is a hash, so it doesn't reveal the email.
    /// </summary>
    public static class PurchaseCache
    {
        public const int FormatVersion = 1;

        public sealed class FileData
        {
            public int Version { get; set; }
            public DateTime SavedAt { get; set; }
            public List<PurchaseEntry> Apps { get; set; }
        }

        private static string AccountFolder(string folder, string account)
        {
            using (var sha = SHA256.Create())
            {
                var hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(FavoritesStore.Key(account) ?? ""))).Replace("-", "").ToLowerInvariant();
                return Path.Combine(folder, hash.Substring(0, 24));
            }
        }

        public static string FilePath(string folder, string account, string platform) =>
            Path.Combine(AccountFolder(folder, account), (string.IsNullOrEmpty(platform) ? "all" : platform) + ".json");

        /// <summary>Signing out removes the list: it says what the person bought, and it is quick to load again.</summary>
        public static void Delete(string folder, string account) => DeleteAll(AccountFolder(folder, account));

        public static void DeleteAll(string folder)
        {
            try { Directory.Delete(folder, true); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { /* nothing saved, or in use */ }
        }

        public static FileData Load(string folder, string account, string platform)
        {
            try
            {
                var path = FilePath(folder, account, platform);
                if (!File.Exists(path)) return null;
                var data = Json.Deserialize<FileData>(File.ReadAllText(path, Encoding.UTF8));
                return data?.Version == FormatVersion && data.Apps != null ? data : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void Save(string folder, string account, string platform, IEnumerable<AppItem> apps)
        {
            var data = new FileData { Version = FormatVersion, SavedAt = DateTime.UtcNow, Apps = apps.Select(PurchaseEntry.From).ToList() };
            var path = FilePath(folder, account, platform);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, Json.Serialize(data), Encoding.UTF8);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        /// <summary>
        /// Fills gaps in a freshly loaded list from the cached one. ipatool knows only name, version and price; the rest
        /// comes from the store lookup, which can fail and has nothing for removed apps. Without the known minimum iOS
        /// and latest version, an app the phone can't run would be offered for installation.
        /// </summary>
        public static void Merge(IEnumerable<AppItem> fresh, IEnumerable<PurchaseEntry> cached)
        {
            var known = (cached ?? Enumerable.Empty<PurchaseEntry>()).Where(e => e.Id > 0).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var a in fresh)
            {
                if (!known.TryGetValue(a.Id, out var e)) continue;
                if (string.IsNullOrWhiteSpace(a.Name)) a.Name = e.Name;
                if (string.IsNullOrEmpty(a.BundleId)) a.BundleId = e.BundleId;
                if (string.IsNullOrEmpty(a.Seller)) a.Seller = e.Seller;
                if (string.IsNullOrEmpty(a.Genre)) a.Genre = e.Genre;
                if (string.IsNullOrEmpty(a.IconUrl)) a.SetIcon(e.IconUrl);
                if (string.IsNullOrEmpty(a.MinOs)) a.MinOs = e.MinOs;
                if (string.IsNullOrEmpty(a.FormattedPrice)) a.FormattedPrice = e.FormattedPrice;
                if (a.SizeBytes <= 0) a.SizeBytes = e.SizeBytes;
                if (string.IsNullOrEmpty(a.Version) || AppStatus.CompareVersions(a.Version, e.Version) < 0) a.Version = e.Version;
            }
        }
    }
}
