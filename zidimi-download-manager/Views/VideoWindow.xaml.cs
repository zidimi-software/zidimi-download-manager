using System.Windows;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Views;

/// <summary>Web video download window, matching docs/ui_template/code/Video.dc.html.</summary>
public partial class VideoWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly string _url;
    private readonly Action<DownloadItem, bool> _enqueue;

    public VideoWindow(string url, string suggestedName, LocalizationManager loc, Action<DownloadItem, bool> enqueue)
    {
        InitializeComponent();
        _url = url;
        _enqueue = enqueue;
        NameBox.Text = suggestedName;
        Title = loc["Dialogs.Video.Title"];

        if (!string.IsNullOrWhiteSpace(url))
        {
            try
            {
                var host = new Uri(url).Host;
                if (string.IsNullOrWhiteSpace(suggestedName))
                {
                    NameBox.Text = host;
                }
            }
            catch
            {
            }
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnLaterClick(object sender, RoutedEventArgs e) => Enqueue(start: false);

    private void OnDownloadClick(object sender, RoutedEventArgs e) => Enqueue(start: true);

    private void Enqueue(bool start)
    {
        var name = NameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "video";
        }

        foreach (var bad in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(bad, '_');
        }

        var audioOnly = AudioOnly.IsChecked == true;
        var item = new DownloadItem
        {
            Url = _url,
            FileName = name + (audioOnly ? ".m4a" : ".mp4"),
            Category = audioOnly ? DownloadCategory.Music : DownloadCategory.Video,
            IsRangeSupported = true
        };
        Close();
        _enqueue(item, start);
    }
}
