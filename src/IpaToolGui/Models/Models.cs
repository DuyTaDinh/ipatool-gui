using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IpaToolGui.Services;

namespace IpaToolGui.Models
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            Raise(name);
        }

        protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        /// <summary>Re-evaluates every binding on this object (after bulk updates or a language change).</summary>
        public void RefreshAll() => Raise(string.Empty);
    }

    public sealed class AppItem : Observable
    {
        public long Id { get; set; }
        public string BundleId { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public double Price { get; set; }
        public string FormattedPrice { get; set; }
        public string Platform { get; set; } = "";
        public List<string> Platforms { get; set; } = new List<string>();
        public DateTime? PurchaseDate { get; set; }

        // Store metadata from the public iTunes Lookup API.
        public bool HasStoreInfo { get; set; }
        public string Seller { get; set; }
        public string Genre { get; set; }
        public long SizeBytes { get; set; }
        public double Rating { get; set; }
        public long RatingCount { get; set; }
        public string MinOs { get; set; }
        public string ContentRating { get; set; }
        public string StoreUrl { get; set; }
        public string Description { get; set; }
        public string ReleaseNotes { get; set; }
        public DateTime? CurrentVersionDate { get; set; }
        /// <summary>First release date on the store; in the future for a pre-order app.</summary>
        public DateTime? ReleaseDate { get; set; }
        public List<string> Screenshots { get; set; } = new List<string>();
        public string IconUrl { get; private set; }
        public string LargeIconUrl { get; set; }

        private ImageSource _icon;
        /// <summary>Created when a card first shows it, so a long owned-apps list doesn't download every icon at once.</summary>
        public ImageSource IconImage => _icon ?? (_icon = string.IsNullOrEmpty(IconUrl) ? null : Images.FromUrl(IconUrl, 160));

        /// <summary>Current version in the App Store. <see cref="Version"/> can be older (favorites, owned apps).</summary>
        public string StoreVersion { get; set; }
        public string LatestVersion => !string.IsNullOrEmpty(StoreVersion) ? StoreVersion : Version;
        /// <summary>Store country (e.g. "VN") that was asked and doesn't list this app: removed, or never sold there.</summary>
        public string NotListedIn { get; set; }
        public bool NotListed => NotListedIn != null;
        public string NotListedText => NotListed ? Loc.F("app_not_listed", NotListedIn) : "";
        /// <summary>Second line of a row in Owned apps.</summary>
        public string OwnedText
        {
            get
            {
                var parts = new[] { Seller, HasVersion ? VersionText : null, SizeText, PurchaseDateText }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                return string.Join("  ·  ", parts.Count > 0 ? parts : new List<string> { BundleText });
            }
        }

        /// <summary>Position in the top chart; 0 elsewhere.</summary>
        public int Rank { get; set; }

        private bool _isSelected;
        /// <summary>Ticked in the owned-apps list.</summary>
        public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

        // Connected iPhone/iPad (see MainWindow.Device.cs).
        public DeviceInfo Device { get; private set; }
        public DeviceApp OnDevice { get; private set; }

        public void SetDevice(DeviceInfo device, DeviceApp installed)
        {
            if (Device == device && OnDevice == installed) return;
            Device = device;
            OnDevice = installed;
            RefreshAll();
        }

        public PrimaryAction Primary => AppStatus.Primary(this, Device, OnDevice);
        /// <summary>The main button would put this app on the device (or explains why it can't).</summary>
        public bool ShowInstall => Primary == PrimaryAction.Install || Primary == PrimaryAction.Update || Primary == PrimaryAction.NeedsOs;
        public string PrimaryText
        {
            get
            {
                switch (Primary)
                {
                    case PrimaryAction.Install: return Loc.F("card_install", Device.Kind);
                    case PrimaryAction.Update: return Loc.F("card_update", Device.Kind);
                    case PrimaryAction.NeedsOs: return Loc.F("card_needs_os", Device.OsName, MinOs);
                    default: return Loc.T("card_download");
                }
            }
        }
        public string PrimaryIcon
        {
            get
            {
                switch (Primary)
                {
                    case PrimaryAction.Install: return "\uE8EA";
                    case PrimaryAction.Update: return "\uE777";
                    case PrimaryAction.NeedsOs: return "\uE81C";
                    default: return "\uE896";
                }
            }
        }
        private DownloadJob _job;
        /// <summary>The download or installation of this app that is under way, or null.</summary>
        public DownloadJob Job
        {
            get => _job;
            set
            {
                if (_job == value) return;
                // Weak: a list can be loaded again while a job goes on, which must not keep the apps of the old one.
                if (_job != null) PropertyChangedEventManager.RemoveHandler(_job, Job_Changed, "");
                _job = value;
                if (_job != null) PropertyChangedEventManager.AddHandler(_job, Job_Changed, "");
                RaiseAction();
            }
        }
        private void Job_Changed(object sender, PropertyChangedEventArgs e) => RaiseAction();
        private void RaiseAction()
        {
            foreach (var name in new[] { nameof(IsBusy), nameof(ActionText), nameof(ActionIcon), nameof(ActionTooltip), nameof(ActionName) }) Raise(name);
        }

        public bool IsBusy => Job != null;
        /// <summary>On the main button of a card: what it does, or how far that is. Short, so that the app name has room.</summary>
        public string ActionText => IsBusy ? Job.ShortState : Primary == PrimaryAction.Install ? Loc.T("card_install_short") : Primary == PrimaryAction.Update ? Loc.T("card_update_short") : PrimaryText;
        public string ActionIcon => IsBusy ? Job.ShortIcon : PrimaryIcon;
        public string ActionTooltip => IsBusy ? Job.StatusText
            : Primary == PrimaryAction.NeedsOs ? Loc.F("card_needs_os_tooltip", Device.Kind, Device.OsName, Device.OsVersion)
            : ActionText != PrimaryText ? PrimaryText : null;
        /// <summary>The same without being short: for screen readers, and in the details of an app.</summary>
        public string ActionName => IsBusy ? Job.StateName : PrimaryText;
        public bool HasDeviceBadge => Device != null && OnDevice != null;
        public string DeviceBadgeText => HasDeviceBadge ? Loc.F("app_on_device", Device.Kind, OnDevice.Version) : "";
        public bool IsOutdatedOnDevice => HasDeviceBadge && AppStatus.IsOutdated(this, OnDevice);

        // Favorites (per Apple ID, see FavoritesStore).
        private bool _isFavorite;
        public bool IsFavorite { get => _isFavorite; set => Set(ref _isFavorite, value); }
        public DateTime? FavoritedAt { get; set; }
        /// <summary>Version stored with the favorite before this refresh; set only on the Favorites page.</summary>
        public string PreviousVersion { get; set; }
        public bool HasUpdate => !string.IsNullOrEmpty(PreviousVersion) && HasVersion && PreviousVersion != Version;
        public string UpdateText => HasUpdate ? Loc.F("app_fav_updated", PreviousVersion) : "";

        public void SetIcon(string url)
        {
            if (string.IsNullOrEmpty(url) || url == IconUrl) return;
            IconUrl = url;
            _icon = null;
            Raise(nameof(IconImage));
        }

        private static string ShortDate(DateTime d) => d.ToLocalTime().ToString("d", Loc.Instance.Culture);

        public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : (BundleId ?? Loc.F("app_id", Id));
        public string Initial => DisplayName.Length > 0 ? DisplayName.Substring(0, 1).ToUpperInvariant() : "?";
        public string Subtitle
        {
            get
            {
                var parts = new[] { Seller, Genre }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                if (parts.Count == 0) return Id > 0 ? Loc.F("app_id", Id) : Loc.T("app_no_info");
                return string.Join("  ·  ", parts);
            }
        }
        public bool HasBundle => !string.IsNullOrEmpty(BundleId);
        public string BundleText => HasBundle ? BundleId : Loc.F("app_id", Id);
        public bool HasVersion => !string.IsNullOrEmpty(Version);
        public string VersionText => "v" + Version;
        public bool HasSize => SizeBytes > 0;
        public string SizeText => Format.Size(SizeBytes);
        public bool IsFree => Price <= 0;
        public string PriceText => IsFree ? Loc.T("app_free") : (!string.IsNullOrEmpty(FormattedPrice) ? FormattedPrice : Price.ToString("0.##", CultureInfo.InvariantCulture));
        public bool HasRating => RatingCount > 0;
        public string RatingText => $"★ {Rating.ToString("0.0", CultureInfo.InvariantCulture)}  ({Format.Count(RatingCount)})";
        /// <summary>Pre-order: listed on the store but not released yet, so there is no IPA to download.</summary>
        public bool IsPreorder => ReleaseDate.HasValue && ReleaseDate.Value > DateTime.UtcNow;
        public string PreorderText => IsPreorder ? Loc.F("app_preorder", ShortDate(ReleaseDate.Value)) : "";
        public bool HasPurchaseDate => PurchaseDate.HasValue;
        public string PurchaseDateText => PurchaseDate.HasValue ? Loc.F("app_acquired", ShortDate(PurchaseDate.Value)) : "";
        public bool HasMinOs => !string.IsNullOrEmpty(MinOs);
        public string MinOsText => (Platform == "macos" ? "macOS " : "iOS ") + MinOs + "+";
        public bool HasStoreUrl => !string.IsNullOrEmpty(StoreUrl);
        public bool HasScreenshots => Screenshots.Count > 0;
        public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
        public bool HasReleaseNotes => !string.IsNullOrWhiteSpace(ReleaseNotes);
        public string ReleaseNotesTitle => CurrentVersionDate.HasValue
            ? Loc.F("app_whats_new_ver", Version, ShortDate(CurrentVersionDate.Value))
            : Loc.T("app_whats_new");
    }

    /// <summary>An App Store storefront country: two-letter code and English country name.</summary>
    public sealed class StoreCountry
    {
        public StoreCountry(string code)
        {
            Code = code.ToUpperInvariant();
            try { Name = Code == "XK" ? "Kosovo" : new RegionInfo(Code).EnglishName; }
            catch { Name = Code; }
        }

        public string Code { get; }
        public string Name { get; }
        /// <summary>Lower-case code as stored in settings.</summary>
        public string Value => Code.ToLowerInvariant();
        public override string ToString() => Code + " " + Name;
    }

    public enum JobState { Queued, Running, Done, Failed, Cancelled }

    /// <summary>The second half of a job: putting the finished IPA on the device.</summary>
    public enum InstallState { None, Waiting, Running, Done, Failed, Cancelled }

    public sealed class DownloadJob : Observable
    {
        public DownloadJob(AppItem app, string versionId, string versionLabel)
        {
            App = app;
            VersionId = versionId;
            VersionLabel = versionLabel;
            _status = Loc.T("job_waiting");
        }

        public AppItem App { get; }
        public string VersionId { get; }
        public string VersionLabel { get; }
        public CancellationTokenSource Cts { get; set; }
        /// <summary>A dropped file whose name doesn't say which app it is has no ID to show.</summary>
        public string Detail => (App.HasBundle || App.Id > 0 ? $"{App.BundleText}  ·  {VersionLabel}" : VersionLabel) +
                                (ShowAccounts && Account != null ? "  ·  " + Account : "");
        /// <summary>Several Apple IDs are saved, so it matters which one a job belongs to.</summary>
        public static bool ShowAccounts { get; set; }
        /// <summary>A dropped file whose name doesn't say which app it is has no details to show.</summary>
        public bool CanShowDetail => App.Id > 0 || App.HasBundle;

        private JobState _state;
        public JobState State
        {
            get => _state;
            set { Set(ref _state, value); RaiseState(); }
        }

        private InstallState _install;
        public InstallState Install
        {
            get => _install;
            set { Set(ref _install, value); RaiseState(); }
        }

        /// <summary>Continue with the installation as soon as the download finishes.</summary>
        public bool InstallWhenDone { get; set; }
        /// <summary>The device this job was started for. Another one that is plugged in meanwhile must not get the app.</summary>
        public DeviceInfo Target { get; set; }
        /// <summary>The connection broke after the whole file was on the device, which may finish alone.</summary>
        public bool MayStillFinish { get; set; }
        /// <summary>App version inside the downloaded file, read from its name.</summary>
        public string FileVersion { get; set; }
        private string _account;
        /// <summary>The Apple ID the job runs with, from the moment it is queued; null for files from an earlier session.</summary>
        public string Account { get => _account; set { Set(ref _account, value); Raise(nameof(Detail)); } }
        /// <summary>It failed for a reason that another Apple ID may not have: its country, or an app it doesn't own. Set before the state.</summary>
        public bool WrongAccount { get; set; }
        public bool OfferOtherAccount => WrongAccount && (State == JobState.Failed || Install == InstallState.Failed) && (App.Id > 0 || App.HasBundle) &&
            // A file from an earlier session doesn't say which version ID it was, so only the current version can be had again.
            (Account != null || AppStatus.CompareVersions(FileVersion, App.LatestVersion) >= 0);
        /// <summary>A device refused the signature: it isn't signed in with the Apple ID that downloaded the file.</summary>
        public bool Refused { get; set; }

        private bool _needsSignIn;
        /// <summary>Waits until its Apple ID is signed in again: the row offers that sign-in.</summary>
        public bool NeedsSignIn { get => _needsSignIn; set { Set(ref _needsSignIn, value); Raise(nameof(OfferSignIn)); } }
        /// <summary>Also checks the state: a job cancelled while it waited doesn't wait any more.</summary>
        public bool OfferSignIn => NeedsSignIn && State == JobState.Queued;

        /// <summary>How often it was tried again by itself after a problem that passes, like no network.</summary>
        public int Retries { get; set; }
        /// <summary>Says when it is tried again, while the queue waits for that; null otherwise.</summary>
        public string RetryText { get; set; }

        private string _deviceKind;
        /// <summary>"iPhone" / "iPad" while a device is ready, null otherwise.</summary>
        public string DeviceKind { get => _deviceKind; set { Set(ref _deviceKind, value); RaiseState(); } }

        private bool _onDevice;
        /// <summary>The device already has what is in this file.</summary>
        public bool OnDevice { get => _onDevice; set { Set(ref _onDevice, value); Raise(nameof(OfferInstall)); } }

        private void RaiseState()
        {
            foreach (var name in new[] { nameof(StateLabel), nameof(Tone), nameof(CanCancel), nameof(CanRetry), nameof(CanOpen), nameof(CanRemove), nameof(CanDelete), nameof(CanHide),
                                         nameof(ShowProgress), nameof(OfferInstall), nameof(InstallName), nameof(OfferOtherAccount), nameof(OfferSignIn), nameof(ShortState) }) Raise(name);
        }

        /// <summary>Also between the end of the download and joining the install queue, or the job would count as ended there.</summary>
        private bool Installing => Install == InstallState.Waiting || Install == InstallState.Running ||
                                   (State == JobState.Done && InstallWhenDone && Install == InstallState.None);

        /// <summary>Colour of the state chip: idle, active, good or bad.</summary>
        public string Tone
        {
            get
            {
                if (State == JobState.Running || Install == InstallState.Running) return "active";
                if (State == JobState.Failed || Install == InstallState.Failed) return "bad";
                return State == JobState.Done && Install != InstallState.Waiting && Install != InstallState.Cancelled ? "good" : "idle";
            }
        }

        public string StateLabel
        {
            get
            {
                switch (Install)
                {
                    case InstallState.Waiting: return Loc.T("job_state_queued");
                    case InstallState.Running: return Loc.T("job_state_installing");
                    case InstallState.Done: return Loc.T("job_state_installed");
                    case InstallState.Failed: return Loc.T("job_state_install_failed");
                    case InstallState.Cancelled: return Loc.T("job_state_cancelled");
                }

                switch (State)
                {
                    case JobState.Queued: return Loc.T("job_state_queued");
                    case JobState.Running: return Loc.T("job_state_running");
                    case JobState.Done: return Loc.T("job_state_done");
                    case JobState.Failed: return Loc.T("job_state_failed");
                    default: return Loc.T("job_state_cancelled");
                }
            }
        }

        public bool CanCancel => State == JobState.Queued || State == JobState.Running || Installing;
        public bool CanRetry => State == JobState.Failed || State == JobState.Cancelled;
        public bool CanOpen => State == JobState.Done && !Installing && OutputPath != null;
        /// <summary>A waiting job is cancelled first, so that it is reported like any other.</summary>
        public bool CanRemove => !CanCancel;
        /// <summary>Its file is on this computer and nothing uses it: the row offers to delete the file, not only to hide it.</summary>
        public bool CanDelete => CanOpen;
        /// <summary>Nothing on disk to delete (failed, cancelled): taking the row out of the list is all there is.</summary>
        public bool CanHide => CanRemove && !CanDelete;
        /// <summary>Did everything that was asked: downloaded, and installed when that was wanted.</summary>
        public bool Succeeded => State == JobState.Done && (Install == InstallState.Done || (Install == InstallState.None && !InstallWhenDone));
        /// <summary>Stopped by the user, who doesn't want it any more: nobody has to be told, and it isn't tried again unasked.</summary>
        public bool IsCancelled => State == JobState.Cancelled || Install == InstallState.Cancelled;
        public bool ShowProgress => CanCancel;
        public bool IsIpa => OutputPath != null && OutputPath.EndsWith(".ipa", StringComparison.OrdinalIgnoreCase);
        public bool CanInstall => DeviceKind != null && State == JobState.Done && !Installing && IsIpa;
        public bool OfferInstall => CanInstall && !OnDevice;
        public string InstallName => DeviceKind == null ? "" : Loc.F("card_install", DeviceKind);
        private bool HasPercent => CanCancel && !Indeterminate;
        /// <summary>For the app's card: "Downloading", or "45%" as soon as that is known. Both would be too wide in some languages.</summary>
        public string ShortState => HasPercent ? Loc.F("job_state_pct", "", (int)Progress).Trim() : StateLabel;
        public string StateName => HasPercent ? Loc.F("job_state_pct", StateLabel, (int)Progress) : StateLabel;
        /// <summary>Downloading, installing, or waiting for either.</summary>
        public string ShortIcon => State == JobState.Running ? "\uE896" : Install == InstallState.Running ? "\uE8EA" : "\uE823";

        private double _progress;
        public double Progress { get => _progress; set { Set(ref _progress, value); Raise(nameof(ShortState)); } }

        private bool _indeterminate = true;
        public bool Indeterminate { get => _indeterminate; set { Set(ref _indeterminate, value); Raise(nameof(ShortState)); } }

        private string _status;
        public string StatusText { get => _status; set => Set(ref _status, value); }

        private string _path;
        public string OutputPath { get => _path; set { _path = value; RaiseState(); } }
        /// <summary>The user asked for the file itself, so it stays after an installation.</summary>
        public bool KeepFile { get; set; }

        private long _size;
        /// <summary>How much room the file takes on the drive; 0 as long as there is none.</summary>
        public long SizeBytes { get => _size; set => Set(ref _size, value); }
    }

    public sealed class VersionItem : Observable
    {
        public string Id { get; set; }
        public bool IsLatest { get; set; }

        private string _display;
        public string DisplayVersion { get => _display; set { Set(ref _display, value); Raise(nameof(Title)); } }

        private DateTime? _releaseDate;
        public DateTime? ReleaseDate { get => _releaseDate; set { Set(ref _releaseDate, value); Raise(nameof(DateText)); } }

        private bool _failed;
        public bool Failed { get => _failed; set { Set(ref _failed, value); Raise(nameof(DateText)); } }

        private bool _loading;
        public bool Loading { get => _loading; set { Set(ref _loading, value); Raise(nameof(Title)); Raise(nameof(CanLoad)); } }

        private bool _loaded;
        public bool Loaded { get => _loaded; set { Set(ref _loaded, value); Raise(nameof(CanLoad)); } }

        public bool CanLoad => !Loading && !Loaded;
        public string Title => Loading ? Loc.T("version_loading") : (string.IsNullOrEmpty(DisplayVersion) ? Loc.T("version_unknown") : "v" + DisplayVersion);
        public string DateText => Failed
            ? Loc.T("version_info_failed")
            : ReleaseDate.HasValue ? Loc.F("version_released", ReleaseDate.Value.ToLocalTime().ToString("d", Loc.Instance.Culture)) : "";
        public string IdText => "ID " + Id;
        public string Label => string.IsNullOrEmpty(DisplayVersion) ? Loc.F("version_label_id", Id) : "v" + DisplayVersion;

        private bool _installs;
        /// <summary>The button of this row also installs the version (see the check box above the list).</summary>
        public bool Installs { get => _installs; set { Set(ref _installs, value); RefreshAll(); } }
        public string ActionText => Loc.T(Installs ? "card_install_short" : "version_download");
        public string ActionIcon => Installs ? "\uE8EA" : "\uE896";
        public string ActionName => ActionText + " " + Label;
    }

    public static class Images
    {
        public static ImageSource FromUrl(string url, int decodeWidth = 0, int decodeHeight = 0)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(url);
                if (decodeWidth > 0) bi.DecodePixelWidth = decodeWidth;
                if (decodeHeight > 0) bi.DecodePixelHeight = decodeHeight;
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
                return bi;
            }
            catch
            {
                return null;
            }
        }
    }
}
