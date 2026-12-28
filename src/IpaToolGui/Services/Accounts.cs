using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace IpaToolGui.Services
{
    /// <summary>
    /// One saved Apple ID. The first one uses ipatool's own folder, which a terminal shares. Every other one has a folder
    /// of its own that ipatool takes for the user's home, with its session, cookies and virtual device.
    /// </summary>
    public sealed class Account
    {
        /// <summary>Name of the folder under <see cref="AppPaths.AccountsDir"/>; empty for ipatool's own folder.</summary>
        public string Id { get; set; } = "";
        public string Email { get; set; }
        public string Name { get; set; }
        /// <summary>App Store country used with this Apple ID. ipatool doesn't report it, so it is what the user picked.</summary>
        public string Country { get; set; }

        /// <summary>The session has ended: only signing in again helps. Not saved, a start finds out by itself.</summary>
        [ScriptIgnore] public bool Expired { get; set; }
        /// <summary>Counts sign-ins, so that the failure of a command from before the last one says nothing about the new session.</summary>
        [ScriptIgnore] public int SignIns { get; set; }

        [ScriptIgnore] public bool IsDefault => Id.Length == 0;
        /// <summary>What ipatool gets as the user's home folder; null for its real one.</summary>
        [ScriptIgnore] public string Home => IsDefault ? null : Path.Combine(AppPaths.AccountsDir, Id);
        /// <summary>The file ipatool writes at the end of a sign-in and removes on signing out.</summary>
        [ScriptIgnore] public string SessionFile => Path.Combine(IsDefault ? AppPaths.IpaToolStateDir : Path.Combine(Home, ".ipatool"), "account");
        [ScriptIgnore] public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Email : Name;
        /// <summary>For the avatar: the first letters of the first and last name, or one letter of the email.</summary>
        [ScriptIgnore] public string Initials
        {
            get
            {
                var words = (DisplayName ?? "").Split(new[] { ' ', '@', '.' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0) return "?";
                var s = words.Length >= 2 && !DisplayName.Contains("@") ? $"{words[0][0]}{words[words.Length - 1][0]}" : words[0].Substring(0, 1);
                return s.ToUpperInvariant();
            }
        }

        private string KeyFile => Path.Combine(Home, "key");

        public static Account NewFolder() => new Account { Id = Guid.NewGuid().ToString("N").Substring(0, 8) };

        /// <summary>
        /// The passphrase of this account's session; null when Windows can't unlock it any more. It lies next to the
        /// session, so a folder is complete without accounts.json. ipatool's own folder uses the one in the settings.
        /// </summary>
        public string ReadPassphrase()
        {
            try { return Secrets.Unprotect(File.ReadAllText(KeyFile)); }
            catch (Exception ex) when (Secrets.IsUnreadable(ex)) { return null; }
        }

        /// <summary>
        /// Makes the folder ready for a sign-in. Its passphrase is its own: the one of ipatool's folder is made to be
        /// copied (to a terminal, to an AI agent) and must not open the other accounts, whose files hold the password.
        /// </summary>
        public void Prepare()
        {
            if (IsDefault || ReadPassphrase() != null) return;
            DeleteFolder(); // a session nobody can open any more
            Directory.CreateDirectory(Home);
            File.WriteAllText(KeyFile, Secrets.Protect(Secrets.NewPassphrase()));
        }

        /// <summary>
        /// Signs out by deleting the folder. `auth revoke` does no more than that (it doesn't contact Apple), and if an
        /// ipatool ever ignored the folder, revoking would end the session of the first account instead.
        /// </summary>
        public void DeleteFolder()
        {
            if (IsDefault || !Directory.Exists(Home)) return;
            if (File.Exists(SessionFile)) File.Delete(SessionFile); // first: without it the rest is worthless, and isn't picked up again
            Directory.Delete(Home, true);
        }
    }

    /// <summary>The saved Apple IDs (accounts.json) and the one in use. It holds no secrets.</summary>
    public sealed class AccountStore
    {
        public const int FormatVersion = 1;
        private static readonly Regex FolderName = new Regex("^[0-9a-f]{8}$", RegexOptions.Compiled);

        /// <summary>Serialized shape of accounts.json.</summary>
        public sealed class FileData
        {
            public int Version { get; set; } = FormatVersion;
            public string Active { get; set; }
            public List<Account> Accounts { get; set; } = new List<Account>();
        }

        private readonly FileData _data;

        private AccountStore(FileData data) => _data = data;

        /// <summary>Set when accounts.json could not be read; the bad file was kept next to it.</summary>
        public string LoadError { get; private set; }

        public IReadOnlyList<Account> All => _data.Accounts;
        public Account Active => _data.Accounts.FirstOrDefault(a => a.Id == _data.Active) ?? _data.Accounts.FirstOrDefault();
        public Account Default => _data.Accounts.FirstOrDefault(a => a.IsDefault);

        /// <param name="readOnly">For the command line, which runs next to the window: a file it can't read is left alone.</param>
        public static AccountStore Load(bool readOnly = false)
        {
            var path = AppPaths.AccountsFile;
            if (!File.Exists(path)) return new AccountStore(new FileData());
            try
            {
                var data = Json.Deserialize<FileData>(File.ReadAllText(path, Encoding.UTF8)) ?? new FileData();
                // Folder names become paths that get deleted, so nothing but the names this app makes is accepted.
                data.Accounts = (data.Accounts ?? new List<Account>())
                    .Where(a => a != null && FavoritesStore.Key(a.Email) != null && a.Id != null && (a.IsDefault || FolderName.IsMatch(a.Id)))
                    .GroupBy(a => a.Id).Select(g => g.First())
                    .GroupBy(a => FavoritesStore.Key(a.Email)).Select(g => g.First()).ToList();
                return new AccountStore(data);
            }
            catch (Exception ex) when (readOnly)
            {
                return new AccountStore(new FileData()) { LoadError = ex.Message };
            }
            catch (Exception ex)
            {
                string backup = null;
                try
                {
                    backup = path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bad";
                    File.Move(path, backup);
                }
                catch (Exception move) when (move is IOException || move is UnauthorizedAccessException) { backup = null; }
                return new AccountStore(new FileData()) { LoadError = backup != null ? backup + ": " + ex.Message : ex.Message };
            }
        }

        /// <summary>Through a temporary file, so a crash can't leave it half-written. False when it couldn't be saved.</summary>
        public bool Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                var tmp = AppPaths.AccountsFile + ".tmp";
                File.WriteAllText(tmp, Json.Serialize(_data), Encoding.UTF8);
                if (File.Exists(AppPaths.AccountsFile)) File.Replace(tmp, AppPaths.AccountsFile, null);
                else File.Move(tmp, AppPaths.AccountsFile);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public Account Find(string email)
        {
            var key = FavoritesStore.Key(email);
            return key == null ? null : _data.Accounts.FirstOrDefault(a => FavoritesStore.Key(a.Email) == key);
        }

        public void SetActive(Account account) => _data.Active = account?.Id;

        /// <summary>Adds an account that is in the list neither by its email nor by its folder.</summary>
        public void Add(Account account)
        {
            if (Find(account.Email) != null || _data.Accounts.Any(a => a.Id == account.Id)) throw new InvalidOperationException("The account is already saved.");
            _data.Accounts.Add(account);
        }

        public void Remove(Account account)
        {
            var wasActive = Active == account;
            _data.Accounts.Remove(account);
            if (wasActive) _data.Active = _data.Accounts.FirstOrDefault()?.Id;
        }

        /// <summary>The account's session is in another folder from now on.</summary>
        public void Move(Account account, string id)
        {
            var wasActive = Active == account;
            account.Id = id;
            if (wasActive) _data.Active = id;
        }

        public void Clear()
        {
            _data.Accounts.Clear();
            _data.Active = null;
        }

        /// <summary>
        /// Where a sign-in with this email runs: in the folder of the saved account, in ipatool's own folder when that is
        /// free, or in a new one. A session in ipatool's folder that the app can't open is only replaced while no account
        /// is saved, which is what signing in has always done.
        /// </summary>
        public Account TargetFor(string email)
        {
            if (Find(email) is Account saved) return saved;
            var first = new Account();
            return Default == null && (_data.Accounts.Count == 0 || !File.Exists(first.SessionFile)) ? first : Account.NewFolder();
        }

        /// <summary>
        /// Folders that no saved account uses: what a crash or a lost accounts.json leaves behind. Those with a session
        /// are returned, the others are deleted. Only at the start, before a sign-in can be using one.
        /// </summary>
        public List<Account> LostFolders()
        {
            var lost = new List<Account>();
            if (!Directory.Exists(AppPaths.AccountsDir)) return lost;
            foreach (var id in Directory.GetDirectories(AppPaths.AccountsDir).Select(Path.GetFileName))
            {
                if (!FolderName.IsMatch(id) || _data.Accounts.Any(a => a.Id == id)) continue;
                var account = new Account { Id = id };
                if (File.Exists(account.SessionFile) && account.ReadPassphrase() != null) lost.Add(account);
                else TryDelete(account);
            }
            return lost;
        }

        public static bool TryDelete(Account account)
        {
            try
            {
                account.DeleteFolder();
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false; // in use; the next start tries again
            }
        }
    }
}
