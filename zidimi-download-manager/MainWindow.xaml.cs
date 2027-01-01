using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.UI.Wpf.Controls.Menu;
using Zidimi.DownloadManager.Services;
using Zidimi.DownloadManager.ViewModels;
using Zidimi.DownloadManager.Views;

namespace Zidimi.DownloadManager;

public partial class MainWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly MainViewModel _viewModel;
    private readonly SettingsService _settings;
    private readonly DownloadEngine _engine;
    private readonly LocalizationManager _localization;
    private readonly ThemeManager _themes;
    private readonly AddDownloadViewModel _addDownload;
    private readonly BatchDownloadViewModel _batchDownload;
    private readonly PatternDownloadViewModel _patternDownload;
    private readonly TrayService _trayService;
    private SettingsViewModel? _settingsViewModel;
    private SettingsWindow? _settingsWindow;
    private SchedulerWindow? _schedulerWindow;
    private GrabberWindow? _grabberWindow;
    private MiniWindow? _miniWindow;
    private TorrentWindow? _torrentWindow;
    private VideoWindow? _videoWindow;
    private DownloadItemViewModel? _deleteCandidate;
    private DownloadItemViewModel? _duplicateExisting;
    private DownloadItem? _duplicatePending;
    private bool _duplicateStart = true;
    private readonly Dictionary<Guid, DownloadDetailsWindow> _detailWindows = [];
    private readonly DispatcherTimer _columnSaveTimer;
    private ContextMenu? _headerMenu;
    private bool _restoringColumns;
    private bool _forceExit;

    private static readonly (string Key, double Width, double MinWidth)[] DefaultDownloadColumns =
    [
        ("Name", 0, 140),
        ("Size", 78, 60),
        ("Status", 118, 100),
        ("Speed", 72, 64),
        ("Remaining", 92, 80),
        ("SeedsPeers", 86, 80),
        ("Added", 90, 80)
    ];

    private static readonly Dictionary<string, SortField> ColumnSortFields =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = SortField.Name,
            ["Size"] = SortField.Size,
            ["Status"] = SortField.Status,
            ["Speed"] = SortField.Speed,
            ["Remaining"] = SortField.Remaining,
            ["SeedsPeers"] = SortField.SeedsPeers,
            ["Added"] = SortField.AddedTime
        };

    public MainWindow(
        MainViewModel viewModel,
        SettingsService settings,
        DownloadEngine engine,
        LocalizationManager localization,
        ThemeManager themes,
        Zidimi.Windows.Shell.IShellFolderPicker folderPicker)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _settings = settings;
        _engine = engine;
        _localization = localization;
        _themes = themes;

        _addDownload = new AddDownloadViewModel(settings, folderPicker, localization);
        _addDownload.CloseRequested += (_, _) =>
        {
            var added = _addDownload.BuildItems();
            var start = _addDownload.PendingStart;
            CloseDialog(AddDialog);

            foreach (var item in added)
            {
                EnqueueDownload(item, start);
            }
        };
        AddDialog.DataContext = _addDownload;

        _batchDownload = new BatchDownloadViewModel(settings, localization);
        _batchDownload.CloseRequested += (_, _) =>
        {
            var added = _batchDownload.BuildItems();
            CloseDialog(BatchDialog);

            foreach (var item in added)
            {
                _viewModel.AddDownload(item);
            }

            if (added.Count > 0)
            {
                _viewModel.ShowToast(
                    _localization["Toolbar.AddBatch"],
                    string.Format(_localization["Messages.BatchAdded"], added.Count),
                    "Icon.File.Text",
                    "AccentBrush");
            }
        };
        BatchDialog.DataContext = _batchDownload;
        viewModel.Batch = _batchDownload;

        _patternDownload = new PatternDownloadViewModel(settings, localization);
        _patternDownload.CloseRequested += (_, _) =>
        {
            var added = _patternDownload.BuildItems();
            var start = _patternDownload.PendingStart;
            CloseDialog(PatternDialog);

            foreach (var item in added)
            {
                _viewModel.AddDownload(item, start);
            }

            if (added.Count > 0)
            {
                _viewModel.ShowToast(
                    _localization["Dialogs.Pattern.Title"],
                    string.Format(_localization["Messages.BatchAdded"], added.Count),
                    "Icon.File.Text",
                    "AccentBrush");
            }
        };
        PatternDialog.DataContext = _patternDownload;

        _trayService = new TrayService(
            this,
            localization: _localization,
            onAddRequested: () => OpenAddDialog(null),
            onPauseAllRequested: () => _viewModel.PauseAllCommand.Execute(null),
            onResumeAllRequested: () => _viewModel.ResumeAllCommand.Execute(null),
            onExitRequested: ForceExit,
            onSettingsRequested: OpenSettingsDialog,
            onToggleSpeedLimitRequested: () => _viewModel.ToggleSpeedLimitCommand.Execute(null),
            summaryProvider: () => $"↓ {_viewModel.TotalSpeedText.Replace("↓ ", string.Empty)} · {_viewModel.ActiveCountText}",
            speedLimitProvider: () => _viewModel.SpeedLimitStatusText);

        DataContext = viewModel;

        _columnSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _columnSaveTimer.Tick += (_, _) =>
        {
            _columnSaveTimer.Stop();
            PersistDownloadColumns();
        };
        InitDownloadColumns();

        viewModel.AddRequested += (_, _) => OpenAddDialog(null);
        viewModel.BatchRequested += (_, _) => OpenBatchDialog();
        viewModel.ScanRequested += (_, _) => OpenGrabberDialog();
        viewModel.ItemCompleted += (_, model) => ShowCompleteWindow(model);
        viewModel.PatternRequested += (_, _) => OpenPatternDialog();
        viewModel.SchedulerRequested += (_, _) => OpenSchedulerDialog();
        viewModel.SettingsRequested += (_, _) => OpenSettingsDialog();
        viewModel.AboutRequested += (_, _) => OpenAboutDialog();
        viewModel.ExtensionsRequested += (_, _) => ShowDialog(ExtensionsDialog);
        viewModel.DeleteRequested += (_, item) =>
        {
            if (item is not null)
            {
                OpenDeleteDialog(item);
            }
        };

        viewModel.RefreshLinkRequested += (_, item) => OpenRefreshLink(item);

        viewModel.InfoRequested += (_, item) =>
        {
            if (item is not null)
            {
                OpenInfoDialog(item);
            }
        };

        _localization.LanguageChanged += OnLanguageChanged;
        viewModel.FocusSearchRequested += (_, _) =>
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        };

        AboutVersionText.Text = $"{_localization["Dialogs.About.Version"]} {VersionText()}";
        AboutLicenseText.Text =
            $"{_localization["Dialogs.About.License"]}   ·   {_localization["Dialogs.About.BuiltWith"]}";

        Activated += OnWindowActivated;

        Loaded += (_, _) =>
        {
            if (_settings.Settings.ShowDropBox)
            {
                OnMiniBoxClick(this, new RoutedEventArgs());
            }
        };
    }

    private static string VersionText() =>
        typeof(MainWindow).Assembly.GetName().Version is { } version
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "1.0.0";

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or ComboBox or PasswordBox)
        {
            return;
        }

        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        var alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
        var item = _viewModel.SelectedItem;

        if (!ctrl && !alt && e.Key == Key.Space && item is not null)
        {
            if (item.CanPauseOrResume)
            {
                _viewModel.PauseResumeCommand.Execute(item);
            }
            e.Handled = true;
        }
        else if (!ctrl && !alt && e.Key == Key.Enter && item is not null)
        {
            _viewModel.OpenFileCommand.Execute(item);
            e.Handled = true;
        }
        else if (!ctrl && !alt && e.Key == Key.F2)
        {
            OnRowRenameClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (alt && e.SystemKey == Key.Enter)
        {
            OpenPropertiesRow();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.C && item is not null)
        {
            _viewModel.CopyLinkCommand.Execute(item);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.V)
        {
            _viewModel.PasteFromClipboardCommand.Execute(null);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.O)
        {
            OnAddTorrentClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.OemComma)
        {
            OpenSettingsDialog();
            e.Handled = true;
        }
    }

    private void OpenPropertiesRow()
    {
        if (_viewModel.SelectedItem is { } row)
        {
            OpenProperties(row);
        }
    }

    private void OnInstallExtensionClick(object sender, RoutedEventArgs e)
    {
        var (ok, detail) = NativeHostRegistry.Install();
        var title = _localization["Menu.InstallExtension"];
        if (ok)
        {
            _viewModel.ShowToast(title, detail, "Icon.Status.CheckCircle.Outline", "SuccessBrush");
        }
        else
        {
            _viewModel.ShowToast(title, detail, "Icon.Status.Warning", "DangerBrush");
        }
    }

    // ------------------------------------------------------------ add download

    private void OpenAddDialog(string? prefillUrl)
    {
        _addDownload.Reset();

        if (!string.IsNullOrWhiteSpace(prefillUrl))
        {
            _addDownload.PrefillFromClipboard(prefillUrl);
        }

        ShowDialog(AddDialog);
    }

    private void OnAddDialogCancelClick(object sender, RoutedEventArgs e) =>
        CloseDialog(AddDialog);

    // ------------------------------------------------------------ duplicate check & complete window

    private void EnqueueDownload(DownloadItem item, bool start)
    {
        var existing = _viewModel.FindByUrl(item.Url);
        if (existing is null)
        {
            _viewModel.AddDownload(item, start);
            return;
        }

        _duplicateExisting = existing;
        _duplicatePending = item;
        _duplicateStart = start;

        var fileName = string.IsNullOrWhiteSpace(existing.FileName) ? item.FileName : existing.FileName;
        DuplicateLeadText.Inlines.Clear();
        DuplicateLeadText.Inlines.Add(new System.Windows.Documents.Run(_localization["Dialogs.Duplicate.Lead"] + " "));
        DuplicateLeadText.Inlines.Add(new System.Windows.Documents.Run(fileName) { FontWeight = FontWeights.SemiBold });
        DuplicateLeadText.Inlines.Add(new System.Windows.Documents.Run(" " + _localization["Dialogs.Duplicate.Tail"]));

        var percent = Math.Clamp((int)Math.Round(existing.ProgressPercent), 0, 100);
        DuplicateProgressText.Text = string.Format(_localization["Dialogs.Duplicate.Progress"], percent);
        DuplicateNewNameText.Text = string.Format(_localization["Dialogs.Duplicate.NewNameHint"], SuggestCopyName(fileName));
        DuplicateResumeChoice.IsChecked = true;
        ShowDialog(DuplicateDialog);
    }

    private string SuggestCopyName(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (var n = 2; n < 1000; n++)
        {
            var candidate = $"{stem} ({n}){ext}";
            if (_viewModel.Items.All(i => !string.Equals(i.FileName, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }

        return $"{stem} (2){ext}";
    }

    private void OnDuplicateCancelClick(object sender, RoutedEventArgs e)
    {
        CloseDialog(DuplicateDialog);
        _duplicateExisting = null;
        _duplicatePending = null;
    }

    private void OnDuplicateContinueClick(object sender, RoutedEventArgs e)
    {
        var existing = _duplicateExisting;
        var pending = _duplicatePending;
        var start = _duplicateStart;
        CloseDialog(DuplicateDialog);
        _duplicateExisting = null;
        _duplicatePending = null;

        if (existing is null || pending is null)
        {
            return;
        }

        if (DuplicateResumeChoice.IsChecked == true)
        {
            if (existing.CanResume)
            {
                _viewModel.PauseResumeCommand.Execute(existing);
            }

            return;
        }

        pending.FileName = SuggestCopyName(string.IsNullOrWhiteSpace(existing.FileName) ? pending.FileName : existing.FileName);
        _viewModel.AddDownload(pending, start);
    }

    private void ShowCompleteWindow(DownloadItem model)
    {
        if (!model.ShowCompleteWindow || _settings.Settings.SuppressCompleteDialog ||
            !_settings.Settings.ShowCompleteWindowOnComplete)
        {
            return;
        }

        var item = _viewModel.Items.FirstOrDefault(i => i.Model == model);
        var window = new CompleteWindow(
            model,
            _localization,
            openFile: () => { if (item is not null) _viewModel.OpenFileCommand.Execute(item); },
            openFolder: () => { if (item is not null) _viewModel.OpenFolderCommand.Execute(item); },
            suppressChanged: suppress =>
            {
                _settings.Settings.SuppressCompleteDialog = suppress;
                _ = _settings.SaveAsync();
            })
        {
            Owner = this
        };
        window.Show();
    }

    // ------------------------------------------------------------ dialog overlay helpers

    private void ShowDialog(UIElement overlay)
    {
        overlay.Visibility = Visibility.Visible;
    }

    private void CloseDialog(UIElement overlay)
    {
        overlay.Visibility = Visibility.Collapsed;
    }

    private void OnDetailTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } &&
            Enum.TryParse<DetailTab>(tag, out var tab))
        {
            _viewModel.SelectedDetailTab = tab;
        }
    }

    private void OnExitMenuClick(object sender, RoutedEventArgs e) => ForceExit();

    // ------------------------------------------------------------ batch download

    private void OpenBatchDialog()
    {
        _batchDownload.Reset();
        ShowDialog(BatchDialog);
    }

    private void OpenPatternDialog()
    {
        _patternDownload.Reset();
        ShowDialog(PatternDialog);
    }

    private void OnBatchDialogCancelClick(object sender, RoutedEventArgs e) =>
        CloseDialog(BatchDialog);

    private void OnPatternDialogCancelClick(object sender, RoutedEventArgs e) =>
        CloseDialog(PatternDialog);

    // ------------------------------------------------------------ import / export list

    private void OnImportListClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _localization["Menu.ImportList"],
            Filter = "Text (*.txt)|*.txt|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var added = 0;
        foreach (var raw in File.ReadAllLines(dialog.FileName))
        {
            var url = raw.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            if (_viewModel.FindByUrl(url) is not null)
            {
                continue;
            }

            _viewModel.AddDownload(new DownloadItem { Url = url, FolderPath = _settings.Settings.DownloadFolder });
            added++;
        }

        _viewModel.ShowToast(_localization["Menu.ImportList"], string.Format(_localization["Messages.BatchAdded"], added), "Icon.File.Text", "AccentBrush");
    }

    private void OnExportListClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = _localization["Menu.ExportList"],
            Filter = "Text (*.txt)|*.txt",
            FileName = "zidimi-downloads.txt"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        File.WriteAllLines(dialog.FileName, _viewModel.Items.Select(item => item.Url));
        _viewModel.ShowToast(_localization["Menu.ExportList"], _localization["Messages.ListSaved"], "Icon.Action.Copy", "AccentBrush");
    }

    // ------------------------------------------------------------ settings

    private void OpenSettingsDialog()
    {
        _settingsViewModel = new SettingsViewModel(
            _settings,
            _engine,
            _themes,
            _localization,
            new Zidimi.Windows.Shell.ShellFolderPicker());

        // A real window now (was a modal dialog): stays above the main window,
        // and the user can freely interact with the download list behind it.
        _settingsWindow = new SettingsWindow(_settingsViewModel) { Owner = this };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    // ------------------------------------------------------------ scheduler

    private void OpenSchedulerDialog()
    {
        if (_schedulerWindow is { IsLoaded: true })
        {
            _schedulerWindow.Activate();
            return;
        }

        var schedulerViewModel = new SchedulerViewModel(_settings, _viewModel, _localization);
        _schedulerWindow = new SchedulerWindow(schedulerViewModel) { Owner = this };
        _schedulerWindow.Closed += (_, _) => _schedulerWindow = null;
        _schedulerWindow.Show();
    }

    // ------------------------------------------------------------ video / torrent / grabber / mini

    private void OnAddTorrentClick(object sender, RoutedEventArgs e)
    {
        _torrentWindow = new TorrentWindow(_settings, _localization, (item, start) => EnqueueDownload(item, start)) { Owner = this };
        _torrentWindow.Closed += (_, _) => _torrentWindow = null;
        _torrentWindow.Show();
    }

    private void OnAddVideoClick(object sender, RoutedEventArgs e)
    {
        var suffix = $"video-{DateTime.Now:HHmmss}";
        _videoWindow = new VideoWindow(string.Empty, suffix, _localization, (item, start) => EnqueueDownload(item, start)) { Owner = this };
        _videoWindow.Closed += (_, _) => _videoWindow = null;
        _videoWindow.Show();
    }

    private void OpenGrabberDialog()
    {
        if (_grabberWindow is { IsLoaded: true })
        {
            _grabberWindow.Activate();
            return;
        }

        var startUrl = _settings.Settings.LastGrabberUrl ?? string.Empty;
        _grabberWindow = new GrabberWindow(_settings, _localization, startUrl, items =>
        {
            foreach (var item in items)
            {
                _viewModel.AddDownload(item, start: true);
            }

            _viewModel.ShowToast(
                _localization["Dialogs.Grabber.Title"],
                string.Format(_localization["Messages.BatchAdded"], items.Count),
                "Icon.File.Text",
                "AccentBrush");
        })
        {
            Owner = this
        };
        _grabberWindow.Closed += (_, _) => _grabberWindow = null;
        _grabberWindow.Show();
    }

    private void OnMiniBoxClick(object sender, RoutedEventArgs e)
    {
        if (_miniWindow is { IsLoaded: true })
        {
            _miniWindow.Activate();
            return;
        }

        _miniWindow = new MiniWindow(_viewModel, _localization, url =>
        {
            EnqueueDownload(new DownloadItem { Url = url, FolderPath = _settings.Settings.DownloadFolder }, start: true);
        });
        _miniWindow.Closed += (_, _) => _miniWindow = null;
        _miniWindow.Show();
    }

    // ------------------------------------------------------------ row context menu extras

    private static DownloadItemViewModel? RowFrom(object sender) =>
        (sender as FrameworkElement)?.DataContext as DownloadItemViewModel;

    private static T? FindDescendant<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match && match.Name == name)
            {
                return match;
            }

            if (FindDescendant<T>(child, name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void OnRowPropertiesClick(object sender, RoutedEventArgs e)
    {
        if ((RowFrom(sender) ?? _viewModel.SelectedItem) is { } row)
        {
            OpenProperties(row);
        }
    }

    private void OpenProperties(DownloadItemViewModel row)
    {
        var window = new PropertiesWindow(
            row,
            _localization,
            save: () =>
            {
                _viewModel.RefreshStatsAndCounts();
                _viewModel.SaveNow();
            },
            changeUrl: target => OpenRefreshLink(target))
        {
            Owner = this
        };
        window.Show();
    }

    private void OnRowRefreshLinkClick(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row)
        {
            OpenRefreshLink(row);
        }
    }

    private void OpenRefreshLink(DownloadItemViewModel row)
    {
        var window = new RefreshLinkWindow(
            row,
            _localization,
            applyUrl: url =>
            {
                row.Model.Url = url;
                row.Model.ErrorMessage = null;
                _viewModel.RefreshStatsAndCounts();
                _viewModel.SaveNow();
                if (_viewModel.RetryCommand.CanExecute(row))
                {
                    _viewModel.RetryCommand.Execute(row);
                }
            },
            openSourcePage: () =>
            {
                var target = row.Model.SourceUrl ?? row.Model.Url;
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
            })
        {
            Owner = this
        };
        window.Show();
    }

    private void OnMoveQueueMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menu)
        {
            return;
        }

        menu.Items.Clear();
        foreach (var schedule in _settings.Settings.QueueSchedules)
        {
            if (string.IsNullOrWhiteSpace(schedule.Id))
            {
                continue;
            }

            var item = new ZidimiMenuItem { Header = schedule.Name, Tag = schedule.Id };
            item.Click += OnRowMoveQueueClick;
            menu.Items.Add(item);
        }
    }

    private void OnRowMoveQueueClick(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is not { } row || sender is not FrameworkElement { Tag: string tag } ||
            string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        row.Model.Queue = tag;
        _viewModel.RefreshStatsAndCounts();
        _viewModel.SaveNow();
    }

    private void OnRowMoveCategoryClick(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is not { } row || sender is not FrameworkElement { Tag: string tag } ||
            !Enum.TryParse<DownloadCategory>(tag, out var category))
        {
            return;
        }

        row.Model.Category = category;
        _viewModel.RefreshStatsAndCounts();
        _viewModel.SaveNow();
    }

    private void OnRowRenameClick(object sender, RoutedEventArgs e)
    {
        if ((RowFrom(sender) ?? _viewModel.SelectedItem) is not { } row)
        {
            return;
        }

        var dialog = new InputWindow(
            _localization["Menu.Rename"],
            _localization["Dialogs.Rename.Prompt"],
            row.Model.FileName) { Owner = this };
        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.Value))
        {
            return;
        }

        var name = dialog.Value;
        foreach (var bad in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(bad, '_');
        }

        row.Model.FileName = name;
        _viewModel.RefreshStatsAndCounts();
        _viewModel.SaveNow();
    }

    private void OnRowFileInfoClick(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row)
        {
            OpenFileInfo(row.Model);
        }
    }

    private void OnFileInfoMenuClick(object sender, RoutedEventArgs e)
    {
        if ((_viewModel.SelectedItem ?? _viewModel.Items.FirstOrDefault()) is { } row)
        {
            OpenFileInfo(row.Model);
        }
    }

    private async void OnCheckSha256Click(object sender, RoutedEventArgs e)
    {
        var title = _localization["Menu.CheckSha"];
        if (_viewModel.SelectedItem is not { } row ||
            row.Model.Status != DownloadStatus.Completed ||
            !File.Exists(row.Model.FullFilePath))
        {
            _viewModel.ShowToast(title, _localization["Messages.ShaSelect"], "Icon.Status.Warning", "TextSecondaryBrush");
            return;
        }

        try
        {
            var hash = await SystemAutomationService.ComputeHashAsync(row.Model.FullFilePath, "SHA256");
            Clipboard.SetText(hash);
            _viewModel.ShowToast(title, $"{hash}\n{_localization["Messages.ShaCopied"]}", "Icon.Status.Check", "SuccessBrush");
        }
        catch (Exception exception)
        {
            _viewModel.ShowToast(title, exception.Message, "Icon.Status.Warning", "DangerBrush");
        }
    }

    private void OpenFileInfo(DownloadItem model)
    {
        var window = new FileInfoWindow(
            model,
            _localization,
            enqueue: (item, start) =>
            {
                _viewModel.RefreshStatsAndCounts();
                _viewModel.SaveNow();
            },
            addCategory: () => OpenSettingsDialog())
        {
            Owner = this
        };
        window.Show();
    }

    // ------------------------------------------------------------ delete

    private void OpenDeleteDialog(DownloadItemViewModel item)
    {
        _deleteCandidate = item;
        DeleteFileCheck.IsChecked = false;
        DeleteMessageText.Text = string.Format(
            _localization["Dialogs.Delete.Message"],
            item.FileName);
        DeleteFileCheck.Content = item.Model.TotalBytes > 0
            ? string.Format(_localization["Dialogs.Delete.AlsoDeleteSize"], Format.Bytes(item.Model.TotalBytes))
            : _localization["Dialogs.Delete.AlsoDelete"];
        ShowDialog(DeleteDialog);
    }

    private async void OnDeleteConfirmClick(object sender, RoutedEventArgs e)
    {
        var candidate = _deleteCandidate;
        _deleteCandidate = null;
        CloseDialog(DeleteDialog);

        if (candidate is not null)
        {
            await _viewModel.ConfirmDeleteAsync(candidate, DeleteFileCheck.IsChecked == true)
                .ConfigureAwait(true);
        }
    }

    private void OnDeleteCancelClick(object sender, RoutedEventArgs e) =>
        CloseDialog(DeleteDialog);

    // ------------------------------------------------------------ info

    private void OpenInfoDialog(DownloadItemViewModel item)
    {
        if (_detailWindows.TryGetValue(item.Model.Id, out var existing))
        {
            if (existing.IsVisible)
            {
                if (existing.WindowState == WindowState.Minimized)
                {
                    existing.WindowState = WindowState.Normal;
                }

                existing.RefreshDetails();
                existing.Activate();
                return;
            }

            _detailWindows.Remove(item.Model.Id);
        }

        var details = new DownloadDetailsWindow(
            item,
            _localization,
            target => _viewModel.PauseResumeCommand.Execute(target),
            target => _ = _viewModel.ConfirmDeleteAsync(target, false))
        {
            Owner = this
        };

        _detailWindows[item.Model.Id] = details;
        details.Closed += (_, _) =>
        {
            if (_detailWindows.TryGetValue(item.Model.Id, out var current) && ReferenceEquals(current, details))
            {
                _detailWindows.Remove(item.Model.Id);
            }
        };
        details.Show();
    }

    // ------------------------------------------------------------ about & extensions

    private void OpenAboutDialog() => ShowDialog(AboutDialog);

    private void OnAboutCloseClick(object sender, RoutedEventArgs e) =>
        CloseDialog(AboutDialog);

    private void OnExtensionsCloseClick(object sender, RoutedEventArgs e) =>
        CloseDialog(ExtensionsDialog);

    private void OnExtensionsRegisterClick(object sender, RoutedEventArgs e)
    {
        var (ok, detail) = NativeHostRegistry.Install();
        ExtensionsStatusText.Text = ok
            ? _localization.Get("Dialogs.Settings.Browser.RegisterNativeHostSuccess", detail)
            : _localization.Get("Dialogs.Settings.Browser.RegisterNativeHostError", detail);
    }

    private void OnExtensionsOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "extension"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "extension"))
            };
            var folder = candidates.FirstOrDefault(Directory.Exists) ?? baseDir;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch
        {
            // Explorer is optional; ignore launch failures.
        }
    }

    // ------------------------------------------------------------ clipboard monitor

    private DateTime _lastClipboardCheckUtc = DateTime.MinValue;

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        if (!_settings.Settings.MonitorClipboard)
        {
            return;
        }

        if ((DateTime.UtcNow - _lastClipboardCheckUtc).TotalSeconds < 1.5)
        {
            return;
        }

        _lastClipboardCheckUtc = DateTime.UtcNow;

        try
        {
            if (!Clipboard.ContainsText())
            {
                return;
            }

            var text = Clipboard.GetText().Trim();

            if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                OpenAddDialog(text);
            }
        }
        catch (Exception)
        {
            // Clipboard access can fail transiently; never break activation.
        }
    }

    // ------------------------------------------------------------ localization & exit

    private void OnLanguageChanged(object? sender, Core.Localization.LanguageInfo language)
    {
        AboutVersionText.Text = $"{_localization["Dialogs.About.Version"]} {VersionText()}";
        AboutLicenseText.Text =
            $"{_localization["Dialogs.About.License"]}   ·   {_localization["Dialogs.About.BuiltWith"]}";
    }

    public void PersistOnExit()
    {
        _trayService.Dispose();
        _settings.Settings.DownloadListColumns = CaptureDownloadColumns();
        _settings.SaveAsync().GetAwaiter().GetResult();
        // Park active operations first so segment positions settle, then flush once.
        _engine.ShutdownAsync().GetAwaiter().GetResult();
        _viewModel.SaveNowBlocking();
    }

    // ------------------------------------------------------------ download list columns

    private IEnumerable<DataGridColumn> DownloadColumns =>
        ItemsList.Columns.Cast<DataGridColumn>();

    private static string ColumnKey(DataGridColumn column) =>
        column.SortMemberPath ?? string.Empty;

    private DataGridColumn? GetDownloadColumn(string key) =>
        DownloadColumns.FirstOrDefault(column =>
            string.Equals(ColumnKey(column), key, StringComparison.OrdinalIgnoreCase));

    private void InitDownloadColumns()
    {
        _headerMenu = FindResource("DownloadHeaderMenu") as ContextMenu;
        if (_headerMenu is not null)
        {
            _headerMenu.Opened += OnDownloadHeaderMenuOpened;
        }

        ItemsList.Sorting += OnDownloadGridSorting;
        ItemsList.ColumnReordered += OnDownloadColumnReordered;

        RestoreDownloadColumns();

        var widthDescriptor = DependencyPropertyDescriptor.FromProperty(
            DataGridColumn.WidthProperty,
            typeof(DataGridColumn));
        foreach (var column in DownloadColumns)
        {
            widthDescriptor?.AddValueChanged(column, OnDownloadColumnWidthChanged);
        }

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateSortIndicators();
    }

    private void RestoreDownloadColumns()
    {
        _restoringColumns = true;
        try
        {
            var saved = _settings.Settings.DownloadListColumns;
            if (saved is not { Count: > 0 })
            {
                return;
            }

            var map = new Dictionary<string, ColumnLayout>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in saved)
            {
                if (!string.IsNullOrWhiteSpace(item.Key))
                {
                    map[item.Key] = item;
                }
            }

            foreach (var column in DownloadColumns)
            {
                var key = ColumnKey(column);
                if (!map.TryGetValue(key, out var state))
                {
                    continue;
                }

                if (state.Width > 0 && !double.IsNaN(state.Width) && !double.IsInfinity(state.Width))
                {
                    var min = column.MinWidth > 0 ? column.MinWidth : 44;
                    column.Width = new DataGridLength(
                        Math.Clamp(state.Width, min, 1600),
                        DataGridLengthUnitType.Pixel);
                }

                if (!string.Equals(key, "Name", StringComparison.OrdinalIgnoreCase))
                {
                    column.Visibility = state.Visible ? Visibility.Visible : Visibility.Collapsed;
                }
            }

            var ordered = DownloadColumns
                .Select((column, index) => (
                    column,
                    index,
                    savedIndex: map.TryGetValue(ColumnKey(column), out var state)
                        ? state.DisplayIndex
                        : index))
                .OrderBy(entry => entry.savedIndex)
                .ThenBy(entry => entry.index)
                .Select(entry => entry.column)
                .ToList();

            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].DisplayIndex = i;
            }
        }
        finally
        {
            _restoringColumns = false;
        }
    }

    private List<ColumnLayout> CaptureDownloadColumns() =>
        DownloadColumns.Select(column =>
        {
            var key = ColumnKey(column);
            var width = column.Width.IsAbsolute
                ? column.Width.Value
                : column.ActualWidth;
            if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
            {
                width = column.Width.DisplayValue > 0
                    ? column.Width.DisplayValue
                    : column.MinWidth;
            }

            var min = column.MinWidth > 0 ? column.MinWidth : 44;
            return new ColumnLayout
            {
                Key = key,
                Width = Math.Clamp(width, min, 1600),
                DisplayIndex = column.DisplayIndex,
                Visible = column.Visibility == Visibility.Visible
            };
        }).ToList();

    private void PersistDownloadColumns()
    {
        if (_restoringColumns)
        {
            return;
        }

        _settings.Settings.DownloadListColumns = CaptureDownloadColumns();
        _ = _settings.SaveAsync();
    }

    private void ScheduleColumnSave()
    {
        if (_restoringColumns)
        {
            return;
        }

        _columnSaveTimer.Stop();
        _columnSaveTimer.Start();
    }

    private void OnDownloadColumnWidthChanged(object? sender, EventArgs e) => ScheduleColumnSave();

    private void OnDownloadColumnReordered(object? sender, DataGridColumnEventArgs e) =>
        ScheduleColumnSave();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.SortField) or nameof(MainViewModel.SortAscending))
        {
            UpdateSortIndicators();
        }
    }

    private void OnDownloadGridSorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        if (!ColumnSortFields.TryGetValue(ColumnKey(e.Column), out var field))
        {
            return;
        }

        if (_viewModel.SortField == field)
        {
            _viewModel.SortAscending = !_viewModel.SortAscending;
        }
        else
        {
            _viewModel.SortField = field;
            _viewModel.SortAscending = true;
        }

        UpdateSortIndicators();
    }

    private void UpdateSortIndicators()
    {
        foreach (var column in DownloadColumns)
        {
            var active = ColumnSortFields.TryGetValue(ColumnKey(column), out var field) &&
                         field == _viewModel.SortField;
            column.SortDirection = active
                ? _viewModel.SortAscending
                    ? ListSortDirection.Ascending
                    : ListSortDirection.Descending
                : null;
        }
    }

    private void OnDownloadColumnHeaderDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null)
        {
            return;
        }

        var position = e.GetPosition(header);
        if (header.ActualWidth - position.X > 10)
        {
            return;
        }

        AutoFitDownloadColumn(header.Column);
        e.Handled = true;
    }

    private void AutoFitDownloadColumn(DataGridColumn column)
    {
        var min = column.MinWidth > 0 ? column.MinWidth : 44;
        column.Width = DataGridLength.Auto;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (column.ActualWidth > 420)
            {
                column.Width = new DataGridLength(420, DataGridLengthUnitType.Pixel);
            }
            else if (column.ActualWidth < min)
            {
                column.Width = new DataGridLength(min, DataGridLengthUnitType.Pixel);
            }

            PersistDownloadColumns();
        }));
    }

    private void OnColumnsMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
        {
            PopulateColumnsMenu(item.Items);
        }
    }

    private void OnDownloadHeaderMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu)
        {
            PopulateColumnsMenu(menu.Items);
        }
    }

    private void PopulateColumnsMenu(ItemCollection items)
    {
        items.Clear();

        foreach (var column in DownloadColumns.OrderBy(c => c.DisplayIndex))
        {
            var key = ColumnKey(column);
            var menuItem = new ZidimiMenuItem
            {
                Header = _localization["Columns." + key],
                IsCheckable = true,
                IsChecked = column.Visibility == Visibility.Visible,
                IsEnabled = !string.Equals(key, "Name", StringComparison.OrdinalIgnoreCase),
                Tag = column
            };
            menuItem.Click += OnToggleColumnVisibilityClick;
            items.Add(menuItem);
        }

        items.Add(new ZidimiMenuSeparator());
        var reset = new ZidimiMenuItem { Header = _localization["Columns.Reset"] };
        reset.Click += OnResetColumnsClick;
        items.Add(reset);
    }

    private void OnToggleColumnVisibilityClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: DataGridColumn column })
        {
            return;
        }

        if (string.Equals(ColumnKey(column), "Name", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        column.Visibility = column.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
        PersistDownloadColumns();
    }

    private void OnResetColumnsClick(object sender, RoutedEventArgs e) => ResetDownloadColumns();

    private void ResetDownloadColumns()
    {
        _restoringColumns = true;
        try
        {
            foreach (var (key, width, minWidth) in DefaultDownloadColumns)
            {
                var column = GetDownloadColumn(key);
                if (column is null)
                {
                    continue;
                }

                column.Visibility = Visibility.Visible;
                column.SortDirection = null;
                column.MinWidth = minWidth;
                column.Width = string.Equals(key, "Name", StringComparison.OrdinalIgnoreCase)
                    ? new DataGridLength(1, DataGridLengthUnitType.Star)
                    : new DataGridLength(width, DataGridLengthUnitType.Pixel);
            }

            var ordered = DownloadColumns
                .OrderBy(column => Array.FindIndex(
                    DefaultDownloadColumns,
                    entry => string.Equals(entry.Key, ColumnKey(column), StringComparison.OrdinalIgnoreCase)))
                .ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].DisplayIndex = i;
            }
        }
        finally
        {
            _restoringColumns = false;
        }

        _viewModel.SortField = SortField.AddedTime;
        _viewModel.SortAscending = false;
        UpdateSortIndicators();
        PersistDownloadColumns();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_forceExit && _settings.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            _trayService.ShowBalloon("Zidimi Download Manager", _localization["Messages.RunningInBackground"], Zidimi.UI.Wpf.Controls.NotifyIcon.BalloonTipIcon.Info, 2500);
            return;
        }

        if (!_forceExit && _settings.Settings.ConfirmExitWhenDownloading)
        {
            var hasActive = _viewModel.Items.Any(i => i.Model.Status == DownloadStatus.Downloading);
            if (hasActive)
            {
                var result = MessageBox.Show(
                    "Có tải xuống đang chạy. Bạn có chắc chắn muốn thoát ứng dụng không?",
                    "Zidimi Download Manager",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
        }

        _forceExit = true;
        _trayService.Dispose();
        base.OnClosing(e);
    }

    public void ForceExit()
    {
        _forceExit = true;
        _trayService.Dispose();
        Close();
    }

    // ------------------------------------------------------------ diagnostics

    /// <summary>
    /// Headless visual QA helper: optionally opens a dialog, renders the window to a
    /// PNG, and shuts the application down. Enabled via ZDM_SCREENSHOT environment
    /// variable (path); ZDM_DIALOG selects which dialog to show (add/settings/about/
    /// extensions/info). Used by automated builds; harmless in normal usage.
    /// </summary>
    public async Task CaptureDebugScreenshotAsync(string path, string? dialog)
    {
        ContextMenu? debugMenu = null;
        var sampleItem = _viewModel.Items.FirstOrDefault(i => i.Model.Status == DownloadStatus.Completed && i.Model.TotalBytes > 0)
            ?? _viewModel.Items.FirstOrDefault();
        await Task.Delay(1500).ConfigureAwait(true);

        switch (dialog?.ToLowerInvariant())
        {
            case "add":
                OpenAddDialog(null);
                break;
            case "batch":
                OpenBatchDialog();
                break;
            case "batch-pattern":
                OpenPatternDialog();
                _patternDownload.PatternUrl = "http://example.com/files/file-(*).zip";
                break;
            case "settings":
                OpenSettingsDialog();
                break;
            case "settings-downloads":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Downloads;
                break;
            case "settings-filetypes":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.FileTypes;
                break;
            case "settings-locations":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.SaveLocations;
                break;
            case "settings-connection":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Connection;
                break;
            case "settings-proxy":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Proxy;
                break;
            case "settings-bandwidth":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Connection;
                break;
            case "settings-logins":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.SiteLogins;
                break;
            case "settings-notifications":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Notifications;
                break;
            case "settings-appearance":
                OpenSettingsDialog();
                _settingsViewModel!.SelectedCategory = SettingsCategory.Advanced;
                break;
            case "scheduler":
                OpenSchedulerDialog();
                break;
            case "grabber":
                OpenGrabberDialog();
                break;
            case "torrent":
                OnAddTorrentClick(this, new RoutedEventArgs());
                if (_torrentWindow is not null &&
                    Environment.GetEnvironmentVariable("ZDM_TORRENT_SOURCE") is { Length: > 0 } torrentSource)
                {
                    _torrentWindow.SetSource(torrentSource);
                }

                break;
            case "video":
                OnAddVideoClick(this, new RoutedEventArgs());
                break;
            case "mini":
                OnMiniBoxClick(this, new RoutedEventArgs());
                break;
            case "about":
                OpenAboutDialog();
                break;
            case "extensions":
                ShowDialog(ExtensionsDialog);
                break;
            case "info":
                if (sampleItem is not null)
                {
                    OpenInfoDialog(sampleItem);
                }

                break;
            case "refreshlink":
                if (sampleItem is not null)
                {
                    OpenRefreshLink(sampleItem);
                }

                break;
            case "properties":
                if (sampleItem is not null)
                {
                    OpenProperties(sampleItem);
                }

                break;
            case "fileinfo":
                if (sampleItem is not null)
                {
                    OpenFileInfo(sampleItem.Model);
                }

                break;
            case "input":
                new InputWindow(
                    _localization["Menu.Rename"],
                    _localization["Dialogs.Rename.Prompt"],
                    sampleItem?.Model.FileName ?? "file.zip") { Owner = this }.Show();
                break;
            case "contextmenu":
                ItemsList.UpdateLayout();
                if (ItemsList.ItemContainerGenerator.ContainerFromIndex(0) is DataGridRow row &&
                    row.ContextMenu is { } rowMenu)
                {
                    rowMenu.PlacementTarget = row;
                    rowMenu.IsOpen = true;
                    debugMenu = rowMenu;
                }

                break;
        }

        await Task.Delay(dialog is null ? 400 : 1000).ConfigureAwait(true);

        // Settings* and info hooks capture their standalone window instead of
        // the main one (both are separate OS windows).
        var targetWindow = (Window)this;
        if (dialog is not null && dialog.StartsWith("settings", StringComparison.OrdinalIgnoreCase) &&
            _settingsWindow is { IsLoaded: true })
        {
            targetWindow = _settingsWindow;
        }
        else if (dialog == "info" &&
                 _detailWindows.Values.FirstOrDefault(w => w.IsLoaded) is { } detailsWindow)
        {
            targetWindow = detailsWindow;
        }
        else if (dialog == "scheduler" && _schedulerWindow is { IsLoaded: true })
        {
            targetWindow = _schedulerWindow;
        }
        else if (dialog == "grabber" && _grabberWindow is { IsLoaded: true })
        {
            targetWindow = _grabberWindow;
        }
        else if (dialog == "torrent" && _torrentWindow is { IsLoaded: true })
        {
            targetWindow = _torrentWindow;
        }
        else if (dialog == "video" && _videoWindow is { IsLoaded: true })
        {
            targetWindow = _videoWindow;
        }
        else if (dialog == "mini" && _miniWindow is { IsLoaded: true })
        {
            targetWindow = _miniWindow;
        }
        else if (dialog == "refreshlink" &&
                 Application.Current.Windows.OfType<RefreshLinkWindow>().FirstOrDefault(w => w.IsLoaded) is { } refreshWindow)
        {
            targetWindow = refreshWindow;
        }
        else if (dialog == "properties" &&
                 Application.Current.Windows.OfType<PropertiesWindow>().FirstOrDefault(w => w.IsLoaded) is { } propertiesWindow)
        {
            targetWindow = propertiesWindow;
        }
        else if (dialog == "fileinfo" &&
                 Application.Current.Windows.OfType<FileInfoWindow>().FirstOrDefault(w => w.IsLoaded) is { } fileInfoWindow)
        {
            targetWindow = fileInfoWindow;
        }
        else if (dialog == "input" &&
                 Application.Current.Windows.OfType<InputWindow>().FirstOrDefault(w => w.IsLoaded) is { } inputWindow)
        {
            targetWindow = inputWindow;
        }

        FrameworkElement renderTarget = debugMenu is not null ? debugMenu : targetWindow;
        var width = (int)Math.Ceiling(renderTarget.ActualWidth);
        var height = (int)Math.Ceiling(renderTarget.ActualHeight);

        var bitmap = new RenderTargetBitmap(
            width,
            height,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(renderTarget);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        await using var stream = File.Create(path);
        encoder.Save(stream);

        await Application.Current.Dispatcher.BeginInvoke(() => Application.Current.Shutdown());
    }
}
