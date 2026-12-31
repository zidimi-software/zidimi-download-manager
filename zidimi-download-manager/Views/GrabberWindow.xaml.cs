using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.Views;

/// <summary>Page scan wizard, matching docs/ui_template/code/Grabber.dc.html (3 steps).</summary>
public partial class GrabberWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private static readonly Regex LinkRegex = new(
        "(?:href|src)\\s*=\\s*[\"']([^\"'#]+)[\"']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly SettingsService _settings;
    private readonly LocalizationManager _loc;
    private readonly Action<IReadOnlyList<DownloadItem>> _enqueue;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly ObservableCollection<GrabberFileRow> _files = [];
    private int _step;
    private int _pagesScanned;

    private sealed record GrabberFileRow : INotifyPropertyChanged
    {
        private bool _selected = true;

        public GrabberFileRow(string name, string url, string sizeText)
        {
            Name = name;
            Url = url;
            SizeText = sizeText;
        }

        public string Name { get; }
        public string Url { get; }
        public string SizeText { get; }

        public bool Selected
        {
            get => _selected;
            set { if (_selected != value) { _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected))); } }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public GrabberWindow(SettingsService settings, LocalizationManager loc, string? startUrl, Action<IReadOnlyList<DownloadItem>> enqueue)
    {
        InitializeComponent();
        _settings = settings;
        _loc = loc;
        _enqueue = enqueue;

        FolderBox.Text = Path.Combine(settings.Settings.DownloadFolder, loc["Dialogs.Grabber.DefaultFolder"]);
        if (!string.IsNullOrWhiteSpace(startUrl))
        {
            StartUrlBox.Text = startUrl;
            ProjectNameBox.Text = SafeHost(startUrl);
        }

        FilesList.ItemsSource = _files;
    }

    private static string SafeHost(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : string.Empty;

    private void ShowStep(int step)
    {
        _step = Math.Clamp(step, 0, 2);
        ProjectPanel.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        FilterPanel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        ResultPanel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Tab0.IsChecked = _step == 0;
        Tab1.IsChecked = _step == 1;
        Tab2.IsChecked = _step == 2;
        BackButton.IsEnabled = _step > 0;
        NextButton.Content = _step switch
        {
            0 => _loc["Dialogs.Grabber.Next"],
            1 => _loc["Dialogs.Grabber.StartScan"],
            _ => string.Format(_loc["Dialogs.Grabber.DownloadCount"], _files.Count(f => f.Selected))
        };
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out var step))
        {
            ShowStep(step);
        }
    }

    private void OnFileCheckClick(object sender, RoutedEventArgs e)
    {
        if (_step == 2)
        {
            NextButton.Content = string.Format(_loc["Dialogs.Grabber.DownloadCount"], _files.Count(f => f.Selected));
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnBackClick(object sender, RoutedEventArgs e) => ShowStep(_step - 1);

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            ShowStep(1);
            return;
        }

        if (_step == 1)
        {
            NextButton.IsEnabled = false;
            try
            {
                await ScanAsync().ConfigureAwait(true);
            }
            finally
            {
                NextButton.IsEnabled = true;
            }

            ShowStep(2);
            return;
        }

        EnqueueSelected();
    }

    private async Task ScanAsync()
    {
        _files.Clear();
        _pagesScanned = 0;
        TreePanel.Children.Clear();

        var url = StartUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            ScanSummaryText.Text = _loc["Dialogs.Batch.Error.Url"];
            return;
        }

        var exts = ExtBox.Text.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.TrimStart('.').ToLowerInvariant()).ToHashSet();
        var skip = SkipBox.Text.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 0).ToArray();
        var template = TemplateBox.SelectedIndex;
        if (template == 1)
        {
            exts = ["png", "jpg", "jpeg", "gif", "webp", "svg", "bmp"];
        }
        else if (template == 2)
        {
            exts = ["mp4", "mkv", "webm", "mov", "avi", "m4v"];
        }
        else if (exts.Count == 0)
        {
            exts = ["pdf", "docx", "pptx", "zip"];
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd(AppSettings.DefaultUserAgent);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(true);
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
            _pagesScanned = 1;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in LinkRegex.Matches(html))
            {
                var raw = match.Groups[1].Value.Trim();
                if (!Uri.TryCreate(uri, raw, out var absolute) ||
                    (absolute.Scheme != Uri.UriSchemeHttp && absolute.Scheme != Uri.UriSchemeHttps))
                {
                    continue;
                }

                if (SameDomainCheck.IsChecked == true &&
                    !string.Equals(absolute.Host, uri.Host, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var name = Uri.UnescapeDataString(Path.GetFileName(absolute.AbsolutePath));
                var ext = Path.GetExtension(name)?.TrimStart('.').ToLowerInvariant() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(ext) || !exts.Contains(ext) || !seen.Add(absolute.AbsoluteUri))
                {
                    continue;
                }

                if (skip.Any(pattern => WildcardMatch(name, pattern)) ||
                    skip.Any(pattern => WildcardMatch(absolute.AbsoluteUri, pattern)))
                {
                    continue;
                }

                _files.Add(new GrabberFileRow(name, absolute.AbsoluteUri, "—"));
            }

            // Simple source tree: host and path segments.
            TreePanel.Children.Add(new TextBlock { Text = uri.Host, FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
            foreach (var segment in uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                TreePanel.Children.Add(new TextBlock { Text = segment, Margin = new Thickness(12, 0, 0, 0), FontSize = 12.5 });
            }
        }
        catch
        {
            ScanSummaryText.Text = _loc["Dialogs.Batch.Error.Scan"];
            return;
        }

        ScanSummaryText.Text = string.Format(_loc["Dialogs.Grabber.ScanSummary"], _pagesScanned, _files.Count);
        NextButton.Content = string.Format(_loc["Dialogs.Grabber.DownloadCount"], _files.Count);
    }

    private static bool WildcardMatch(string text, string pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }

        var regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(text, regex, RegexOptions.IgnoreCase);
    }

    private void EnqueueSelected()
    {
        var folder = FolderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = Path.Combine(_settings.Settings.DownloadFolder, "Quét trang");
        }

        var items = new List<DownloadItem>();
        foreach (var file in _files.Where(f => f.Selected))
        {
            var category = CategoryResolver.FromFileName(file.Name);
            items.Add(new DownloadItem
            {
                Url = file.Url,
                FileName = file.Name,
                FolderPath = folder,
                Category = category,
                Queue = "main"
            });
        }

        Close();
        if (items.Count > 0)
        {
            _enqueue(items);
        }
    }

    private void OnSaveProjectClick(object sender, RoutedEventArgs e)
    {
        _settings.Settings.LastGrabberUrl = StartUrlBox.Text.Trim();
        _settings.Settings.LastGrabberName = ProjectNameBox.Text.Trim();
        _ = _settings.SaveAsync();
    }
}
