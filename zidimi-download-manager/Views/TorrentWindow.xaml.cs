using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using MonoTorrent;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.Views;

/// <summary>Add torrent / magnet window, matching docs/ui_template/code/Torrent.dc.html.</summary>
public partial class TorrentWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly SettingsService _settings;
    private readonly LocalizationManager _loc;
    private readonly Action<DownloadItem, bool> _enqueue;
    private readonly ObservableCollection<TorrentFileRow> _rows = [];
    private bool _hasRealFiles;

    public TorrentWindow(SettingsService settings, LocalizationManager loc, Action<DownloadItem, bool> enqueue)
    {
        InitializeComponent();
        _settings = settings;
        _loc = loc;
        _enqueue = enqueue;

        FolderBox.Text = string.IsNullOrWhiteSpace(settings.Settings.TorrentFolder)
            ? Path.Combine(settings.Settings.DownloadFolder, "Torrent")
            : settings.Settings.TorrentFolder;
        FilesList.ItemsSource = _rows;

        StopSeedCheck.Content = string.Format(loc["Dialogs.Torrent.StopSeed"], settings.Settings.TorrentSeedRatio);
    }

    /// <summary>Fills the source box (used by the screenshot hook to preview a real torrent).</summary>
    public void SetSource(string source) => SourceBox.Text = source;

    private void OnSourceChanged(object sender, TextChangedEventArgs e) => SeedRows();

    private void SeedRows()
    {
        _rows.Clear();
        _hasRealFiles = false;

        var source = SourceBox.Text.Trim();
        if (string.IsNullOrEmpty(source))
        {
            SummaryText.Text = string.Empty;
            return;
        }

        var torrent = TryLoadTorrent(source);

        if (torrent is not null)
        {
            foreach (var file in torrent.Files)
            {
                AddRow(file.Path.Replace('\\', '/'), file.Length);
            }

            _hasRealFiles = _rows.Count > 0;
        }
        else
        {
            // A magnet link has no file list until the metadata is fetched; the
            // name comes from the "dn" parameter and the real files fill in later.
            AddRow(MagnetName(source), -1);
        }

        UpdateSummary();
    }

    private Torrent? TryLoadTorrent(string source)
    {
        try
        {
            if (source.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (File.Exists(source))
            {
                return Torrent.TryLoad(source, out var fileTorrent) ? fileTorrent : null;
            }

            if (Uri.TryCreate(source, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.AbsolutePath.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                var bytes = client.GetByteArrayAsync(uri).GetAwaiter().GetResult();

                return Torrent.TryLoad(bytes, out var remoteTorrent) ? remoteTorrent : null;
            }
        }
        catch (Exception)
        {
            // Unreadable or not-yet-complete input keeps the single placeholder row.
        }

        return null;
    }

    private void AddRow(string path, long length)
    {
        var row = new TorrentFileRow(path, length, _loc);
        row.PropertyChanged += (_, _) => UpdateSummary();
        _rows.Add(row);
    }

    private static string MagnetName(string source)
    {
        if (!MagnetLink.TryParse(source, out var magnet) || string.IsNullOrWhiteSpace(magnet.Name))
        {
            return "torrent-download";
        }

        return magnet.Name;
    }

    private void UpdateSummary()
    {
        SummaryText.Text = string.Format(
            _loc["Dialogs.Torrent.Summary"],
            _rows.Count(r => r.Selected),
            _rows.Count);
    }

    private void OnChooseFileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _loc["Dialogs.Torrent.ChooseFile"],
            Filter = "Torrent (*.torrent)|*.torrent|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) == true)
        {
            SourceBox.Text = dialog.FileName;
        }
    }

    private void OnChangeFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = _loc["Dialogs.Properties.SaveAt"] };
        if (Directory.Exists(FolderBox.Text))
        {
            dialog.InitialDirectory = FolderBox.Text;
        }

        if (dialog.ShowDialog(this) == true)
        {
            FolderBox.Text = dialog.FolderName;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        var source = SourceBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        var name = _rows.FirstOrDefault()?.Name ?? "torrent-download";
        if (!_hasRealFiles && _rows.Count == 1)
        {
            name = _rows[0].Name;
        }
        else if (_rows.Count > 0 && !source.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            name = Path.GetFileNameWithoutExtension(source);
        }

        foreach (var bad in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(bad, '_');
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            name = "torrent-download";
        }

        var folder = FolderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = _settings.Settings.DownloadFolder;
        }

        _settings.Settings.TorrentFolder = folder;
        _ = _settings.SaveAsync();

        var item = new DownloadItem
        {
            Url = source,
            FileName = name,
            FolderPath = folder,
            Category = DownloadCategory.Torrent,
            IsTorrent = true,
            TorrentStopSeed = StopSeedCheck.IsChecked == true,
            TorrentSeedRatio = _settings.Settings.TorrentSeedRatio
        };

        if (_hasRealFiles)
        {
            foreach (var row in _rows)
            {
                item.TorrentFiles.Add(new TorrentFileState
                {
                    Path = row.Path,
                    Length = row.Length,
                    Selected = row.Selected,
                    Priority = row.PriorityKey
                });
            }
        }

        Close();
        _enqueue(item, true);
    }
}

public sealed class TorrentFileRow : INotifyPropertyChanged
{
    private readonly LocalizationManager _loc;
    private bool _selected = true;
    private string _priority;

    public TorrentFileRow(string path, long length, LocalizationManager loc)
    {
        _loc = loc;
        Path = path;
        Name = path;
        Length = length;
        SizeText = length >= 0 ? Format.Bytes(length) : loc["Item.SizeUnknown"];
        Priorities = [loc["Dialogs.Torrent.PriorityHigh"], loc["Dialogs.Torrent.PriorityNormal"], loc["Dialogs.Torrent.PriorityLow"]];
        _priority = Priorities[1];
    }

    public string Path { get; }

    public string Name { get; }

    public long Length { get; }

    public string SizeText { get; }

    public string[] Priorities { get; }

    public bool Selected
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected))); } }
    }

    public string Priority
    {
        get => _priority;
        set { if (_priority != value) { _priority = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Priority))); } }
    }

    /// <summary>Priority key stored on the item: High, Normal or Low.</summary>
    public string PriorityKey =>
        _priority == _loc["Dialogs.Torrent.PriorityHigh"] ? "High" :
        _priority == _loc["Dialogs.Torrent.PriorityLow"] ? "Low" :
        "Normal";

    public event PropertyChangedEventHandler? PropertyChanged;
}
