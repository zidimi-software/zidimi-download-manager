using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zidimi.Core.Localization;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager.Views;

/// <summary>
/// Download detail window, matching docs/ui_template/code/Detail.dc.html:
/// tabs for download status, per-file speed limit and actions when finished.
/// Also shows the overall progress, per-segment bars and the segment table.
/// </summary>
public partial class DownloadDetailsWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly DownloadItemViewModel _viewModel;
    private readonly LocalizationManager _localization;
    private readonly Action<DownloadItemViewModel> _pauseResume;
    private readonly Action<DownloadItemViewModel> _cancel;
    private readonly System.Windows.Threading.DispatcherTimer _refreshTimer;
    private bool _loading;
    private int _lastSegmentCount = -1;

    public ObservableCollection<DetailSegmentRow> SegmentRows { get; } = [];

    public DownloadDetailsWindow(
        DownloadItemViewModel viewModel,
        LocalizationManager localization,
        Action<DownloadItemViewModel> pauseResume,
        Action<DownloadItemViewModel> cancel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _localization = localization;
        _pauseResume = pauseResume;
        _cancel = cancel;

        SegmentBars.ItemsSource = SegmentRows;
        SegmentList.ItemsSource = SegmentRows;

        LoadOptions();
        RefreshDetails();

        _localization.LanguageChanged += OnLanguageChanged;
        _refreshTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _refreshTimer.Tick += (_, _) => RefreshDetails();
        _refreshTimer.Start();
        Closed += (_, _) =>
        {
            _refreshTimer.Stop();
            _localization.LanguageChanged -= OnLanguageChanged;
        };
    }

    private void LoadOptions()
    {
        _loading = true;
        var item = _viewModel.Model;
        SpeedLimitCheck.IsChecked = item.SpeedLimitEnabled;
        SpeedLimitBox.Text = (item.SpeedLimitKBps > 0 ? item.SpeedLimitKBps : 2048).ToString();
        RememberLimitCheck.IsChecked = item.RememberSpeedLimit;
        ShowCompleteCheck.IsChecked = item.ShowCompleteWindow;
        ScanCheck.IsChecked = item.ScanAfterDownload;
        ExitAppCheck.IsChecked = item.ExitAppOnComplete;
        ShutdownCheck.IsChecked = item.ShutdownOnComplete;
        ShutdownKindBox.SelectedIndex = item.ShutdownKind switch
        {
            CompletionAction.Sleep => 1,
            CompletionAction.Hibernate => 2,
            _ => 0
        };
        _loading = false;
    }

    public void RefreshDetails()
    {
        var item = _viewModel.Model;
        var downloaded = Math.Max(0, item.DownloadedBytes);
        var totalKnown = item.TotalBytes > 0;
        var totalText = totalKnown ? Format.Bytes(item.TotalBytes) : _localization["Item.SizeUnknown"];
        var progress = totalKnown
            ? Math.Clamp(downloaded * 100d / item.TotalBytes, 0d, 100d)
            : item.Status == DownloadStatus.Completed ? 100d : 0d;

        Title = $"{progress:0}% {item.FileName}";
        ProgressBarForWindow(item);

        var speedText = item.Status == DownloadStatus.Downloading
            ? Format.Speed(item.CurrentSpeedBytesPerSecond)
            : "—";
        var remaining = item.Status == DownloadStatus.Downloading && totalKnown && item.CurrentSpeedBytesPerSecond >= 1024
            ? Format.Duration((item.TotalBytes - downloaded) / item.CurrentSpeedBytesPerSecond)
            : "—";

        UrlValueText.Text = item.Url;
        StateValueText.Text = StateText(item);
        SizeValueText.Text = totalText;
        DownloadedValueText.Text = totalKnown
            ? $"{Format.Bytes(downloaded)} ({progress:0}%)"
            : Format.Bytes(downloaded);
        SpeedValueText.Text = speedText;
        RemainingValueText.Text = remaining;
        ResumableValueText.Text = _localization[item.IsRangeSupported ? "Item.ResumableYes" : "Item.ResumableNo"];

        PauseResumeButton.Content = _viewModel.CanResume ? _localization["Item.Resume"] : _localization["Item.Pause"];
        PauseResumeButton.IsEnabled = _viewModel.CanPauseOrResume;

        RefreshSegments(item, progress, totalKnown);

        void ProgressBarForWindow(DownloadItem model)
        {
            OverallProgressBar.IsIndeterminate = !totalKnown && model.Status is DownloadStatus.Downloading or DownloadStatus.Queued;
            OverallProgressBar.Value = progress;
        }
    }

    private string StateText(DownloadItem item) => item.Status switch
    {
        DownloadStatus.Queued => _localization["Status.Queued"],
        DownloadStatus.Downloading => _localization["Details.LogReceiving"],
        DownloadStatus.Paused => _localization["Status.Paused"],
        DownloadStatus.Completed => _localization["Status.Completed"],
        DownloadStatus.Failed => _localization["Status.Failed"],
        _ => _localization["Status.Deleted"]
    };

    private void RefreshSegments(DownloadItem item, double overallProgress, bool totalKnown)
    {
        DownloadSegmentState[] segments;
        try
        {
            segments = item.Segments.ToArray();
        }
        catch (InvalidOperationException)
        {
            return;
        }
        catch (ArgumentException)
        {
            return;
        }

        if (segments.Length == 0)
        {
            if (_lastSegmentCount != 0)
            {
                _lastSegmentCount = 0;
                SegmentRows.Clear();
                SegmentRows.Add(new DetailSegmentRow("1", totalKnown ? $"{overallProgress:0}%" : Format.Bytes(item.DownloadedBytes), StateText(item), overallProgress));
            }
            else
            {
                SegmentRows[0].Update("1", totalKnown ? $"{overallProgress:0}%" : Format.Bytes(item.DownloadedBytes), StateText(item), overallProgress);
            }

            return;
        }

        while (SegmentRows.Count > segments.Length)
        {
            SegmentRows.RemoveAt(SegmentRows.Count - 1);
        }

        while (SegmentRows.Count < segments.Length)
        {
            SegmentRows.Add(new DetailSegmentRow(string.Empty, string.Empty, string.Empty, 0));
        }

        _lastSegmentCount = segments.Length;

        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var knownLength = segment.End >= segment.Start;
            var length = knownLength ? segment.End - segment.Start + 1 : -1;
            var downloaded = Math.Max(0, segment.Position - segment.Start);
            if (knownLength)
            {
                downloaded = Math.Clamp(downloaded, 0, length);
            }

            var isComplete = item.Status == DownloadStatus.Completed || (knownLength && segment.Position > segment.End);
            var state = isComplete
                ? _localization["Dialogs.Details.SegmentCompleted"]
                : item.Status == DownloadStatus.Paused
                    ? _localization["Status.Paused"]
                    : item.Status == DownloadStatus.Failed
                        ? _localization["Status.Failed"]
                        : downloaded > 0 ? _localization["Details.LogReceiving"] : _localization["Dialogs.Details.SegmentWaiting"];
            var percent = knownLength && length > 0
                ? Math.Clamp(downloaded * 100d / length, 0d, 100d)
                : isComplete ? 100d : 0d;

            var stateWithRange = knownLength
                ? $"{state} · {Format.Bytes(downloaded)} / {Format.Bytes(length)}"
                : state;
            SegmentRows[i].Update((i + 1).ToString(), Format.Bytes(downloaded), stateWithRange, percent);
        }
    }

    private void OnOptionChanged(object sender, RoutedEventArgs e)
    {
        if (!_loading)
        {
            ApplyOptions();
        }
    }

    private void OnSpeedLimitTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_loading)
        {
            ApplyOptions();
        }
    }

    private void OnShutdownKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
        {
            ApplyOptions();
        }
    }

    private void ApplyOptions()
    {
        var item = _viewModel.Model;
        item.SpeedLimitEnabled = SpeedLimitCheck.IsChecked == true;
        if (int.TryParse(SpeedLimitBox.Text.Trim(), out var limit))
        {
            item.SpeedLimitKBps = Math.Clamp(limit, 0, 1_048_576);
        }

        item.RememberSpeedLimit = RememberLimitCheck.IsChecked == true;
        item.ShowCompleteWindow = ShowCompleteCheck.IsChecked == true;
        item.ScanAfterDownload = ScanCheck.IsChecked == true;
        item.ExitAppOnComplete = ExitAppCheck.IsChecked == true;
        item.ShutdownOnComplete = ShutdownCheck.IsChecked == true;
        item.ShutdownKind = ShutdownKindBox.SelectedIndex switch
        {
            1 => CompletionAction.Sleep,
            2 => CompletionAction.Hibernate,
            _ => CompletionAction.Shutdown
        };
        _viewModel.Main.SaveNow();
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag })
        {
            return;
        }

        StatusPanel.Visibility = tag == "status" ? Visibility.Visible : Visibility.Collapsed;
        SpeedPanel.Visibility = tag == "speed" ? Visibility.Visible : Visibility.Collapsed;
        DonePanel.Visibility = tag == "done" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLanguageChanged(object? sender, LanguageInfo language)
    {
        RefreshDetails();
    }

    private void OnPauseResumeClick(object sender, RoutedEventArgs e)
    {
        _pauseResume(_viewModel);
        RefreshDetails();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => _cancel(_viewModel);

    private void OnHideClick(object sender, RoutedEventArgs e) => Close();
}

public sealed class DetailSegmentRow : System.ComponentModel.INotifyPropertyChanged
{
    private string _indexText;
    private string _downloadedText;
    private string _stateText;
    private double _progressPercent;

    public DetailSegmentRow(string indexText, string downloadedText, string stateText, double progressPercent)
    {
        _indexText = indexText;
        _downloadedText = downloadedText;
        _stateText = stateText;
        _progressPercent = progressPercent;
    }

    public string IndexText { get => _indexText; private set => Set(ref _indexText, value); }
    public string DownloadedText { get => _downloadedText; private set => Set(ref _downloadedText, value); }
    public string StateText { get => _stateText; private set => Set(ref _stateText, value); }
    public double ProgressPercent { get => _progressPercent; private set => Set(ref _progressPercent, value); }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public void Update(string indexText, string downloadedText, string stateText, double progressPercent)
    {
        IndexText = indexText;
        DownloadedText = downloadedText;
        StateText = stateText;
        ProgressPercent = progressPercent;
    }

    private void Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }
}
