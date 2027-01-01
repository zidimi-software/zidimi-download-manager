namespace Zidimi.DownloadManager.Models;

public enum FileConflictAction
{
    AutoRename,
    Overwrite,
    Skip,
    Ask
}

public enum PreDownloadAction
{
    ShowFileInfo,
    AskWhereToSave,
    DownloadNow
}

public enum ProgressWindowMode
{
    Normal,
    Minimized,
    Hidden
}

public enum UpdateMode
{
    Notify,
    AutoInstall,
    None
}

public enum ProxyType
{
    Direct,
    System,
    Http,
    Socks5
}

public enum CompletionAction
{
    None,
    Shutdown,
    Sleep,
    Hibernate,
    ExitApp
}

public sealed class ColumnLayout
{
    public string Key { get; set; } = string.Empty;
    public double Width { get; set; }
    public int DisplayIndex { get; set; }
    public bool Visible { get; set; } = true;
}

public sealed class SiteCredential
{
    public string Pattern { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class AppSettings
{
    // General
    public string DownloadFolder { get; set; } =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

    public bool StartWithWindows { get; set; }
    public bool StartMinimizedToTray { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool ConfirmExitWhenDownloading { get; set; } = true;
    public bool NotifyOnComplete { get; set; } = true;
    public bool PlaySoundOnComplete { get; set; } = true;
    public bool MonitorClipboard { get; set; } = true;
    public bool AutoOpenAddDialogOnClipboard { get; set; } = true;
    public bool ShowDropBox { get; set; }

    // File types
    public string ClipboardExcludedSites { get; set; } = string.Empty;

    // Downloads
    public FileConflictAction ConflictAction { get; set; } = FileConflictAction.AutoRename;
    public bool AutoStartDownloads { get; set; } = true;
    public bool DeletePartialOnRemove { get; set; } = true;
    public PreDownloadAction PreDownloadAction { get; set; } = PreDownloadAction.ShowFileInfo;
    public ProgressWindowMode ProgressWindowMode { get; set; } = ProgressWindowMode.Normal;
    public bool ShowCompleteWindowOnComplete { get; set; } = true;
    public bool KeepServerTimestamp { get; set; }
    public bool OrganizeByCategoryFolders { get; set; }

    // Category folder overrides
    public string? VideoFolder { get; set; }
    public string? MusicFolder { get; set; }
    public string? DocumentsFolder { get; set; }
    public string? ProgramsFolder { get; set; }
    public string? ArchivesFolder { get; set; }
    public string? ImagesFolder { get; set; }
    public string? TorrentFolder { get; set; }
    public string TempFolder { get; set; } = string.Empty;

    public string? LastGrabberUrl { get; set; }

    public string? LastGrabberName { get; set; }

    // Clipboard filter extensions (comma-separated)
    public string ClipboardExtensions { get; set; } =
        "zip,rar,7z,tar,gz,iso,exe,msi,mp4,mkv,avi,mov,webm,mp3,flac,wav,pdf,docx,xlsx,pptx";

    // Connection & Engine
    public int MaxConcurrentDownloads { get; set; } = 3;
    public int SegmentsPerDownload { get; set; } = 8;
    public int MinSegmentSizeMB { get; set; } = 1;
    public int NetworkTimeoutSeconds { get; set; } = 30;
    public int MaxRetries { get; set; } = 5;
    public int RetryIntervalSeconds { get; set; } = 3;
    public string UserAgentPreset { get; set; } = "Default";
    public string CustomUserAgent { get; set; } = string.Empty;
    public bool PreallocateDiskSpace { get; set; } = true;

    // Bandwidth
    public bool EnableSpeedLimit { get; set; }
    /// <summary>Global speed limit in KiB/s; 0 disables limiting.</summary>
    public int SpeedLimitKBps { get; set; }
    public bool EnableScheduledSpeedLimit { get; set; }
    public string ScheduleStartTime { get; set; } = "08:00";
    public string ScheduleEndTime { get; set; } = "18:00";
    public int ScheduledSpeedLimitKBps { get; set; } = 1024;
    public int HighBandwidthLimitKBps { get; set; }
    public int MediumBandwidthLimitKBps { get; set; } = 2048;
    public int LowBandwidthLimitKBps { get; set; } = 512;

    // Proxy
    public ProxyType ProxyType { get; set; } = ProxyType.Direct;
    public string ProxyHost { get; set; } = string.Empty;
    public int ProxyPort { get; set; } = 8080;
    public string ProxyUsername { get; set; } = string.Empty;
    public string ProxyPassword { get; set; } = string.Empty;
    public bool BypassProxyForLocal { get; set; } = true;
    public string ProxyBypassList { get; set; } = string.Empty;
    public bool CaptureLinksFromBrowser { get; set; } = true;

    // Automation
    public CompletionAction ActionOnAllCompleted { get; set; } = CompletionAction.None;
    public bool AutoResumeOnStartup { get; set; } = true;
    public bool SuppressCompleteDialog { get; set; }
    public bool EnableAntivirusScan { get; set; }
    public string AntivirusProgramPath { get; set; } = string.Empty;
    public string AntivirusArguments { get; set; } = "\"{file}\"";
    public bool PreventSleep { get; set; }
    public bool EnableLogging { get; set; }
    public UpdateMode UpdateMode { get; set; } = UpdateMode.Notify;

    // Site logins (per-site credentials applied automatically)
    public List<SiteCredential> SiteLogins { get; set; } = [];

    // BitTorrent
    public bool TorrentEnabled { get; set; }
    public int TorrentUploadLimitKBps { get; set; }
    public double TorrentSeedRatio { get; set; } = 1.0;
    public bool TorrentEncryption { get; set; } = true;
    public bool TorrentDht { get; set; } = true;
    public int TorrentListenPort { get; set; } = 6881;

    // Queue schedules
    public List<QueueSchedule> QueueSchedules { get; set; } = QueueSchedule.CreateDefaults();

    // Notifications
    public bool NotifyOnError { get; set; } = true;
    public bool NotifyUntilExit { get; set; }
    public bool DoNotDisturbFullScreen { get; set; }

    // Appearance & Shell
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Auto;
    public string LanguageCode { get; set; } = "vi-VN";
    public bool ShowSpeedInTitle { get; set; } = true;

    // Sort
    public SortField SortField { get; set; } = SortField.AddedTime;
    public bool SortAscending { get; set; }

    // Main download list column layout (width, order, visibility)
    public List<ColumnLayout> DownloadListColumns { get; set; } = [];

    public const string DefaultUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
        "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
}
