using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Zidimi.Core.Commands;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.Windows.Shell;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class ScannedFileViewModel : ObservableObject
{
    private bool _isSelected;

    public ScannedFileViewModel(string name, string ext, string url, long sizeBytes, bool selected)
    {
        Name = name;
        Ext = string.IsNullOrWhiteSpace(ext) ? "FILE" : ext.ToUpperInvariant();
        Url = url;
        SizeBytes = sizeBytes;
        _isSelected = selected;
    }

    public string Name { get; }

    public string Ext { get; }

    public string Url { get; }

    public long SizeBytes { get; }

    public string SizeText => SizeBytes > 0 ? Format.Bytes(SizeBytes) : "—";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                SelectionChanged?.Invoke();
            }
        }
    }

    public event Action? SelectionChanged;
}

public sealed record FileTypeFilterOption(string Key, string Label, Func<string, bool> Match)
{
    public override string ToString() => Label;
}

/// <summary>Batch (scan page) dialog matching docs/ui_template/code/Batch.dc.html.</summary>
public sealed class BatchDownloadViewModel : ObservableObject
{
    private static readonly Regex LinkRegex = new(
        "(?:href|src)\\s*=\\s*[\"']([^\"'#]+)[\"']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly SettingsService _settings;
    private readonly Localization.LocalizationManager _loc;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly List<ScannedFileViewModel> _all = [];

    public BatchDownloadViewModel(SettingsService settings, Localization.LocalizationManager loc, IShellFolderPicker? folderPicker = null)
    {
        _settings = settings;
        _loc = loc;

        TypeFilters =
        [
            new FileTypeFilterOption("all", loc["Dialogs.Batch.Filter.All"], _ => true),
            new FileTypeFilterOption("pdf", "PDF", ext => ext == "pdf"),
            new FileTypeFilterOption("video", loc["Sidebar.Video"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Video),
            new FileTypeFilterOption("audio", loc["Sidebar.Music"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Music),
            new FileTypeFilterOption("doc", loc["Sidebar.Documents"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Documents),
            new FileTypeFilterOption("archive", loc["Sidebar.Archives"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Archives),
            new FileTypeFilterOption("image", loc["Sidebar.Images"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Images),
            new FileTypeFilterOption("program", loc["Sidebar.Programs"], ext => CategoryResolver.FromFileName("a." + ext) == DownloadCategory.Programs)
        ];
        ScanCommand = new RelayCommand(async () => await ScanPageAsync().ConfigureAwait(true));
        DownloadCommand = new RelayCommand(Confirm, CanConfirm);
        CancelCommand = new RelayCommand(Cancel);
        SelectAllCommand = new RelayCommand(() => SetVisibleSelection(true));
        DeselectAllCommand = new RelayCommand(() => SetVisibleSelection(false));
        _selectedTypeFilter = TypeFilters[0];
    }

    public ObservableCollection<ScannedFileViewModel> Files { get; } = [];

    public IReadOnlyList<FileTypeFilterOption> TypeFilters { get; }

    public event EventHandler? CloseRequested;

    private string _pageUrl = string.Empty;
    private FileTypeFilterOption _selectedTypeFilter = null!;
    private string _nameFilter = string.Empty;
    private string? _errorText;
    private string _summaryText = string.Empty;
    private bool _isScanning;
    private bool _saved;

    public string PageUrl
    {
        get => _pageUrl;
        set => SetProperty(ref _pageUrl, value);
    }

    public FileTypeFilterOption SelectedTypeFilter
    {
        get => _selectedTypeFilter;
        set
        {
            if (SetProperty(ref _selectedTypeFilter, value))
            {
                RefreshFilter();
            }
        }
    }

    public string NameFilter
    {
        get => _nameFilter;
        set
        {
            if (SetProperty(ref _nameFilter, value))
            {
                RefreshFilter();
            }
        }
    }

    public string? ErrorText
    {
        get => _errorText;
        private set => SetProperty(ref _errorText, value);
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set => SetProperty(ref _isScanning, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public string GoText
    {
        get => string.Format(_loc["Dialogs.Batch.DownloadCount"], _all.Count(f => f.IsSelected));
    }

    public RelayCommand ScanCommand { get; }

    public RelayCommand DownloadCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand SelectAllCommand { get; }

    public RelayCommand DeselectAllCommand { get; }

    public void Reset()
    {
        PageUrl = string.Empty;
        NameFilter = string.Empty;
        SelectedTypeFilter = TypeFilters[0];
        _all.Clear();
        Files.Clear();
        ErrorText = null;
        SummaryText = string.Empty;
        _saved = false;
        UpdateSummary();
    }

    private async Task ScanPageAsync()
    {
        ErrorText = null;
        var url = PageUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            ErrorText = _loc["Dialogs.Batch.Error.Url"];
            return;
        }

        IsScanning = true;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd(AppSettings.DefaultUserAgent);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(true);
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync().ConfigureAwait(true);

            var found = new List<ScannedFileViewModel>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in LinkRegex.Matches(html))
            {
                var raw = match.Groups[1].Value.Trim();
                if (raw.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!Uri.TryCreate(uri, raw, out var absolute) ||
                    (absolute.Scheme != Uri.UriSchemeHttp && absolute.Scheme != Uri.UriSchemeHttps))
                {
                    continue;
                }

                var name = Uri.UnescapeDataString(Path.GetFileName(absolute.AbsolutePath));
                var ext = Path.GetExtension(name)?.TrimStart('.').ToLowerInvariant() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(ext))
                {
                    continue;
                }

                if (!seen.Add(absolute.AbsoluteUri))
                {
                    continue;
                }

                var category = CategoryResolver.FromFileName(name);
                var preselected = category is DownloadCategory.Documents or DownloadCategory.Archives;
                found.Add(new ScannedFileViewModel(name, ext, absolute.AbsoluteUri, 0, preselected));
            }

            _all.Clear();
            _all.AddRange(found);
            RefreshFilter();

            ErrorText = _all.Count == 0 ? _loc["Dialogs.Batch.NoFiles"] : null;
        }
        catch (Exception)
        {
            ErrorText = _loc["Dialogs.Batch.Error.Scan"];
        }
        finally
        {
            IsScanning = false;
        }
    }

    private void RefreshFilter()
    {
        var type = SelectedTypeFilter ?? TypeFilters[0];
        var name = NameFilter.Trim();
        Files.Clear();
        foreach (var file in _all)
        {
            if (!type.Match(file.Ext.ToLowerInvariant()))
            {
                continue;
            }

            if (name.Length > 0 && !file.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Files.Add(file);
        }

        UpdateSummary();
    }

    private void SetVisibleSelection(bool selected)
    {
        foreach (var file in Files)
        {
            file.IsSelected = selected;
        }

        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var selected = _all.Where(f => f.IsSelected).ToList();
        var bytes = selected.Sum(f => Math.Max(0, f.SizeBytes));
        SummaryText = bytes > 0
            ? string.Format(_loc["Dialogs.Batch.SelectedSummarySize"], selected.Count, Format.Bytes(bytes))
            : string.Format(_loc["Dialogs.Batch.SelectedSummary"], selected.Count);
        OnPropertyChanged(nameof(GoText));
        DownloadCommand.RaiseCanExecuteChanged();
    }

    private bool CanConfirm() => _all.Any(f => f.IsSelected);

    private void Confirm()
    {
        UpdateSummary();
        if (!CanConfirm())
        {
            return;
        }

        _saved = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
        DownloadCommand.RaiseCanExecuteChanged();
    }

    private void Cancel()
    {
        _saved = false;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<DownloadItem> BuildItems()
    {
        if (!_saved)
        {
            return Array.Empty<DownloadItem>();
        }

        var items = new List<DownloadItem>();
        foreach (var file in _all.Where(f => f.IsSelected))
        {
            var category = CategoryResolver.FromFileName(file.Name);
            var folder = CategoryResolver.GetTargetDirectory(category, _settings.Settings.DownloadFolder, _settings.Settings);
            items.Add(new DownloadItem
            {
                Url = file.Url,
                FileName = file.Name,
                FolderPath = folder,
                Category = category,
                Queue = "main"
            });
        }

        return items;
    }
}
