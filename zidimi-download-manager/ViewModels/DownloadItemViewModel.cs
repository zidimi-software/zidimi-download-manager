using System.Windows;
using System.Windows.Media;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.ViewModels;

/// <summary>One label/value line in the main window details panel or the details window.</summary>
public sealed record DetailLine(string Key, string Value);

/// <summary>One cell of the 200-block progress map (template "Tiến trình" tab).</summary>
public sealed class ProgressBlock
{
    public ProgressBlock(bool filled, Brush fill)
    {
        Filled = filled;
        Fill = fill;
    }

    public bool Filled { get; }

    public Brush Fill { get; }
}

public sealed class DownloadItemViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly Zidimi.DownloadManager.Localization.LocalizationManager _loc;

    public DownloadItemViewModel(MainViewModel main, Localization.LocalizationManager loc, DownloadItem model)
    {
        _main = main;
        _loc = loc;
        Model = model;
        Snapshot();
        RebuildDetails();
    }

    public DownloadItem Model { get; }

    public MainViewModel Main => _main;

    // ------------------------------------------------------------ snapshots

    private DownloadStatus _status;
    private long _downloadedBytes;
    private long _totalBytes;
    private double _speedBytesPerSecond;
    private double _activeSeconds;
    private DateTime? _completedAtUtc;
    private string? _errorMessage;
    private int _segmentCount;
    private int _seedCount;
    private int _peerCount;
    private DownloadCategory _category;
    private bool _fileExists;
    private int _blockCount = -1;

    private void Snapshot()
    {
        _status = Model.Status;
        _downloadedBytes = Model.DownloadedBytes;
        _totalBytes = Model.TotalBytes;
        _speedBytesPerSecond = Model.CurrentSpeedBytesPerSecond;
        _activeSeconds = Model.ActiveSeconds;
        _completedAtUtc = Model.CompletedAtUtc;
        _errorMessage = Model.ErrorMessage;
        _segmentCount = Model.SegmentCount;
        _seedCount = Model.CurrentSeedCount;
        _peerCount = Model.CurrentPeerCount;
        _category = Model.Category;
        _fileExists = File.Exists(Model.FullFilePath);
    }

    /// <summary>Refreshes the snapshot from the model; returns true when Status changed.</summary>
    public bool UpdateFromModel()
    {
        var statusChanged = _status != Model.Status;

        Snapshot();

        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(Url));

        if (statusChanged)
        {
            OnPropertyChanged(nameof(Status));
        }

        RefreshComputed();
        return statusChanged;
    }

    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(Status));
        RefreshComputed();
    }

    private void RefreshComputed()
    {
        OnPropertyChanged(nameof(DownloadedBytes));
        OnPropertyChanged(nameof(TotalBytes));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(IsIndeterminate));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(SizeShortText));
        OnPropertyChanged(nameof(SpeedText));
        OnPropertyChanged(nameof(SeedsPeersText));
        OnPropertyChanged(nameof(EtaText));
        OnPropertyChanged(nameof(EtaShortText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusShortText));
        OnPropertyChanged(nameof(DetailText));
        OnPropertyChanged(nameof(ErrorText));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(TimeText));
        OnPropertyChanged(nameof(DateAddedText));
        OnPropertyChanged(nameof(ExtBadge));
        OnPropertyChanged(nameof(FolderPath));
        OnPropertyChanged(nameof(ResumableText));
        OnPropertyChanged(nameof(CategoryIconKey));
        OnPropertyChanged(nameof(StatusIconKey));
        OnPropertyChanged(nameof(CanPause));
        OnPropertyChanged(nameof(CanResume));
        OnPropertyChanged(nameof(CanPauseOrResume));
        OnPropertyChanged(nameof(CanRetry));
        OnPropertyChanged(nameof(CanOpen));
        OnPropertyChanged(nameof(CanOpenFolder));
        OnPropertyChanged(nameof(PauseResumeIconKey));
        OnPropertyChanged(nameof(IsRowDimmed));
        OnPropertyChanged(nameof(PercentText));
        RebuildDetails();
    }

    // ------------------------------------------------------------ model view

    public string FileName => string.IsNullOrEmpty(Model.FileName) ? Model.Url : Model.FileName;

    public string Url => Model.Url;

    public string FolderPath => Model.FolderPath;

    public DownloadStatus Status => _status;

    public long DownloadedBytes => _downloadedBytes;

    public long TotalBytes => _totalBytes;

    public double ProgressPercent =>
        _totalBytes > 0
            ? Math.Clamp(_downloadedBytes * 100d / _totalBytes, 0, 100)
            : (_status == DownloadStatus.Completed ? 100d : 0d);

    public bool IsIndeterminate =>
        _status is DownloadStatus.Downloading or DownloadStatus.Queued or DownloadStatus.Paused
        && _totalBytes <= 0;

    public string SizeText
    {
        get
        {
            var downloaded = Format.Bytes(_downloadedBytes);
            var total = _totalBytes > 0 ? Format.Bytes(_totalBytes) : _loc["Item.SizeUnknown"];
            return $"{downloaded} / {total}";
        }
    }

    /// <summary>Total file size only — "Cỡ" column in the template list.</summary>
    public string SizeShortText =>
        _totalBytes > 0
            ? Format.Bytes(_totalBytes)
            : _downloadedBytes > 0 ? Format.Bytes(_downloadedBytes) : _loc["Item.SizeUnknown"];

    public string PercentText => $"{Math.Round(ProgressPercent):0}%";

    public string SpeedText =>
        _status == DownloadStatus.Downloading ? Format.Speed(_speedBytesPerSecond) : string.Empty;

    /// <summary>Connected seeds/peers for torrents, an em dash for HTTP downloads.</summary>
    public string SeedsPeersText =>
        Model.IsTorrent ? $"{_seedCount}/{_peerCount}" : "—";

    public int SeedCount => _seedCount;

    public int PeerCount => _peerCount;

    /// <summary>Seconds left for the active transfer, or -1 when unknown.</summary>
    public double RemainingSortSeconds
    {
        get
        {
            if (_status != DownloadStatus.Downloading ||
                _totalBytes <= 0 ||
                _speedBytesPerSecond < 1024)
            {
                return -1;
            }

            return (_totalBytes - _downloadedBytes) / _speedBytesPerSecond;
        }
    }

    public string EtaText
    {
        get
        {
            if (_status != DownloadStatus.Downloading ||
                _totalBytes <= 0 ||
                _speedBytesPerSecond < 1024)
            {
                return string.Empty;
            }

            var remaining = (_totalBytes - _downloadedBytes) / _speedBytesPerSecond;
            return string.Format(_loc["Item.TimeLeft"], Format.Duration(remaining));
        }
    }

    /// <summary>Remaining time in the template's human form: "4 phút", "22 giây".</summary>
    public string EtaShortText
    {
        get
        {
            if (_status != DownloadStatus.Downloading ||
                _totalBytes <= 0 ||
                _speedBytesPerSecond < 1024)
            {
                return string.Empty;
            }

            var seconds = Math.Max(1, (_totalBytes - _downloadedBytes) / _speedBytesPerSecond);

            if (seconds < 60)
            {
                return string.Format(_loc["Item.TimeSeconds"], (int)Math.Round(seconds));
            }

            if (seconds < 3600)
            {
                return string.Format(_loc["Item.TimeMinutes"], (int)Math.Round(seconds / 60));
            }

            return string.Format(_loc["Item.TimeHours"], (int)(seconds / 3600), (int)Math.Round(seconds % 3600 / 60));
        }
    }

    public string StatusText => _loc[$"Status.{_status}"];

    /// <summary>Short status shown next to the progress bar in the template list.</summary>
    public string StatusShortText => _status switch
    {
        DownloadStatus.Downloading => PercentText,
        DownloadStatus.Paused => string.Format(_loc["Status.PausedShort"], Math.Round(ProgressPercent)),
        DownloadStatus.Completed => _loc["Status.CompletedShort"],
        DownloadStatus.Failed => _loc["Status.FailedShort"],
        _ => StatusText
    };

    public string DetailText
    {
        get
        {
            var parts = new List<string> { SizeText };

            if (!string.IsNullOrEmpty(SpeedText))
            {
                parts.Add(SpeedText);
            }

            if (!string.IsNullOrEmpty(EtaText))
            {
                parts.Add(EtaText);
            }

            return string.Join("   ·   ", parts);
        }
    }

    public string? ErrorText => _status == DownloadStatus.Failed ? _errorMessage : null;

    public bool HasError => ErrorText is not null;

    public string TimeText => _status switch
    {
        DownloadStatus.Queued => string.Format(_loc["Item.Added"], Format.Clock(Model.CreatedAtUtc.ToLocalTime())),
        DownloadStatus.Downloading or DownloadStatus.Paused or DownloadStatus.Failed =>
            string.Format(_loc["Item.Elapsed"], Format.Duration(_activeSeconds)),
        DownloadStatus.Completed when _completedAtUtc.HasValue =>
            string.Format(_loc["Item.Finished"], Format.Clock(_completedAtUtc.Value.ToLocalTime())),
        DownloadStatus.Completed => string.Empty,
        _ => string.Empty
    };

    /// <summary>"Ngày thêm" column: "Hôm nay", "Hôm qua" or dd/MM.</summary>
    public string DateAddedText
    {
        get
        {
            var local = Model.CreatedAtUtc.ToLocalTime().Date;
            var today = DateTime.Today;

            if (local == today)
            {
                return _loc["Item.Today"];
            }

            if (local == today.AddDays(-1))
            {
                return _loc["Item.Yesterday"];
            }

            return local.ToString("dd/MM");
        }
    }

    /// <summary>File type badge ("ISO", "MP4", "ZIP"...).</summary>
    public string ExtBadge
    {
        get
        {
            var extension = Path.GetExtension(FileName)?.TrimStart('.').ToUpperInvariant();
            return string.IsNullOrEmpty(extension) ? "FILE" : extension;
        }
    }

    public string ResumableText => Model.IsRangeSupported
        ? $"{_loc["Item.ResumableYes"]} · {string.Format(_loc["Item.Segments"], Math.Max(1, Model.SegmentCount))}"
        : _loc["Item.ResumableNo"];

    public string CategoryIconKey => CategoryResolver.GetIconKey(_category);

    public string StatusIconKey => _status switch
    {
        DownloadStatus.Downloading => "Icon.Action.Download",
        DownloadStatus.Queued => "Icon.Time.Hourglass",
        DownloadStatus.Paused => "Icon.Media.Pause",
        DownloadStatus.Completed => "Icon.Status.CheckCircle.Outline",
        DownloadStatus.Failed => "Icon.Status.CloseCircle.Outline",
        _ => "Icon.Action.Delete.Outline"
    };

    public bool CanPause => _status is DownloadStatus.Downloading or DownloadStatus.Queued;

    public bool CanResume => _status == DownloadStatus.Paused;

    public bool CanPauseOrResume => CanPause || CanResume;

    public bool CanRetry => _status is DownloadStatus.Failed or DownloadStatus.Completed or DownloadStatus.Deleted;

    public bool CanOpen => _status == DownloadStatus.Completed && _fileExists;

    public bool CanOpenFolder => _status != DownloadStatus.Deleted;

    public string PauseResumeIconKey => CanResume ? "Icon.Media.Play" : "Icon.Media.Pause";

    public bool IsRowDimmed => _status is DownloadStatus.Deleted or DownloadStatus.Completed;

    // ------------------------------------------------------------ details panel

    public IReadOnlyList<DetailLine> GeneralLines { get; private set; } = [];

    public IReadOnlyList<DetailLine> ProgressLines { get; private set; } = [];

    public IReadOnlyList<DetailLine> FileLines { get; private set; } = [];

    public IReadOnlyList<DetailLine> LogLines { get; private set; } = [];

    public IReadOnlyList<ProgressBlock> ProgressBlocks { get; private set; } = [];

    private void RebuildDetails()
    {
        GeneralLines =
        [
            new DetailLine(_loc["Details.FileName"], FileName),
            new DetailLine(_loc["Details.SaveTo"], FolderPath),
            new DetailLine(_loc["Details.Url"], Url),
            new DetailLine(_loc["Details.Resume"], ResumableText)
        ];

        ProgressLines =
        [
            new DetailLine(_loc["Details.Downloaded"], $"{PercentText} {_loc["Details.Of"]} {SizeShortText}"),
            new DetailLine(_loc["Details.Speed"], string.IsNullOrEmpty(SpeedText) ? "—" : SpeedText),
            new DetailLine(_loc["Details.Remaining"], string.IsNullOrEmpty(EtaShortText) ? "—" : EtaShortText),
            new DetailLine(_loc["Details.State"], StatusText)
        ];

        FileLines =
        [
            new DetailLine(_loc["Details.FileCount"], $"{FileName} · {SizeShortText}"),
            new DetailLine(_loc["Details.SaveTo"], FolderPath)
        ];

        var lines = new List<DetailLine>
        {
            new DetailLine(Format.Clock(Model.CreatedAtUtc.ToLocalTime()), _loc["Details.LogAdded"])
        };

        if (Model.SegmentCount > 0)
        {
            lines.Add(new DetailLine(Format.Clock(Model.CreatedAtUtc.ToLocalTime()),
                string.Format(_loc["Details.LogSegments"], Model.SegmentCount)));
        }

        if (_status == DownloadStatus.Failed && !string.IsNullOrWhiteSpace(_errorMessage))
        {
            lines.Add(new DetailLine(Format.Clock(DateTime.Now), string.Format(_loc["Details.LogFailed"], _errorMessage)));
        }
        else if (_status == DownloadStatus.Completed)
        {
            lines.Add(new DetailLine(
                Format.Clock((_completedAtUtc ?? DateTime.UtcNow).ToLocalTime()),
                _loc["Details.LogCompleted"]));
        }
        else if (_status == DownloadStatus.Paused)
        {
            lines.Add(new DetailLine(Format.Clock(DateTime.Now), _loc["Details.LogPaused"]));
        }
        else
        {
            lines.Add(new DetailLine(Format.Clock(DateTime.Now), _loc["Details.LogReceiving"]));
        }

        LogLines = lines;

        var count = Math.Clamp((int)Math.Round(ProgressPercent * 2), 0, 200);
        if (count != _blockCount)
        {
            _blockCount = count;
            var fill = ResolveStatusBrush();
            ProgressBlocks = Enumerable.Range(0, 200)
                .Select(i => new ProgressBlock(i < count, fill))
                .ToList();
        }

        OnPropertyChanged(nameof(GeneralLines));
        OnPropertyChanged(nameof(ProgressLines));
        OnPropertyChanged(nameof(FileLines));
        OnPropertyChanged(nameof(LogLines));
        OnPropertyChanged(nameof(ProgressBlocks));
    }

    private Brush ResolveStatusBrush()
    {
        var key = _status switch
        {
            DownloadStatus.Completed => "SuccessBrush",
            DownloadStatus.Failed => "DangerBrush",
            DownloadStatus.Paused => "PausedBrush",
            _ => "AccentBrush"
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
}
