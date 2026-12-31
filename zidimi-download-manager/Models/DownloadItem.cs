using System.Text.Json.Serialization;

namespace Zidimi.DownloadManager.Models;

public sealed class DownloadItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Url { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string FolderPath { get; set; } = string.Empty;

    /// <summary>Total size in bytes; -1 when the server did not report a length.</summary>
    public long TotalBytes { get; set; } = -1;

    public long DownloadedBytes { get; set; }

    public DownloadStatus Status { get; set; } = DownloadStatus.Queued;

    public DownloadCategory Category { get; set; } = DownloadCategory.Others;

    /// <summary>Id of the queue the download belongs to ("main", "night" or a custom queue id).</summary>
    [JsonConverter(typeof(QueueIdJsonConverter))]
    public string Queue { get; set; } = "main";

    public bool IsRangeSupported { get; set; }

    public int SegmentCount { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>Accumulated seconds spent actively downloading (pause-aware).</summary>
    public double ActiveSeconds { get; set; }

    public string? ErrorMessage { get; set; }

    public string? UserAgent { get; set; }

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string? Token { get; set; }

    /// <summary>Page that referred the file (Properties window).</summary>
    public string? SourceUrl { get; set; }

    public string? Note { get; set; }

    /// <summary>True for magnet links and .torrent sources handled by the BitTorrent engine.</summary>
    public bool IsTorrent { get; set; }

    /// <summary>Chosen torrent files and their priorities (empty means "all files, normal").</summary>
    public List<TorrentFileState> TorrentFiles { get; set; } = [];

    /// <summary>Stop seeding once the share ratio reaches the target.</summary>
    public bool TorrentStopSeed { get; set; } = true;

    public double TorrentSeedRatio { get; set; } = 1.0;

    /// <summary>Bytes uploaded to peers (shown nowhere yet; kept for the ratio).</summary>
    public long UploadedBytes { get; set; }

    public string? ETag { get; set; }

    /// <summary>Web-video page handled by yt-dlp.</summary>
    public bool IsVideo { get; set; }

    /// <summary>yt-dlp format selector chosen in the Add dialog.</summary>
    public string? VideoFormatSelector { get; set; }

    /// <summary>Display label of the chosen quality ("MP4 · 1080p").</summary>
    public string? VideoQualityLabel { get; set; }

    public string? LastModifiedUtc { get; set; }

    public List<DownloadSegmentState> Segments { get; set; } = [];

    // Per-download options from the Detail window.
    public bool SpeedLimitEnabled { get; set; }
    public int SpeedLimitKBps { get; set; }
    public bool RememberSpeedLimit { get; set; }
    public bool ShowCompleteWindow { get; set; } = true;
    public bool ScanAfterDownload { get; set; }
    public bool ExitAppOnComplete { get; set; }
    public bool ShutdownOnComplete { get; set; }
    public CompletionAction ShutdownKind { get; set; } = CompletionAction.Shutdown;

    [JsonIgnore]
    public string PartialFilePath => Path.Combine(FolderPath, FileName + ".zidimi-part");

    [JsonIgnore]
    public string FullFilePath => Path.Combine(FolderPath, FileName);

    [JsonIgnore]
    public bool HasPartialFile => Segments.Count > 0 && File.Exists(PartialFilePath);

    [JsonIgnore]
    public double CurrentSpeedBytesPerSecond { get; set; }

    /// <summary>Connected seed peers of the active torrent (0 for HTTP downloads).</summary>
    [JsonIgnore]
    public int CurrentSeedCount { get; set; }

    /// <summary>Connected leecher peers of the active torrent (0 for HTTP downloads).</summary>
    [JsonIgnore]
    public int CurrentPeerCount { get; set; }
}
