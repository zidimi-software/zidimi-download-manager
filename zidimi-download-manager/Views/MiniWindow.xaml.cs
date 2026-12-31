using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager.Views;

/// <summary>Mini drop box, matching docs/ui_template/code/Mini.dc.html.</summary>
public partial class MiniWindow : Window
{
    private readonly MainViewModel _main;
    private readonly Action<string> _enqueueUrl;
    private readonly LocalizationManager _loc;
    private readonly DispatcherTimer _timer;

    public MiniWindow(MainViewModel main, LocalizationManager loc, Action<string> enqueueUrl)
    {
        InitializeComponent();
        _main = main;
        _loc = loc;
        _enqueueUrl = enqueueUrl;

        Left = SystemParameters.WorkArea.Right - Width - 8;
        Top = SystemParameters.WorkArea.Top + 48;

        _timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(700)
        };
        _timer.Tick += (_, _) => RefreshStats();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        RefreshStats();

        DropHint.Text = loc["Dialogs.Mini.DropHint"];
    }

    private void RefreshStats()
    {
        SpeedText.Text = _main.TotalSpeedText.Replace("↓ ", string.Empty);
        FilesText.Text = _main.ActiveCountText;

        var items = _main.Items.Where(i => i.Model.Status != Models.DownloadStatus.Deleted).ToList();
        MiniProgress.Value = items.Count == 0 ? 0 : items.Average(i => i.ProgressPercent);
    }

    private void OnDragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnDropDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Text)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        var text = e.Data.GetData(DataFormats.UnicodeText) as string ?? e.Data.GetData(DataFormats.Text) as string;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Uri.TryCreate(line, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                _enqueueUrl(line);
            }
        }
    }
}
