using System.Collections.ObjectModel;
using System.Diagnostics;
using Zidimi.Core.Commands;
using Zidimi.Core.Localization;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.Windows.Shell;
using ThemeMode = Zidimi.DownloadManager.Models.ThemeMode;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly DownloadEngine _engine;
    private readonly ThemeManager _themes;
    private readonly Localization.LocalizationManager _loc;
    private readonly IShellFolderPicker _folderPicker;

    public SettingsViewModel(
        SettingsService settings,
        DownloadEngine engine,
        ThemeManager themes,
        Localization.LocalizationManager loc,
        IShellFolderPicker folderPicker)
    {
        _settings = settings;
        _engine = engine;
        _themes = themes;
        _loc = loc;
        _folderPicker = folderPicker;

        var current = settings.Settings;

        // General
        _startWithWindows = SystemAutomationService.IsStartWithWindowsEnabled();
        _startMinimizedToTray = current.StartMinimizedToTray;
        _closeToTray = current.CloseToTray;
        _confirmExitWhenDownloading = current.ConfirmExitWhenDownloading;
        _notifyOnComplete = current.NotifyOnComplete;
        _playSoundOnComplete = current.PlaySoundOnComplete;
        _monitorClipboard = current.MonitorClipboard;
        _autoOpenAddDialogOnClipboard = current.AutoOpenAddDialogOnClipboard;
        _showDropBox = current.ShowDropBox;

        // Downloads
        _downloadFolder = current.DownloadFolder;
        _conflictAction = current.ConflictAction;
        _autoStartDownloads = current.AutoStartDownloads;
        _deletePartialOnRemove = current.DeletePartialOnRemove;
        _preDownloadAction = current.PreDownloadAction;
        _progressWindowMode = current.ProgressWindowMode;
        _showCompleteWindowOnComplete = current.ShowCompleteWindowOnComplete;
        _keepServerTimestamp = current.KeepServerTimestamp;

        // Categories
        _organizeByCategoryFolders = current.OrganizeByCategoryFolders;
        _videoFolder = current.VideoFolder ?? string.Empty;
        _musicFolder = current.MusicFolder ?? string.Empty;
        _documentsFolder = current.DocumentsFolder ?? string.Empty;
        _programsFolder = current.ProgramsFolder ?? string.Empty;
        _archivesFolder = current.ArchivesFolder ?? string.Empty;
        _imagesFolder = current.ImagesFolder ?? string.Empty;
        _tempFolder = current.TempFolder;
        _clipboardExtensions = current.ClipboardExtensions;
        _clipboardExcludedSites = current.ClipboardExcludedSites;

        // Connection
        _maxConcurrent = current.MaxConcurrentDownloads;
        _segments = current.SegmentsPerDownload;
        _minSegmentSizeMB = current.MinSegmentSizeMB;
        _networkTimeoutSeconds = current.NetworkTimeoutSeconds;
        _maxRetries = current.MaxRetries;
        _retryIntervalSeconds = current.RetryIntervalSeconds;
        _selectedUserAgentPreset = current.UserAgentPreset;
        _customUserAgent = current.CustomUserAgent;
        _preallocateDiskSpace = current.PreallocateDiskSpace;

        // Bandwidth
        _enableSpeedLimit = current.EnableSpeedLimit;
        _speedLimitKBps = current.SpeedLimitKBps;
        _enableScheduledSpeedLimit = current.EnableScheduledSpeedLimit;
        _scheduleStartTime = current.ScheduleStartTime;
        _scheduleEndTime = current.ScheduleEndTime;
        _scheduledSpeedLimitKBps = current.ScheduledSpeedLimitKBps;
        _highBandwidthLimitKBps = current.HighBandwidthLimitKBps;
        _mediumBandwidthLimitKBps = current.MediumBandwidthLimitKBps;
        _lowBandwidthLimitKBps = current.LowBandwidthLimitKBps;

        // Proxy
        _proxyType = current.ProxyType;
        _proxyHost = current.ProxyHost;
        _proxyPort = current.ProxyPort;
        _proxyUsername = current.ProxyUsername;
        _proxyPassword = current.ProxyPassword;
        _bypassProxyForLocal = current.BypassProxyForLocal;
        _proxyBypassList = current.ProxyBypassList;
        _captureLinksFromBrowser = current.CaptureLinksFromBrowser;

        // Automation
        _actionOnAllCompleted = current.ActionOnAllCompleted;
        _autoResumeOnStartup = current.AutoResumeOnStartup;
        _enableAntivirusScan = current.EnableAntivirusScan;
        _antivirusProgramPath = current.AntivirusProgramPath;
        _antivirusArguments = current.AntivirusArguments;
        _preventSleep = current.PreventSleep;
        _enableLogging = current.EnableLogging;
        _updateMode = current.UpdateMode;

        // Appearance
        _themeMode = current.ThemeMode;
        _selectedLanguage = loc.AvailableLanguages.FirstOrDefault(l =>
            l.Code.Equals(loc.CurrentLanguageCode, StringComparison.OrdinalIgnoreCase))
            ?? loc.AvailableLanguages.FirstOrDefault();
        _showSpeedInTitle = current.ShowSpeedInTitle;

        // Notifications
        _notifyOnError = current.NotifyOnError;
        _notifyUntilExit = current.NotifyUntilExit;
        _doNotDisturbFullScreen = current.DoNotDisturbFullScreen;

        // BitTorrent
        _torrentEnabled = current.TorrentEnabled;
        _torrentUploadLimitKBps = current.TorrentUploadLimitKBps;
        _torrentSeedRatio = current.TorrentSeedRatio;
        _torrentEncryption = current.TorrentEncryption;
        _torrentDht = current.TorrentDht;
        _torrentListenPort = current.TorrentListenPort;

        // Site logins
        foreach (var login in current.SiteLogins)
        {
            SiteLogins.Add(new SiteLoginRow { Pattern = login.Pattern, Username = login.Username, Password = login.Password });
        }

        // Commands
        BrowseFolderCommand = new RelayCommand(BrowseFolder);
        BrowseVideoFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => VideoFolder = p, VideoFolder));
        BrowseMusicFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => MusicFolder = p, MusicFolder));
        BrowseDocumentsFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => DocumentsFolder = p, DocumentsFolder));
        BrowseProgramsFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => ProgramsFolder = p, ProgramsFolder));
        BrowseArchivesFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => ArchivesFolder = p, ArchivesFolder));
        BrowseImagesFolderCommand = new RelayCommand(() => BrowseCategoryFolder(p => ImagesFolder = p, ImagesFolder));
        BrowseAntivirusCommand = new RelayCommand(BrowseAntivirus);

        SaveCommand = new RelayCommand(Save);
        ApplyCommand = new RelayCommand(Apply);
        ResetDefaultsCommand = new RelayCommand(ResetDefaults);
        CancelCommand = new RelayCommand(Cancel);
        AddSiteLoginCommand = new RelayCommand(() => SiteLogins.Add(new SiteLoginRow()));
        RemoveSiteLoginCommand = new RelayCommand<SiteLoginRow>(row => { if (row is not null) SiteLogins.Remove(row); });
        OpenExtensionFolderCommand = new RelayCommand(OpenExtensionFolder);
        InstallNativeHostCommand = new RelayCommand(InstallNativeHost);
        BrowseTempFolderCommand = new RelayCommand(BrowseTempFolder);
        SetDefaultTorrentCommand = new RelayCommand(SetDefaultTorrent);
        ExportSettingsCommand = new RelayCommand(ExportSettings);
        ImportSettingsCommand = new RelayCommand(ImportSettings);
    }

    private string _nativeHostStatus = string.Empty;

    public string NativeHostStatus { get => _nativeHostStatus; private set => SetProperty(ref _nativeHostStatus, value); }

    public RelayCommand InstallNativeHostCommand { get; }

    private void InstallNativeHost()
    {
        var (ok, detail) = NativeHostRegistry.Install();
        NativeHostStatus = ok
            ? _loc.Get("Dialogs.Settings.Browser.RegisterNativeHostSuccess", detail)
            : _loc.Get("Dialogs.Settings.Browser.RegisterNativeHostError", detail);
    }

    public event EventHandler<bool>? CloseRequested;

    private SettingsCategory _selectedCategory = SettingsCategory.General;

    public SettingsCategory SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    // General
    private bool _startWithWindows;
    private bool _startMinimizedToTray;
    private bool _closeToTray;
    private bool _confirmExitWhenDownloading;
    private bool _notifyOnComplete;
    private bool _playSoundOnComplete;
    private bool _monitorClipboard;
    private bool _autoOpenAddDialogOnClipboard;
    private bool _showDropBox;

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set => SetProperty(ref _startWithWindows, value);
    }

    public bool StartMinimizedToTray
    {
        get => _startMinimizedToTray;
        set => SetProperty(ref _startMinimizedToTray, value);
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set => SetProperty(ref _closeToTray, value);
    }

    public bool ConfirmExitWhenDownloading
    {
        get => _confirmExitWhenDownloading;
        set => SetProperty(ref _confirmExitWhenDownloading, value);
    }

    public bool NotifyOnComplete
    {
        get => _notifyOnComplete;
        set => SetProperty(ref _notifyOnComplete, value);
    }

    public bool PlaySoundOnComplete
    {
        get => _playSoundOnComplete;
        set => SetProperty(ref _playSoundOnComplete, value);
    }

    public bool MonitorClipboard
    {
        get => _monitorClipboard;
        set => SetProperty(ref _monitorClipboard, value);
    }

    public bool AutoOpenAddDialogOnClipboard
    {
        get => _autoOpenAddDialogOnClipboard;
        set => SetProperty(ref _autoOpenAddDialogOnClipboard, value);
    }

    public bool ShowDropBox
    {
        get => _showDropBox;
        set => SetProperty(ref _showDropBox, value);
    }

    // Downloads
    private string _downloadFolder;
    private FileConflictAction _conflictAction;
    private bool _autoStartDownloads;
    private bool _deletePartialOnRemove;
    private PreDownloadAction _preDownloadAction;
    private ProgressWindowMode _progressWindowMode;
    private bool _showCompleteWindowOnComplete;
    private bool _keepServerTimestamp;

    public string DownloadFolder
    {
        get => _downloadFolder;
        set
        {
            if (SetProperty(ref _downloadFolder, value))
            {
                NotifyFolderDisplays();
            }
        }
    }

    public FileConflictAction ConflictAction
    {
        get => _conflictAction;
        set => SetProperty(ref _conflictAction, value);
    }

    public bool AutoStartDownloads
    {
        get => _autoStartDownloads;
        set => SetProperty(ref _autoStartDownloads, value);
    }

    public bool DeletePartialOnRemove
    {
        get => _deletePartialOnRemove;
        set => SetProperty(ref _deletePartialOnRemove, value);
    }

    public PreDownloadAction PreDownloadAction
    {
        get => _preDownloadAction;
        set => SetProperty(ref _preDownloadAction, value);
    }

    public ProgressWindowMode ProgressWindowMode
    {
        get => _progressWindowMode;
        set => SetProperty(ref _progressWindowMode, value);
    }

    public bool ShowCompleteWindowOnComplete
    {
        get => _showCompleteWindowOnComplete;
        set => SetProperty(ref _showCompleteWindowOnComplete, value);
    }

    public bool KeepServerTimestamp
    {
        get => _keepServerTimestamp;
        set => SetProperty(ref _keepServerTimestamp, value);
    }

    // Categories
    private bool _organizeByCategoryFolders;
    private string _videoFolder;
    private string _musicFolder;
    private string _documentsFolder;
    private string _programsFolder;
    private string _archivesFolder;
    private string _imagesFolder;
    private string _tempFolder;
    private string _clipboardExtensions;
    private string _clipboardExcludedSites;

    public bool OrganizeByCategoryFolders
    {
        get => _organizeByCategoryFolders;
        set => SetProperty(ref _organizeByCategoryFolders, value);
    }

    public string VideoFolder
    {
        get => _videoFolder;
        set
        {
            if (SetProperty(ref _videoFolder, value))
            {
                OnPropertyChanged(nameof(VideoFolderDisplay));
            }
        }
    }

    public string VideoFolderDisplay => ResolveFolderDisplay(VideoFolder, "Video");

    public string MusicFolder
    {
        get => _musicFolder;
        set
        {
            if (SetProperty(ref _musicFolder, value))
            {
                OnPropertyChanged(nameof(MusicFolderDisplay));
            }
        }
    }

    public string MusicFolderDisplay => ResolveFolderDisplay(MusicFolder, "Music");

    public string DocumentsFolder
    {
        get => _documentsFolder;
        set
        {
            if (SetProperty(ref _documentsFolder, value))
            {
                OnPropertyChanged(nameof(DocumentsFolderDisplay));
            }
        }
    }

    public string DocumentsFolderDisplay => ResolveFolderDisplay(DocumentsFolder, "Documents");

    public string ProgramsFolder
    {
        get => _programsFolder;
        set
        {
            if (SetProperty(ref _programsFolder, value))
            {
                OnPropertyChanged(nameof(ProgramsFolderDisplay));
            }
        }
    }

    public string ProgramsFolderDisplay => ResolveFolderDisplay(ProgramsFolder, "Programs");

    public string ArchivesFolder
    {
        get => _archivesFolder;
        set
        {
            if (SetProperty(ref _archivesFolder, value))
            {
                OnPropertyChanged(nameof(ArchivesFolderDisplay));
            }
        }
    }

    public string ArchivesFolderDisplay => ResolveFolderDisplay(ArchivesFolder, "Archives");

    public string ImagesFolder
    {
        get => _imagesFolder;
        set
        {
            if (SetProperty(ref _imagesFolder, value))
            {
                OnPropertyChanged(nameof(ImagesFolderDisplay));
            }
        }
    }

    public string ImagesFolderDisplay => ResolveFolderDisplay(ImagesFolder, "Images");

    public string TempFolder
    {
        get => _tempFolder;
        set => SetProperty(ref _tempFolder, value);
    }

    public string TempFolderDisplay => string.IsNullOrWhiteSpace(TempFolder)
        ? Path.Combine(Path.GetTempPath(), "Zidimi")
        : TempFolder;

    public string ClipboardExtensions
    {
        get => _clipboardExtensions;
        set => SetProperty(ref _clipboardExtensions, value);
    }

    public string ClipboardExcludedSites
    {
        get => _clipboardExcludedSites;
        set => SetProperty(ref _clipboardExcludedSites, value);
    }

    private string ResolveFolderDisplay(string custom, string categoryKey)
    {
        if (!string.IsNullOrWhiteSpace(custom))
        {
            return custom;
        }

        var folderName = categoryKey switch
        {
            "Video" => "Video",
            "Music" => "Music",
            "Documents" => "Documents",
            "Programs" => "Programs",
            "Archives" => "Compressed",
            "Images" => "Images",
            _ => "Others"
        };
        var baseFolder = string.IsNullOrWhiteSpace(DownloadFolder) ? string.Empty : DownloadFolder;
        return string.IsNullOrEmpty(baseFolder) ? folderName : Path.Combine(baseFolder, folderName);
    }

    private void NotifyFolderDisplays()
    {
        OnPropertyChanged(nameof(VideoFolderDisplay));
        OnPropertyChanged(nameof(MusicFolderDisplay));
        OnPropertyChanged(nameof(DocumentsFolderDisplay));
        OnPropertyChanged(nameof(ProgramsFolderDisplay));
        OnPropertyChanged(nameof(ArchivesFolderDisplay));
        OnPropertyChanged(nameof(ImagesFolderDisplay));
    }

    // Connection
    private int _maxConcurrent;
    private int _segments;
    private int _minSegmentSizeMB;
    private int _networkTimeoutSeconds;
    private int _maxRetries;
    private int _retryIntervalSeconds;
    private string _selectedUserAgentPreset;
    private string _customUserAgent;
    private bool _preallocateDiskSpace;

    public int MaxConcurrent
    {
        get => _maxConcurrent;
        set => SetProperty(ref _maxConcurrent, Math.Clamp(value, 1, 16));
    }

    public int Segments
    {
        get => _segments;
        set => SetProperty(ref _segments, Math.Clamp(value, 1, 32));
    }

    public int MinSegmentSizeMB
    {
        get => _minSegmentSizeMB;
        set => SetProperty(ref _minSegmentSizeMB, Math.Clamp(value, 1, 10));
    }

    public int NetworkTimeoutSeconds
    {
        get => _networkTimeoutSeconds;
        set => SetProperty(ref _networkTimeoutSeconds, Math.Clamp(value, 5, 120));
    }

    public int MaxRetries
    {
        get => _maxRetries;
        set => SetProperty(ref _maxRetries, Math.Clamp(value, 1, 20));
    }

    public int RetryIntervalSeconds
    {
        get => _retryIntervalSeconds;
        set => SetProperty(ref _retryIntervalSeconds, Math.Clamp(value, 1, 30));
    }

    public IReadOnlyList<string> UserAgentPresets { get; } =
        ["Default", "Chrome", "Firefox", "Edge", "IDM", "Custom"];

    public string SelectedUserAgentPreset
    {
        get => _selectedUserAgentPreset;
        set => SetProperty(ref _selectedUserAgentPreset, value);
    }

    public string CustomUserAgent
    {
        get => _customUserAgent;
        set => SetProperty(ref _customUserAgent, value);
    }

    public bool PreallocateDiskSpace
    {
        get => _preallocateDiskSpace;
        set => SetProperty(ref _preallocateDiskSpace, value);
    }

    // Bandwidth
    private bool _enableSpeedLimit;
    private int _speedLimitKBps;
    private bool _enableScheduledSpeedLimit;
    private string _scheduleStartTime;
    private string _scheduleEndTime;
    private int _scheduledSpeedLimitKBps;
    private int _highBandwidthLimitKBps;
    private int _mediumBandwidthLimitKBps;
    private int _lowBandwidthLimitKBps;

    public bool EnableSpeedLimit
    {
        get => _enableSpeedLimit;
        set => SetProperty(ref _enableSpeedLimit, value);
    }

    public int SpeedLimitKBps
    {
        get => _speedLimitKBps;
        set => SetProperty(ref _speedLimitKBps, Math.Clamp(value, 0, 1_048_576));
    }

    public bool EnableScheduledSpeedLimit
    {
        get => _enableScheduledSpeedLimit;
        set => SetProperty(ref _enableScheduledSpeedLimit, value);
    }

    public string ScheduleStartTime
    {
        get => _scheduleStartTime;
        set => SetProperty(ref _scheduleStartTime, value);
    }

    public string ScheduleEndTime
    {
        get => _scheduleEndTime;
        set => SetProperty(ref _scheduleEndTime, value);
    }

    public int ScheduledSpeedLimitKBps
    {
        get => _scheduledSpeedLimitKBps;
        set => SetProperty(ref _scheduledSpeedLimitKBps, Math.Clamp(value, 0, 1_048_576));
    }

    public int HighBandwidthLimitKBps
    {
        get => _highBandwidthLimitKBps;
        set => SetProperty(ref _highBandwidthLimitKBps, Math.Clamp(value, 0, 1_048_576));
    }

    public int MediumBandwidthLimitKBps
    {
        get => _mediumBandwidthLimitKBps;
        set => SetProperty(ref _mediumBandwidthLimitKBps, Math.Clamp(value, 0, 1_048_576));
    }

    public int LowBandwidthLimitKBps
    {
        get => _lowBandwidthLimitKBps;
        set => SetProperty(ref _lowBandwidthLimitKBps, Math.Clamp(value, 0, 1_048_576));
    }

    // Proxy
    private ProxyType _proxyType;
    private string _proxyHost;
    private int _proxyPort;
    private string _proxyUsername;
    private string _proxyPassword;
    private bool _bypassProxyForLocal;
    private string _proxyBypassList;
    private bool _captureLinksFromBrowser;

    public ProxyType ProxyType
    {
        get => _proxyType;
        set => SetProperty(ref _proxyType, value);
    }

    public string ProxyHost
    {
        get => _proxyHost;
        set => SetProperty(ref _proxyHost, value);
    }

    public int ProxyPort
    {
        get => _proxyPort;
        set => SetProperty(ref _proxyPort, Math.Clamp(value, 1, 65535));
    }

    public string ProxyUsername
    {
        get => _proxyUsername;
        set => SetProperty(ref _proxyUsername, value);
    }

    public string ProxyPassword
    {
        get => _proxyPassword;
        set => SetProperty(ref _proxyPassword, value);
    }

    public bool BypassProxyForLocal
    {
        get => _bypassProxyForLocal;
        set => SetProperty(ref _bypassProxyForLocal, value);
    }

    public string ProxyBypassList
    {
        get => _proxyBypassList;
        set => SetProperty(ref _proxyBypassList, value);
    }

    public bool CaptureLinksFromBrowser
    {
        get => _captureLinksFromBrowser;
        set => SetProperty(ref _captureLinksFromBrowser, value);
    }

    // Automation
    private CompletionAction _actionOnAllCompleted;
    private bool _autoResumeOnStartup;
    private bool _enableAntivirusScan;
    private string _antivirusProgramPath;
    private string _antivirusArguments;
    private bool _preventSleep;
    private bool _enableLogging;
    private UpdateMode _updateMode;

    public CompletionAction ActionOnAllCompleted
    {
        get => _actionOnAllCompleted;
        set => SetProperty(ref _actionOnAllCompleted, value);
    }

    public bool AutoResumeOnStartup
    {
        get => _autoResumeOnStartup;
        set => SetProperty(ref _autoResumeOnStartup, value);
    }

    public bool EnableAntivirusScan
    {
        get => _enableAntivirusScan;
        set => SetProperty(ref _enableAntivirusScan, value);
    }

    public string AntivirusProgramPath
    {
        get => _antivirusProgramPath;
        set => SetProperty(ref _antivirusProgramPath, value);
    }

    public string AntivirusArguments
    {
        get => _antivirusArguments;
        set => SetProperty(ref _antivirusArguments, value);
    }

    public bool PreventSleep
    {
        get => _preventSleep;
        set => SetProperty(ref _preventSleep, value);
    }

    public bool EnableLogging
    {
        get => _enableLogging;
        set => SetProperty(ref _enableLogging, value);
    }

    public UpdateMode UpdateMode
    {
        get => _updateMode;
        set => SetProperty(ref _updateMode, value);
    }

    // Appearance
    private ThemeMode _themeMode;
    private LanguageInfo? _selectedLanguage;
    private bool _showSpeedInTitle;

    public ThemeMode ThemeMode
    {
        get => _themeMode;
        set => SetProperty(ref _themeMode, value);
    }

    public IReadOnlyList<LanguageInfo> Languages => _loc.AvailableLanguages;

    public LanguageInfo? SelectedLanguage
    {
        get => _selectedLanguage;
        set => SetProperty(ref _selectedLanguage, value);
    }

    public bool ShowSpeedInTitle
    {
        get => _showSpeedInTitle;
        set => SetProperty(ref _showSpeedInTitle, value);
    }

    // Commands
    public RelayCommand BrowseFolderCommand { get; }
    public RelayCommand BrowseVideoFolderCommand { get; }
    public RelayCommand BrowseMusicFolderCommand { get; }
    public RelayCommand BrowseDocumentsFolderCommand { get; }
    public RelayCommand BrowseProgramsFolderCommand { get; }
    public RelayCommand BrowseArchivesFolderCommand { get; }
    public RelayCommand BrowseImagesFolderCommand { get; }
    public RelayCommand BrowseAntivirusCommand { get; }
    public RelayCommand SaveCommand { get; }

    public RelayCommand ApplyCommand { get; }
    public RelayCommand ResetDefaultsCommand { get; }
    public RelayCommand CancelCommand { get; }

    private void BrowseFolder()
    {
        var selected = _folderPicker.Browse(
            title: "Zidimi",
            initialPath: Directory.Exists(DownloadFolder) ? DownloadFolder : null);

        if (!string.IsNullOrWhiteSpace(selected))
        {
            DownloadFolder = selected;
        }
    }

    private void BrowseCategoryFolder(Action<string> setter, string current)
    {
        var selected = _folderPicker.Browse(
            title: "Zidimi",
            initialPath: Directory.Exists(current) ? current : (Directory.Exists(DownloadFolder) ? DownloadFolder : null));

        if (!string.IsNullOrWhiteSpace(selected))
        {
            setter(selected);
        }
    }

    private void BrowseAntivirus()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Chọn phần mềm diệt virus",
            Filter = "Chương trình thực thi (*.exe)|*.exe|Tất cả tệp (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            AntivirusProgramPath = dialog.FileName;
        }
    }

    private void ResetDefaults()
    {
        var defaults = new AppSettings();

        // General
        StartWithWindows = defaults.StartWithWindows;
        StartMinimizedToTray = defaults.StartMinimizedToTray;
        CloseToTray = defaults.CloseToTray;
        ConfirmExitWhenDownloading = defaults.ConfirmExitWhenDownloading;
        NotifyOnComplete = defaults.NotifyOnComplete;
        PlaySoundOnComplete = defaults.PlaySoundOnComplete;
        MonitorClipboard = defaults.MonitorClipboard;
        AutoOpenAddDialogOnClipboard = defaults.AutoOpenAddDialogOnClipboard;
        ShowDropBox = defaults.ShowDropBox;
        ShowSpeedInTitle = defaults.ShowSpeedInTitle;
        ThemeMode = defaults.ThemeMode;
        SelectedLanguage = Languages.FirstOrDefault(l =>
            l.Code.Equals(defaults.LanguageCode, StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault();

        // Downloads
        DownloadFolder = defaults.DownloadFolder;
        ConflictAction = defaults.ConflictAction;
        AutoStartDownloads = defaults.AutoStartDownloads;
        DeletePartialOnRemove = defaults.DeletePartialOnRemove;
        PreDownloadAction = defaults.PreDownloadAction;
        ProgressWindowMode = defaults.ProgressWindowMode;
        ShowCompleteWindowOnComplete = defaults.ShowCompleteWindowOnComplete;
        KeepServerTimestamp = defaults.KeepServerTimestamp;

        // Categories
        OrganizeByCategoryFolders = defaults.OrganizeByCategoryFolders;
        VideoFolder = defaults.VideoFolder ?? string.Empty;
        MusicFolder = defaults.MusicFolder ?? string.Empty;
        DocumentsFolder = defaults.DocumentsFolder ?? string.Empty;
        ProgramsFolder = defaults.ProgramsFolder ?? string.Empty;
        ArchivesFolder = defaults.ArchivesFolder ?? string.Empty;
        ImagesFolder = defaults.ImagesFolder ?? string.Empty;
        TempFolder = defaults.TempFolder;
        ClipboardExtensions = defaults.ClipboardExtensions;
        ClipboardExcludedSites = defaults.ClipboardExcludedSites;

        // Connection
        MaxConcurrent = defaults.MaxConcurrentDownloads;
        Segments = defaults.SegmentsPerDownload;
        MinSegmentSizeMB = defaults.MinSegmentSizeMB;
        NetworkTimeoutSeconds = defaults.NetworkTimeoutSeconds;
        MaxRetries = defaults.MaxRetries;
        RetryIntervalSeconds = defaults.RetryIntervalSeconds;
        SelectedUserAgentPreset = defaults.UserAgentPreset;
        CustomUserAgent = defaults.CustomUserAgent;
        PreallocateDiskSpace = defaults.PreallocateDiskSpace;

        // Bandwidth
        EnableSpeedLimit = defaults.EnableSpeedLimit;
        SpeedLimitKBps = defaults.SpeedLimitKBps;
        EnableScheduledSpeedLimit = defaults.EnableScheduledSpeedLimit;
        ScheduleStartTime = defaults.ScheduleStartTime;
        ScheduleEndTime = defaults.ScheduleEndTime;
        ScheduledSpeedLimitKBps = defaults.ScheduledSpeedLimitKBps;
        HighBandwidthLimitKBps = defaults.HighBandwidthLimitKBps;
        MediumBandwidthLimitKBps = defaults.MediumBandwidthLimitKBps;
        LowBandwidthLimitKBps = defaults.LowBandwidthLimitKBps;

        // Proxy
        ProxyType = defaults.ProxyType;
        ProxyHost = defaults.ProxyHost;
        ProxyPort = defaults.ProxyPort;
        ProxyUsername = defaults.ProxyUsername;
        ProxyPassword = defaults.ProxyPassword;
        BypassProxyForLocal = defaults.BypassProxyForLocal;
        ProxyBypassList = defaults.ProxyBypassList;
        CaptureLinksFromBrowser = defaults.CaptureLinksFromBrowser;

        // Automation
        ActionOnAllCompleted = defaults.ActionOnAllCompleted;
        AutoResumeOnStartup = defaults.AutoResumeOnStartup;
        EnableAntivirusScan = defaults.EnableAntivirusScan;
        AntivirusProgramPath = defaults.AntivirusProgramPath;
        AntivirusArguments = defaults.AntivirusArguments;
        PreventSleep = defaults.PreventSleep;
        EnableLogging = defaults.EnableLogging;
        UpdateMode = defaults.UpdateMode;

        NotifyOnError = defaults.NotifyOnError;
        NotifyUntilExit = defaults.NotifyUntilExit;
        DoNotDisturbFullScreen = defaults.DoNotDisturbFullScreen;
        TorrentEnabled = defaults.TorrentEnabled;
        TorrentUploadLimitKBps = defaults.TorrentUploadLimitKBps;
        TorrentSeedRatio = defaults.TorrentSeedRatio;
        TorrentEncryption = defaults.TorrentEncryption;
        TorrentDht = defaults.TorrentDht;
        TorrentListenPort = defaults.TorrentListenPort;
        SiteLogins.Clear();
    }

    private void Save()
    {
        Apply();
        CloseRequested?.Invoke(this, true);
    }

    private void Apply()
    {
        var settings = _settings.Settings;

        // General
        settings.StartWithWindows = StartWithWindows;
        settings.StartMinimizedToTray = StartMinimizedToTray;
        settings.CloseToTray = CloseToTray;
        settings.ConfirmExitWhenDownloading = ConfirmExitWhenDownloading;
        settings.NotifyOnComplete = NotifyOnComplete;
        settings.PlaySoundOnComplete = PlaySoundOnComplete;
        settings.MonitorClipboard = MonitorClipboard;
        settings.AutoOpenAddDialogOnClipboard = AutoOpenAddDialogOnClipboard;
        settings.ShowDropBox = ShowDropBox;
        SystemAutomationService.SetStartWithWindows(StartWithWindows);

        // Downloads
        settings.DownloadFolder = DownloadFolder;
        settings.ConflictAction = ConflictAction;
        settings.AutoStartDownloads = AutoStartDownloads;
        settings.DeletePartialOnRemove = DeletePartialOnRemove;
        settings.PreDownloadAction = PreDownloadAction;
        settings.ProgressWindowMode = ProgressWindowMode;
        settings.ShowCompleteWindowOnComplete = ShowCompleteWindowOnComplete;
        settings.KeepServerTimestamp = KeepServerTimestamp;

        // Categories
        settings.OrganizeByCategoryFolders = OrganizeByCategoryFolders;
        settings.VideoFolder = string.IsNullOrWhiteSpace(VideoFolder) ? null : VideoFolder;
        settings.MusicFolder = string.IsNullOrWhiteSpace(MusicFolder) ? null : MusicFolder;
        settings.DocumentsFolder = string.IsNullOrWhiteSpace(DocumentsFolder) ? null : DocumentsFolder;
        settings.ProgramsFolder = string.IsNullOrWhiteSpace(ProgramsFolder) ? null : ProgramsFolder;
        settings.ArchivesFolder = string.IsNullOrWhiteSpace(ArchivesFolder) ? null : ArchivesFolder;
        settings.ImagesFolder = string.IsNullOrWhiteSpace(ImagesFolder) ? null : ImagesFolder;
        settings.TempFolder = TempFolder;
        settings.ClipboardExtensions = ClipboardExtensions;
        settings.ClipboardExcludedSites = ClipboardExcludedSites;

        // Connection
        settings.MaxConcurrentDownloads = MaxConcurrent;
        settings.SegmentsPerDownload = Segments;
        settings.MinSegmentSizeMB = MinSegmentSizeMB;
        settings.NetworkTimeoutSeconds = NetworkTimeoutSeconds;
        settings.MaxRetries = MaxRetries;
        settings.RetryIntervalSeconds = RetryIntervalSeconds;
        settings.UserAgentPreset = SelectedUserAgentPreset;
        settings.CustomUserAgent = CustomUserAgent;
        settings.PreallocateDiskSpace = PreallocateDiskSpace;

        // Bandwidth
        settings.EnableSpeedLimit = EnableSpeedLimit;
        settings.SpeedLimitKBps = SpeedLimitKBps;
        settings.EnableScheduledSpeedLimit = EnableScheduledSpeedLimit;
        settings.ScheduleStartTime = ScheduleStartTime;
        settings.ScheduleEndTime = ScheduleEndTime;
        settings.ScheduledSpeedLimitKBps = ScheduledSpeedLimitKBps;
        settings.HighBandwidthLimitKBps = HighBandwidthLimitKBps;
        settings.MediumBandwidthLimitKBps = MediumBandwidthLimitKBps;
        settings.LowBandwidthLimitKBps = LowBandwidthLimitKBps;

        // Proxy
        settings.ProxyType = ProxyType;
        settings.ProxyHost = ProxyHost;
        settings.ProxyPort = ProxyPort;
        settings.ProxyUsername = ProxyUsername;
        settings.ProxyPassword = ProxyPassword;
        settings.BypassProxyForLocal = BypassProxyForLocal;
        settings.ProxyBypassList = ProxyBypassList;
        settings.CaptureLinksFromBrowser = CaptureLinksFromBrowser;

        // Automation
        settings.ActionOnAllCompleted = ActionOnAllCompleted;
        settings.AutoResumeOnStartup = AutoResumeOnStartup;
        settings.EnableAntivirusScan = EnableAntivirusScan;
        settings.AntivirusProgramPath = AntivirusProgramPath;
        settings.AntivirusArguments = AntivirusArguments;
        settings.PreventSleep = PreventSleep;
        settings.EnableLogging = EnableLogging;
        settings.UpdateMode = UpdateMode;

        // Appearance
        settings.ThemeMode = ThemeMode;
        settings.ShowSpeedInTitle = ShowSpeedInTitle;

        // Notifications
        settings.NotifyOnError = NotifyOnError;
        settings.NotifyUntilExit = NotifyUntilExit;
        settings.DoNotDisturbFullScreen = DoNotDisturbFullScreen;

        // BitTorrent
        settings.TorrentEnabled = TorrentEnabled;
        settings.TorrentUploadLimitKBps = TorrentUploadLimitKBps;
        settings.TorrentSeedRatio = TorrentSeedRatio;
        settings.TorrentEncryption = TorrentEncryption;
        settings.TorrentDht = TorrentDht;
        settings.TorrentListenPort = TorrentListenPort;

        // Site logins
        settings.SiteLogins = SiteLogins
            .Where(l => !string.IsNullOrWhiteSpace(l.Pattern))
            .Select(l => new SiteCredential { Pattern = l.Pattern.Trim(), Username = l.Username.Trim(), Password = l.Password })
            .ToList();

        if (SelectedLanguage is not null &&
            !SelectedLanguage.Code.Equals(_loc.CurrentLanguageCode, StringComparison.OrdinalIgnoreCase))
        {
            settings.LanguageCode = SelectedLanguage.Code;
            _loc.SetLanguage(SelectedLanguage.Code);
        }

        if (!Equals(settings.ThemeMode, _themes.Mode))
        {
            _themes.Apply(settings.ThemeMode);
        }

        _engine.ApplySettings(settings);

        _ = _settings.SaveAsync();
    }

    // Notifications
    private bool _notifyOnError;
    private bool _notifyUntilExit;
    private bool _doNotDisturbFullScreen;

    public bool NotifyOnError { get => _notifyOnError; set => SetProperty(ref _notifyOnError, value); }

    public bool NotifyUntilExit { get => _notifyUntilExit; set => SetProperty(ref _notifyUntilExit, value); }

    public bool DoNotDisturbFullScreen { get => _doNotDisturbFullScreen; set => SetProperty(ref _doNotDisturbFullScreen, value); }

    // BitTorrent
    private bool _torrentEnabled;
    private int _torrentUploadLimitKBps;
    private double _torrentSeedRatio;
    private bool _torrentEncryption;
    private bool _torrentDht;
    private int _torrentListenPort;

    public bool TorrentEnabled { get => _torrentEnabled; set => SetProperty(ref _torrentEnabled, value); }

    public int TorrentUploadLimitKBps { get => _torrentUploadLimitKBps; set => SetProperty(ref _torrentUploadLimitKBps, Math.Clamp(value, 0, 1_048_576)); }

    public double TorrentSeedRatio { get => _torrentSeedRatio; set => SetProperty(ref _torrentSeedRatio, Math.Clamp(value, 0, 100)); }

    public bool TorrentEncryption { get => _torrentEncryption; set => SetProperty(ref _torrentEncryption, value); }

    public bool TorrentDht { get => _torrentDht; set => SetProperty(ref _torrentDht, value); }

    public int TorrentListenPort { get => _torrentListenPort; set => SetProperty(ref _torrentListenPort, Math.Clamp(value, 1, 65535)); }

    // Site logins
    public ObservableCollection<SiteLoginRow> SiteLogins { get; } = [];

    public RelayCommand AddSiteLoginCommand { get; }

    public RelayCommand<SiteLoginRow> RemoveSiteLoginCommand { get; }

    public RelayCommand OpenExtensionFolderCommand { get; }
    public RelayCommand BrowseTempFolderCommand { get; }
    public RelayCommand SetDefaultTorrentCommand { get; }
    public RelayCommand ExportSettingsCommand { get; }
    public RelayCommand ImportSettingsCommand { get; }

    private void BrowseTempFolder()
    {
        var selected = _folderPicker.Browse(
            title: "Zidimi",
            initialPath: Directory.Exists(TempFolder) ? TempFolder : null);

        if (!string.IsNullOrWhiteSpace(selected))
        {
            TempFolder = selected;
        }
    }

    private void SetDefaultTorrent()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                return;
            }

            using var classes = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Software\\Classes");
            using var progId = classes.CreateSubKey("Zidimi.Torrent");
            progId.SetValue(string.Empty, "Torrent file");
            using var command = progId.CreateSubKey("shell\\open\\command");
            command.SetValue(string.Empty, $"\"{exe}\" \"%1\"");
            foreach (var ext in new[] { ".torrent" })
            {
                using var extKey = classes.CreateSubKey(ext);
                extKey.SetValue(string.Empty, "Zidimi.Torrent");
            }
        }
        catch
        {
            // Registry association is best-effort and may be blocked by policy.
        }
    }

    private void ExportSettings()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = _loc["Dialogs.Settings.Export"],
            Filter = "JSON (*.json)|*.json",
            FileName = "zidimi-settings.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(_settings.Settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json);
        }
        catch
        {
            // Ignore write failures; the user can retry.
        }
    }

    private void ImportSettings()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _loc["Dialogs.Settings.Import"],
            Filter = "JSON (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var imported = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(dialog.FileName));
            if (imported is null)
            {
                return;
            }

            ApplyImported(imported);
        }
        catch
        {
            // Invalid file: keep the current settings.
        }
    }

    private void ApplyImported(AppSettings imported)
    {
        ShowDropBox = imported.ShowDropBox;
        ShowCompleteWindowOnComplete = imported.ShowCompleteWindowOnComplete;
        PreDownloadAction = imported.PreDownloadAction;
        ProgressWindowMode = imported.ProgressWindowMode;
        KeepServerTimestamp = imported.KeepServerTimestamp;
        ClipboardExcludedSites = imported.ClipboardExcludedSites;
        TempFolder = imported.TempFolder;
        ProxyBypassList = imported.ProxyBypassList;
        CaptureLinksFromBrowser = imported.CaptureLinksFromBrowser;
        HighBandwidthLimitKBps = imported.HighBandwidthLimitKBps;
        MediumBandwidthLimitKBps = imported.MediumBandwidthLimitKBps;
        LowBandwidthLimitKBps = imported.LowBandwidthLimitKBps;
        PreventSleep = imported.PreventSleep;
        EnableLogging = imported.EnableLogging;
        UpdateMode = imported.UpdateMode;
        DoNotDisturbFullScreen = imported.DoNotDisturbFullScreen;
        Apply();
    }

    private static void OpenExtensionFolder()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "extension"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "extension"))
            };
            var folder = candidates.FirstOrDefault(Directory.Exists) ?? baseDir;
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch
        {
            // Explorer is optional; ignore launch failures.
        }
    }

    private void Cancel() => CloseRequested?.Invoke(this, false);
}
