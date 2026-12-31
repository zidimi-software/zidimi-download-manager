using System.Windows;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.Views;

/// <summary>Download completed window, matching docs/ui_template/code/Complete.dc.html.</summary>
public partial class CompleteWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly DownloadItem _item;
    private readonly LocalizationManager _loc;
    private readonly Action _openFile;
    private readonly Action _openFolder;
    private readonly Action<bool> _suppressChanged;

    public CompleteWindow(
        DownloadItem item,
        LocalizationManager loc,
        Action openFile,
        Action openFolder,
        Action<bool> suppressChanged)
    {
        InitializeComponent();

        _item = item;
        _loc = loc;
        _openFile = openFile;
        _openFolder = openFolder;
        _suppressChanged = suppressChanged;

        var ext = Path.GetExtension(item.FileName)?.TrimStart('.');
        ExtText.Text = string.IsNullOrWhiteSpace(ext) ? "FILE" : ext.ToUpperInvariant();
        FileNameText.Text = item.FileName;
        var size = item.TotalBytes > 0 ? Format.Bytes(item.TotalBytes) : _loc["Item.SizeUnknown"];
        SummaryText.Text = string.Format(_loc["Dialogs.Complete.Summary"], size, Format.Duration(item.ActiveSeconds));
        PathBox.Text = item.FullFilePath;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        _openFile();
        Close();
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        _openFolder();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DontShowCheck.IsChecked == true)
        {
            _suppressChanged(true);
        }

        base.OnClosed(e);
    }
}
