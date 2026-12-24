using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IpaToolGui.Models;

namespace IpaToolGui.Services
{
    /// <summary>One starred app, with enough store info to show its card offline.</summary>
    public sealed class FavoriteEntry
    {
        public long Id { get; set; }
        public string BundleId { get; set; }
        public string Name { get; set; }
        public string Seller { get; set; }
        public string Genre { get; set; }
        public string Platform { get; set; }
        /// <summary>Platforms ipatool reported (1.2.0 and later); null in older files.</summary>
        public List<string> Platforms { get; set; }
        public string IconUrl { get; set; }
        /// <summary>Latest version seen on the store the last time the Favorites page refreshed.</summary>
        public string Version { get; set; }
        public DateTime AddedAt { get; set; }

        public AppItem ToAppItem()
        {
            var item = new AppItem
            {
                Id = Id,
                BundleId = BundleId,
                Name = Name,
                Seller = Seller,
                Genre = Genre,
                Platform = Platform ?? "",
                Platforms = Platforms ?? new List<string>(),
                Version = Version,
                FavoritedAt = AddedAt,
                IsFavorite = true,
            };
            item.SetIcon(IconUrl);
            return item;
        }

        internal void CopyFrom(AppItem app)
        {
            if (app.Id > 0) Id = app.Id;
            if (!string.IsNullOrEmpty(app.BundleId)) BundleId = app.BundleId;
            if (!string.IsNullOrWhiteSpace(app.Name)) Name = app.Name;
            if (!string.IsNullOrWhiteSpace(app.Seller)) Seller = app.Seller;
            if (!string.IsNullOrWhiteSpace(app.Genre)) Genre = app.Genre;
            if (!string.IsNullOrEmpty(app.IconUrl)) IconUrl = app.IconUrl;
            if (!string.IsNullOrEmpty(app.Version)) Version = app.Version;
            if (string.IsNullOrEmpty(Platform)) Platform = app.Platform ?? "";
            if (app.Platforms.Count > 0) Platforms = app.Platforms;
        }
    }

    /// <summary>
    /// Starred apps, kept per Apple ID (the email ipatool reports) in favorites.json.
    /// Signing out or resetting the session keeps them; signing in again shows them again.
    /// </summary>
    public sealed class FavoritesStore
    {
        public const int FormatVersion = 1;

        /// <summary>Serialized shape of favorites.json.</summary>
        public sealed class FileData
        {
            public int Version { get; set; } = FormatVersion;
            public Dictionary<string, List<FavoriteEntry>> Accounts { get; set; } = new Dictionary<string, List<FavoriteEntry>>();
        }

        private readonly FileData _data;

        private FavoritesStore(FileData data) => _data = data;

        /// <summary>Set when favorites.json could not be read; the bad file was kept next to it.</summary>
        public string LoadError { get; private set; }

        public static FavoritesStore Load()
        {
            var path = AppPaths.FavoritesFile;
            if (!File.Exists(path)) return new FavoritesStore(new FileData());

            try
            {
                var data = Json.Deserialize<FileData>(File.ReadAllText(path, Encoding.UTF8)) ?? new FileData();
                var accounts = new Dictionary<string, List<FavoriteEntry>>();
                foreach (var pair in data.Accounts ?? new Dictionary<string, List<FavoriteEntry>>())
                {
                    var key = Key(pair.Key);
                    if (key == null) continue;
                    if (!accounts.TryGetValue(key, out var list)) accounts[key] = list = new List<FavoriteEntry>();
                    list.AddRange((pair.Value ?? new List<FavoriteEntry>()).Where(e => e != null && (e.Id > 0 || !string.IsNullOrEmpty(e.BundleId))));
                }
                data.Accounts = accounts;
                return new FavoritesStore(data);
            }
            catch (Exception ex)
            {
                // Keep the unreadable file instead of overwriting it with an empty list on the next save.
                string backup = null;
                try
                {
                    backup = path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bad";
                    File.Move(path, backup);
                }
                catch
                {
                    // leave it in place
                }
                return new FavoritesStore(new FileData()) { LoadError = backup != null ? backup + ": " + ex.Message : ex.Message };
            }
        }

        /// <summary>Account key: the Apple ID email, trimmed and lower-case; null when signed out.</summary>
        public static string Key(string email) =>
            string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        public IReadOnlyList<FavoriteEntry> For(string account)
        {
            var key = Key(account);
            return key != null && _data.Accounts.TryGetValue(key, out var list) ? list : (IReadOnlyList<FavoriteEntry>)new FavoriteEntry[0];
        }

        public int Count(string account) => For(account).Count;

        public bool Contains(string account, AppItem app) => Find(account, app) != null;

        /// <summary>Stars or un-stars the app for this account; returns true when it is now a favorite.</summary>
        public bool Toggle(string account, AppItem app)
        {
            var key = Key(account);
            if (key == null || app == null || (app.Id <= 0 && string.IsNullOrEmpty(app.BundleId))) return false;

            if (!_data.Accounts.TryGetValue(key, out var list)) _data.Accounts[key] = list = new List<FavoriteEntry>();
            var existing = list.Where(e => Matches(e, app)).ToList();
            if (existing.Count > 0)
            {
                foreach (var e in existing) list.Remove(e);
                return false;
            }

            var entry = new FavoriteEntry { AddedAt = DateTime.UtcNow };
            entry.CopyFrom(app);
            list.Add(entry);
            return true;
        }

        /// <summary>Refreshes the stored name, icon and version from fresh store data. Call Save() afterwards.</summary>
        public void UpdateSnapshot(string account, AppItem app) => Find(account, app)?.CopyFrom(app);

        /// <summary>Writes favorites.json through a temp file so a crash can't leave it half-written.</summary>
        public bool Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                var path = AppPaths.FavoritesFile;
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, Json.Serialize(_data), Encoding.UTF8);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private FavoriteEntry Find(string account, AppItem app) =>
            app == null ? null : For(account).FirstOrDefault(e => Matches(e, app));

        /// <summary>Same App ID, or the same bundle ID when either side has no App ID yet.</summary>
        private static bool Matches(FavoriteEntry e, AppItem app)
        {
            if (e.Id > 0 && app.Id > 0) return e.Id == app.Id;
            return !string.IsNullOrEmpty(e.BundleId) && string.Equals(e.BundleId, app.BundleId, StringComparison.OrdinalIgnoreCase);
        }
    }
}
