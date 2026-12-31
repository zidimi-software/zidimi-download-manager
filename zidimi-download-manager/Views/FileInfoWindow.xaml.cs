using System.Diagnostics;
using System.Windows;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.Views;

/// <summary>Download file info window, matching docs/ui_template/code/FileInfo.dc.html.</summary>
public partial class FileInfoWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly DownloadItem _model;
    private readonly LocalizationManager _loc;
    private readonly Action<DownloadItem, bool> _enqueue;
    private readonly Action? _addCategory;
    private readonly List<CategoryOption> _categories;

    private sealed record CategoryOption(DownloadCategory Value, string Label)
    {
        public override string ToString() => Label;
    }

    public FileInfoWindow(
        DownloadItem model,
        LocalizationManager loc,
        Action<DownloadItem, bool> enqueue,
        Action? addCategory)
    {
        InitializeComponent();
        _model = model;
        _loc = loc;
        _enqueue = enqueue;
        _addCategory = addCategory;

        var ext = Path.GetExtension(string.IsNullOrWhiteSpace(model.FileName) ? model.Url : model.FileName)?.TrimStart('.');
        ExtText.Text = string.IsNullOrWhiteSpace(ext) ? "FILE" : ext.ToUpperInvariant();
        UrlBox.Text = model.Url;
        PathBox.Text = model.FullFilePath;
        NoteBox.Text = model.Note ?? string.Empty;
        SizeText.Text = model.TotalBytes > 0 ? Format.Bytes(model.TotalBytes) : loc["Item.SizeUnknown"];
        ResumeText.Text = loc[model.IsRangeSupported ? "Dialogs.FileInfo.ResumeYes" : "Dialogs.FileInfo.ResumeNo"];

        _categories =
        [
            new CategoryOption(DownloadCategory.Archives, loc["Sidebar.Archives"]),
            new CategoryOption(DownloadCategory.Documents, loc["Sidebar.Documents"]),
            new CategoryOption(DownloadCategory.Video, loc["Sidebar.Video"]),
            new CategoryOption(DownloadCategory.Music, loc["Sidebar.Music"]),
            new CategoryOption(DownloadCategory.Programs, loc["Sidebar.Programs"]),
            new CategoryOption(DownloadCategory.Images, loc["Sidebar.Images"]),
            new CategoryOption(DownloadCategory.Torrent, loc["Sidebar.Torrent"]),
            new CategoryOption(DownloadCategory.Others, loc["Sidebar.Others"])
        ];
        CategoryBox.ItemsSource = _categories;
        CategoryBox.SelectedItem = _categories.FirstOrDefault(c => c.Value == model.Category) ?? _categories[^1];

        var archive = ext is "zip" or "rar" or "7z" or "tar" or "gz";
        ArchivesButton.Visibility = archive ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnAddCategoryClick(object sender, RoutedEventArgs e)
    {
        _addCategory?.Invoke();
        Close();
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = _loc["Dialogs.FileInfo.SaveAs"] };
        var current = Path.GetDirectoryName(PathBox.Text);
        if (Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }

        if (dialog.ShowDialog(this) == true)
        {
            PathBox.Text = Path.Combine(dialog.FolderName, Path.GetFileName(PathBox.Text));
        }
    }

    private void OnViewArchiveClick(object sender, RoutedEventArgs e)
    {
        if (File.Exists(PathBox.Text))
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{PathBox.Text}\"") { UseShellExecute = true }); } catch { }
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnLaterClick(object sender, RoutedEventArgs e) => Enqueue(start: false);

    private void OnStartClick(object sender, RoutedEventArgs e) => Enqueue(start: true);

    private void Enqueue(bool start)
    {
        _model.Category = (CategoryBox.SelectedItem as CategoryOption)?.Value ?? _model.Category;
        var full = PathBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(full))
        {
            var folder = Path.GetDirectoryName(full);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                _model.FolderPath = folder;
            }

            var name = Path.GetFileName(full);
            if (!string.IsNullOrWhiteSpace(name))
            {
                _model.FileName = name;
            }
        }

        _model.Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim();
        Close();
        _enqueue(_model, start);
    }
}
