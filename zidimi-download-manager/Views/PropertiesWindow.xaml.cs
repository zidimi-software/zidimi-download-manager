using System.Diagnostics;
using System.Windows;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager.Views;

/// <summary>File properties window, matching docs/ui_template/code/Properties.dc.html.</summary>
public partial class PropertiesWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly DownloadItemViewModel _item;
    private readonly LocalizationManager _loc;
    private readonly Action _save;
    private readonly Action<DownloadItemViewModel> _changeUrl;

    public PropertiesWindow(DownloadItemViewModel item, LocalizationManager loc, Action save, Action<DownloadItemViewModel> changeUrl)
    {
        InitializeComponent();
        _item = item;
        _loc = loc;
        _save = save;
        _changeUrl = changeUrl;

        var model = item.Model;
        var displayName = string.IsNullOrWhiteSpace(model.FileName) ? model.Url : model.FileName;
        var ext = Path.GetExtension(displayName)?.TrimStart('.');
        ExtText.Text = string.IsNullOrWhiteSpace(ext) ? "FILE" : ext.ToUpperInvariant();
        NameText.Text = displayName;
        SummaryText.Text = $"{StateText(model)} · {item.ProgressPercent:0}% · {(model.TotalBytes > 0 ? Format.Bytes(model.TotalBytes) : loc["Item.SizeUnknown"])}";
        UrlBox.Text = model.Url;
        SourceBox.Text = model.SourceUrl ?? string.Empty;
        FolderBox.Text = model.FolderPath;
        UserBox.Text = model.Username ?? string.Empty;
        PassBox.Password = model.Password ?? string.Empty;
        NoteBox.Text = model.Note ?? string.Empty;
    }

    private string StateText(DownloadItem model) => model.Status switch
    {
        DownloadStatus.Queued => _loc["Status.Queued"],
        DownloadStatus.Downloading => _loc["Status.Downloading"],
        DownloadStatus.Paused => _loc["Status.Paused"],
        DownloadStatus.Completed => _loc["Status.Completed"],
        DownloadStatus.Failed => _loc["Status.Failed"],
        _ => _loc["Status.Deleted"]
    };

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsText() || string.IsNullOrEmpty(Clipboard.GetText()))
        {
            try { Clipboard.SetText(UrlBox.Text); } catch { }
        }
    }

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text.Trim();
        if (Directory.Exists(folder))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
    }

    private void OnChangeUrlClick(object sender, RoutedEventArgs e)
    {
        _changeUrl(_item);
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var model = _item.Model;
        if (Uri.TryCreate(UrlBox.Text.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            model.Url = UrlBox.Text.Trim();
        }

        model.SourceUrl = string.IsNullOrWhiteSpace(SourceBox.Text) ? null : SourceBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(FolderBox.Text))
        {
            model.FolderPath = FolderBox.Text.Trim();
        }

        model.Username = string.IsNullOrWhiteSpace(UserBox.Text) ? null : UserBox.Text.Trim();
        model.Password = string.IsNullOrWhiteSpace(PassBox.Password) ? null : PassBox.Password;
        model.Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim();
        _save();
        Close();
    }
}
