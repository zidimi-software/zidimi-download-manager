using System.Collections.ObjectModel;
using Zidimi.Core.Commands;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.ViewModels;

/// <summary>Pattern batch dialog matching docs/ui_template/code/BatchPattern.dc.html.</summary>
public sealed class PatternDownloadViewModel : ObservableObject
{
    private const int MaxFiles = 500;
    private readonly SettingsService _settings;
    private readonly Localization.LocalizationManager _loc;

    public PatternDownloadViewModel(SettingsService settings, Localization.LocalizationManager loc)
    {
        _settings = settings;
        _loc = loc;
        AddToQueueCommand = new RelayCommand(() => Confirm(start: false), CanConfirm);
        DownloadCommand = new RelayCommand(() => Confirm(start: true), CanConfirm);
        CancelCommand = new RelayCommand(Cancel);
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<string> PreviewLines { get; } = [];

    public string PreviewTitle
    {
        get
        {
            var count = BuildUrls().Count;
            return string.Format(_loc["Dialogs.Pattern.PreviewTitle"], count);
        }
    }

    private string _patternUrl = string.Empty;
    private string _from = "1";
    private string _to = "40";
    private string _digits = "3";
    private string? _errorText;
    private bool _saved;
    private bool _pendingStart;

    public string PatternUrl
    {
        get => _patternUrl;
        set { if (SetProperty(ref _patternUrl, value)) Rebuild(); }
    }

    public string From
    {
        get => _from;
        set { if (SetProperty(ref _from, value)) Rebuild(); }
    }

    public string To
    {
        get => _to;
        set { if (SetProperty(ref _to, value)) Rebuild(); }
    }

    public string Digits
    {
        get => _digits;
        set { if (SetProperty(ref _digits, value)) Rebuild(); }
    }

    public string? ErrorText
    {
        get => _errorText;
        private set => SetProperty(ref _errorText, value);
    }

    public string CountButtonText
    {
        get => string.Format(_loc["Dialogs.Pattern.DownloadCount"], BuildUrls().Count);
    }

    public RelayCommand AddToQueueCommand { get; }

    public RelayCommand DownloadCommand { get; }

    public RelayCommand CancelCommand { get; }

    public bool PendingStart => _pendingStart;

    public void Reset()
    {
        PatternUrl = string.Empty;
        From = "1";
        To = "40";
        Digits = "3";
        ErrorText = null;
        _saved = false;
        _pendingStart = true;
        Rebuild();
    }

    public void Prefill(string url)
    {
        PatternUrl = url;
    }

    private List<string> BuildUrls()
    {
        var result = new List<string>();
        var pattern = PatternUrl.Trim();
        if (string.IsNullOrWhiteSpace(pattern) || !pattern.Contains('*'))
        {
            return result;
        }

        if (!int.TryParse(From.Trim(), out var from) || !int.TryParse(To.Trim(), out var to))
        {
            return result;
        }

        if (to < from || to - from + 1 > MaxFiles)
        {
            return result;
        }

        var digits = int.TryParse(Digits.Trim(), out var d) ? Math.Clamp(d, 1, 8) : 1;
        for (var i = from; i <= to; i++)
        {
            result.Add(pattern.Replace("*", i.ToString().PadLeft(digits, '0'), StringComparison.Ordinal));
        }

        return result;
    }

    private void Rebuild()
    {
        var urls = BuildUrls();
        PreviewLines.Clear();
        if (urls.Count == 0)
        {
            ErrorText = string.IsNullOrWhiteSpace(PatternUrl)
                ? null
                : _loc["Dialogs.Batch.Error.Invalid"];
        }
        else
        {
            ErrorText = null;
            var first = urls.Take(3).Select(Shorten).ToList();
            var last = Shorten(urls[^1]);
            foreach (var line in first)
            {
                PreviewLines.Add(line);
            }

            if (urls.Count > 3)
            {
                PreviewLines.Add("…");
                if (!string.Equals(last, first[^1], StringComparison.Ordinal))
                {
                    PreviewLines.Add(last);
                }
            }
        }

        OnPropertyChanged(nameof(PreviewTitle));
        OnPropertyChanged(nameof(CountButtonText));
        AddToQueueCommand.RaiseCanExecuteChanged();
        DownloadCommand.RaiseCanExecuteChanged();
    }

    private static string Shorten(string url)
    {
        if (url.Length <= 46)
        {
            return url;
        }

        var index = url.LastIndexOf('/');
        return "…" + (index >= 0 ? url[index..] : url[^40..]);
    }

    private bool CanConfirm()
    {
        if (BuildUrls().Count == 0)
        {
            return false;
        }

        return true;
    }

    private void Confirm(bool start)
    {
        if (!CanConfirm())
        {
            ErrorText = _loc["Dialogs.Batch.Error.Invalid"];
            return;
        }

        _saved = true;
        _pendingStart = start;
        CloseRequested?.Invoke(this, EventArgs.Empty);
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
        foreach (var url in BuildUrls())
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            var name = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
            var category = CategoryResolver.FromFileName(name);
            items.Add(new DownloadItem
            {
                Url = url,
                FileName = name,
                FolderPath = CategoryResolver.GetTargetDirectory(category, _settings.Settings.DownloadFolder, _settings.Settings),
                Category = category,
                Queue = "main"
            });
        }

        return items;
    }
}
