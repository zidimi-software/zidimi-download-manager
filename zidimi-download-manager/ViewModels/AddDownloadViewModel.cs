using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Zidimi.Core.Commands;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.Windows.Shell;

namespace Zidimi.DownloadManager.ViewModels;

/// <summary>Add-link dialog, matching docs/ui_template/code/AddUrl.dc.html.</summary>
public sealed class AddDownloadViewModel : ObservableObject
{
    private readonly IShellFolderPicker _folderPicker;
    private readonly SettingsService _settings;
    private readonly Localization.LocalizationManager _loc;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
    private CancellationTokenSource? _probeCts;

    public AddDownloadViewModel(
        SettingsService settings,
        IShellFolderPicker folderPicker,
        Localization.LocalizationManager loc)
    {
        _settings = settings;
        _folderPicker = folderPicker;
        _loc = loc;

        SegmentsOptions =
        [
            new SegmentOption(8, "8 (" + _loc["Dialogs.Add.Recommended"] + ")"),
            new SegmentOption(16, "16"),
            new SegmentOption(4, "4")
        ];
        SelectedSegmentOption = SegmentsOptions[0];
        RefreshQueueOptions();

        BrowseFolderCommand = new RelayCommand(BrowseFolder);
        DownloadCommand = new RelayCommand(() => Confirm(start: true), CanConfirm);
        SaveLaterCommand = new RelayCommand(() => Confirm(start: false), CanConfirm);
        CancelCommand = new RelayCommand(Cancel);
    }

    public sealed record SegmentOption(int Value, string Label)
    {
        public override string ToString() => Label;
    }

    public sealed record QueueOption(string Value, string Label)
    {
        public override string ToString() => Label;
    }

    public ObservableCollection<SegmentOption> SegmentsOptions { get; }

    public ObservableCollection<QueueOption> QueueOptions { get; } = [];

    /// <summary>Rebuilds the queue list from settings.QueueSchedules.</summary>
    public void RefreshQueueOptions()
    {
        var previous = SelectedQueueOption?.Value;
        QueueOptions.Clear();
        foreach (var schedule in _settings.Settings.QueueSchedules)
        {
            if (!string.IsNullOrWhiteSpace(schedule.Id))
            {
                QueueOptions.Add(new QueueOption(schedule.Id, schedule.Name));
            }
        }

        if (QueueOptions.Count == 0)
        {
            QueueOptions.Add(new QueueOption("main", _loc["Dialogs.Add.QueueNow"]));
        }

        SelectedQueueOption = QueueOptions.FirstOrDefault(o => o.Value == previous) ?? QueueOptions[0];
    }

    public event EventHandler? CloseRequested;

    /// <summary>True when the confirmed addition should start immediately.</summary>
    public bool PendingStart { get; private set; }

    private string _url = string.Empty;
    private string _fileName = string.Empty;
    private string? _folderPath;
    private SegmentOption _selectedSegmentOption = null!;
    private QueueOption _selectedQueueOption = null!;
    private string? _urlError;
    private string? _folderError;
    private string _previewSummary = string.Empty;
    private bool _saved;
    private bool _updatingFileName;
    private bool _isVideo;
    private string _videoTitle = string.Empty;
    private string _videoMeta = string.Empty;
    private ImageSource? _videoThumbnail;
    private VideoQuality? _selectedQuality;
    private CancellationTokenSource? _videoCts;

    public bool IsVideo
    {
        get => _isVideo;
        private set => SetProperty(ref _isVideo, value);
    }

    public string VideoTitle
    {
        get => _videoTitle;
        private set => SetProperty(ref _videoTitle, value);
    }

    public string VideoMeta
    {
        get => _videoMeta;
        private set => SetProperty(ref _videoMeta, value);
    }

    public ImageSource? VideoThumbnail
    {
        get => _videoThumbnail;
        private set => SetProperty(ref _videoThumbnail, value);
    }

    public ObservableCollection<VideoQuality> Qualities { get; } = [];

    public VideoQuality? SelectedQuality
    {
        get => _selectedQuality;
        set
        {
            if (SetProperty(ref _selectedQuality, value) && value is not null && IsVideo)
            {
                ApplyVideoFileName(value.AudioOnly);
            }
        }
    }

    private async Task DetectVideoAsync(string rawUrl)
    {
        _videoCts?.Cancel();
        var cts = new CancellationTokenSource();
        _videoCts = cts;

        var url = rawUrl.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();

        if (!VideoDetector.TryParse(url, out _, out _))
        {
            IsVideo = false;
            Qualities.Clear();
            SelectedQuality = null;
            VideoThumbnail = null;
            return;
        }

        var info = await VideoDetector.DetectAsync(url!, _http, cts.Token).ConfigureAwait(true);
        if (info is null || cts.IsCancellationRequested)
        {
            return;
        }

        VideoTitle = info.Title;
        var duration = info.DurationSeconds > 0
            ? TimeSpan.FromSeconds(info.DurationSeconds).ToString(info.DurationSeconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss")
            : string.Empty;
        VideoMeta = string.Join(" · ", new[] { info.Author, duration, info.Site }.Where(part => !string.IsNullOrWhiteSpace(part)));
        Qualities.Clear();
        foreach (var quality in info.Qualities)
        {
            Qualities.Add(quality);
        }

        _updatingFileName = true;
        FileName = Sanitize(info.Title) + ".mp4";
        _updatingFileName = false;
        PreviewSummary = VideoMeta;
        SelectedQuality = Qualities.FirstOrDefault();
        IsVideo = true;

        if (!string.IsNullOrWhiteSpace(info.ThumbnailUrl))
        {
            _ = LoadThumbnailAsync(info.ThumbnailUrl!, cts.Token);
        }
    }

    private async Task LoadThumbnailAsync(string url, CancellationToken token)
    {
        try
        {
            var bytes = await _http.GetByteArrayAsync(url, token).ConfigureAwait(true);
            if (token.IsCancellationRequested)
            {
                return;
            }

            var image = new BitmapImage();
            using var stream = new MemoryStream(bytes);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            VideoThumbnail = image;
        }
        catch
        {
            // Thumbnail is optional.
        }
    }

    private void ApplyVideoFileName(bool audioOnly)
    {
        _updatingFileName = true;
        var stem = string.IsNullOrWhiteSpace(FileName)
            ? Sanitize(VideoTitle)
            : Path.GetFileNameWithoutExtension(FileName);
        FileName = stem + (audioOnly ? ".mp3" : ".mp4");
        _updatingFileName = false;
        OnPropertyChanged(nameof(ExtBadge));
    }

    private static string Sanitize(string value)
    {
        var name = string.Join(' ', value.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        return string.IsNullOrWhiteSpace(name) ? "video" : name;
    }

    public SegmentOption SelectedSegmentOption
    {
        get => _selectedSegmentOption;
        set => SetProperty(ref _selectedSegmentOption, value);
    }

    public QueueOption SelectedQueueOption
    {
        get => _selectedQueueOption;
        set => SetProperty(ref _selectedQueueOption, value);
    }

    public string Url
    {
        get => _url;
        set
        {
            if (SetProperty(ref _url, value))
            {
                _urlError = null;
                OnPropertyChanged(nameof(UrlError));
                ConfirmCommandsChanged();
                AutoUpdateFileName(value);
                AutoUpdateCategoryFolder(value);
                _ = ProbeAsync(value);
                _ = DetectVideoAsync(value);
            }
        }
    }

    public string FileName
    {
        get => _fileName;
        set
        {
            if (SetProperty(ref _fileName, value) && !_updatingFileName)
            {
                OnPropertyChanged(nameof(ExtBadge));
                ConfirmCommandsChanged();
            }
        }
    }

    public string ExtBadge
    {
        get
        {
            var ext = Path.GetExtension(_fileName)?.TrimStart('.');
            return string.IsNullOrWhiteSpace(ext) ? "FILE" : ext.ToUpperInvariant();
        }
    }

    public string PreviewSummary
    {
        get => _previewSummary;
        private set => SetProperty(ref _previewSummary, value);
    }

    public string FolderPath
    {
        get => _folderPath ?? _settings.Settings.DownloadFolder;
        set
        {
            if (SetProperty(ref _folderPath, value))
            {
                _folderError = null;
                OnPropertyChanged(nameof(FolderError));
                OnPropertyChanged(nameof(FreeSpaceText));
                ConfirmCommandsChanged();
            }
        }
    }

    public string FreeSpaceText
    {
        get
        {
            try
            {
                var root = Path.GetPathRoot(FolderPath);
                if (!string.IsNullOrEmpty(root) && new DriveInfo(root) is { IsReady: true } drive)
                {
                    return string.Format(_loc["Dialogs.Add.FreeSpace"], drive.Name.TrimEnd('\\'), Format.Bytes(drive.AvailableFreeSpace));
                }
            }
            catch
            {
                // Informational only.
            }

            return string.Empty;
        }
    }

    public string? UrlError
    {
        get => _urlError;
        private set => SetProperty(ref _urlError, value);
    }

    public string? FolderError
    {
        get => _folderError;
        private set => SetProperty(ref _folderError, value);
    }

    public RelayCommand DownloadCommand { get; }

    public RelayCommand SaveLaterCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand BrowseFolderCommand { get; }

    public void Reset()
    {
        _updatingFileName = true;
        Url = string.Empty;
        FileName = string.Empty;
        _updatingFileName = false;
        FolderPath = _settings.Settings.DownloadFolder;
        SelectedSegmentOption = SegmentsOptions[0];
        RefreshQueueOptions();
        PreviewSummary = string.Empty;
        UrlError = null;
        FolderError = null;
        _saved = false;
        PendingStart = true;
        _videoCts?.Cancel();
        IsVideo = false;
        Qualities.Clear();
        SelectedQuality = null;
        VideoThumbnail = null;
        VideoTitle = string.Empty;
        VideoMeta = string.Empty;
    }

    public void PrefillFromClipboard(string url)
    {
        Url = url;
    }

    private void AutoUpdateFileName(string rawUrl)
    {
        _updatingFileName = true;

        var first = rawUrl.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        var name = string.Empty;
        if (!string.IsNullOrWhiteSpace(first) && Uri.TryCreate(first, UriKind.Absolute, out var uri))
        {
            name = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
        }

        FileName = name;
        _updatingFileName = false;
        OnPropertyChanged(nameof(ExtBadge));
        OnPropertyChanged(nameof(PreviewSummary));
    }

    private async Task ProbeAsync(string rawUrl)
    {
        _probeCts?.Cancel();
        var cts = new CancellationTokenSource();
        _probeCts = cts;

        var url = rawUrl.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            PreviewSummary = string.Empty;
            return;
        }

        if (VideoDetector.TryParse(url, out _, out _))
        {
            PreviewSummary = _loc["Dialogs.Add.Probing"];
            return;
        }

        PreviewSummary = _loc["Dialogs.Add.Probing"];
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, uri);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(true);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            var size = response.Content.Headers.ContentLength;
            var resumable = response.Headers.AcceptRanges.Count > 0;
            var sizeText = size is > 0 ? Format.Bytes(size.Value) : _loc["Item.SizeUnknown"];
            var resumeText = _loc[resumable ? "Dialogs.Add.ResumeSupported" : "Dialogs.Add.ResumeUnsupported"];
            PreviewSummary = $"{sizeText} · {resumeText}";
        }
        catch
        {
            if (!cts.IsCancellationRequested)
            {
                PreviewSummary = _loc["Dialogs.Add.ProbeFailed"];
            }
        }
    }

    private void AutoUpdateCategoryFolder(string rawUrl)
    {
        if (!_settings.Settings.OrganizeByCategoryFolders || string.IsNullOrWhiteSpace(rawUrl))
        {
            return;
        }

        var first = rawUrl.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        if (first == null || !Uri.TryCreate(first, UriKind.Absolute, out var uri))
        {
            return;
        }

        var category = CategoryResolver.FromFileName(FileName);
        var targetDir = CategoryResolver.GetTargetDirectory(category, _settings.Settings.DownloadFolder, _settings.Settings);
        if (!string.IsNullOrWhiteSpace(targetDir))
        {
            try
            {
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                FolderPath = targetDir;
            }
            catch
            {
            }
        }
    }

    private void BrowseFolder()
    {
        var selected = _folderPicker.Browse(
            title: "Zidimi",
            initialPath: Directory.Exists(FolderPath) ? FolderPath : null);

        if (!string.IsNullOrWhiteSpace(selected))
        {
            FolderPath = selected;
        }
    }

    private void ConfirmCommandsChanged()
    {
        DownloadCommand.RaiseCanExecuteChanged();
        SaveLaterCommand.RaiseCanExecuteChanged();
    }

    private bool CanConfirm() => GetValidUrls().Count > 0 && IsFolderValid() && !string.IsNullOrWhiteSpace(FileName);

    private List<string> GetValidUrls()
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(Url))
        {
            return result;
        }

        foreach (var line in Url.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    private bool IsFolderValid() =>
        !string.IsNullOrWhiteSpace(FolderPath) && Directory.Exists(FolderPath);

    public bool Validate()
    {
        if (GetValidUrls().Count == 0)
        {
            UrlError = _loc["Dialogs.Add.Error.UrlInvalid"];
            return false;
        }

        if (!IsFolderValid())
        {
            FolderError = _loc["Dialogs.Add.Error.FolderInvalid"];
            return false;
        }

        return true;
    }

    private void Confirm(bool start)
    {
        if (!Validate())
        {
            return;
        }

        _saved = true;
        PendingStart = start && (SelectedQueueOption?.Value ?? "main") == "main";
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Cancel()
    {
        _saved = false;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public DownloadItem? BuildItem() => BuildItems().FirstOrDefault();

    public IReadOnlyList<DownloadItem> BuildItems()
    {
        var validUrls = GetValidUrls();
        if (!_saved || validUrls.Count == 0)
        {
            return Array.Empty<DownloadItem>();
        }

        var queue = SelectedQueueOption?.Value ?? "main";
        var segments = SelectedSegmentOption?.Value ?? 0;
        var fileName = FileName.Trim();
        var list = new List<DownloadItem>();
        foreach (var u in validUrls)
        {
            var item = new DownloadItem
            {
                Url = u,
                FolderPath = FolderPath,
                FileName = fileName,
                Queue = queue,
                SegmentCount = segments,
                Category = CategoryResolver.FromFileName(fileName),
                IsVideo = IsVideo,
                VideoFormatSelector = IsVideo ? SelectedQuality?.Selector : null,
                VideoQualityLabel = IsVideo ? SelectedQuality?.Label : null
            };
            if (IsVideo && SelectedQuality is { AudioOnly: true })
            {
                item.Category = DownloadCategory.Music;
            }

            list.Add(item);
        }

        return list;
    }
}
