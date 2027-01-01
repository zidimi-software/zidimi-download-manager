using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Data;
using System.Windows.Threading;
using Zidimi.Core.Commands;
using Zidimi.Core.Localization;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using LanguageInfo = Zidimi.Core.Localization.LanguageInfo;
using ThemeMode = Zidimi.DownloadManager.Models.ThemeMode;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromMilliseconds(1200);

    private readonly DownloadEngine _engine;
    private readonly SettingsService _settings;
    private readonly Localization.LocalizationManager _loc;
    private readonly ThemeManager _themes;
    private readonly DownloadStore _store;
    private readonly Dispatcher _dispatcher;
    private readonly Dictionary<Guid, DownloadItemViewModel> _byId = [];
    private readonly DispatcherTimer _saveTimer;
    private ListCollectionView? _view;
    private FilterNodeViewModel? _selectedNode;
    private DownloadItemViewModel? _selectedItem;
    private DetailTab _selectedDetailTab = DetailTab.General;
    private FilterNodeViewModel? _allNode;
    private SortField _sortField = SortField.AddedTime;
    private bool _sortAscending;
    private bool _loaded;

    public MainViewModel(
        DownloadEngine engine,
        SettingsService settings,
        Localization.LocalizationManager loc,
        ThemeManager themes,
        DownloadStore store)
    {
        _engine = engine;
        _settings = settings;
        _loc = loc;
        _themes = themes;
        _store = store;
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        Items = [];
        Items.CollectionChanged += OnItemsCollectionChanged;

        _saveTimer = new DispatcherTimer(SaveDebounce, DispatcherPriority.Background, (_, _) => SaveNow(), _dispatcher)
        {
            IsEnabled = false
        };

        StatusNode = new FilterNodeViewModel("Status.Root", "Sidebar.Status", "Icon.Action.Download", _ => true);
        CategoryNode = new FilterNodeViewModel("Category.Root", "Sidebar.Category", "Icon.Navigation.Dashboard.Outline", _ => true);

        BuildFilterTree();
        BuildSortOptions();

        _loc.LanguageChanged += OnLanguageChanged;
        _engine.ItemCompleted += OnEngineItemCompleted;
        _engine.ItemFailed += OnEngineItemFailed;
        _engine.AllCompleted += OnEngineAllCompleted;

        AddNewCommand = new RelayCommand(() => AddRequested?.Invoke(this, null));
        AddBatchCommand = new RelayCommand(() => BatchRequested?.Invoke(this, EventArgs.Empty));
        OpenScanCommand = new RelayCommand(() => ScanRequested?.Invoke(this, EventArgs.Empty));
        PasteFromClipboardCommand = new RelayCommand(PasteFromClipboard);
        StartQueueCommand = new RelayCommand(RunQueue);
        StopQueueCommand = new RelayCommand(StopQueue);
        OpenSchedulerCommand = new RelayCommand(() => SchedulerRequested?.Invoke(this, EventArgs.Empty));
        OpenPatternCommand = new RelayCommand(() => PatternRequested?.Invoke(this, EventArgs.Empty));
        SetThemeCommand = new RelayCommand<string>(SetTheme);
        SetLanguageCommand = new RelayCommand<string>(SetLanguage);
        PauseResumeSelectedCommand = new RelayCommand(
            () => { if (SelectedItem is not null) PauseResume(SelectedItem); },
            () => SelectedItem?.CanPauseOrResume == true);
        OpenSettingsCommand = new RelayCommand(() => SettingsRequested?.Invoke(this, EventArgs.Empty));
        OpenAboutCommand = new RelayCommand(() => AboutRequested?.Invoke(this, EventArgs.Empty));
        OpenExtensionsCommand = new RelayCommand(() => ExtensionsRequested?.Invoke(this, EventArgs.Empty));
        ToggleSortDirectionCommand = new RelayCommand(ToggleSortDirection);

        PauseAllCommand = new RelayCommand(() => _engine.PauseAll());
        ResumeAllCommand = new RelayCommand(() => _engine.ResumeAll());
        ToggleSpeedLimitCommand = new RelayCommand(ToggleSpeedLimit);
        DeleteCompletedCommand = new RelayCommand(async () => await DeleteCompletedAsync());

        PauseResumeCommand = new RelayCommand<DownloadItemViewModel>(PauseResume);
        PauseItemCommand = new RelayCommand<DownloadItemViewModel>(Pause);
        ResumeItemCommand = new RelayCommand<DownloadItemViewModel>(Resume);
        RetryCommand = new RelayCommand<DownloadItemViewModel>(Retry);
        CopyLinkCommand = new RelayCommand<DownloadItemViewModel>(CopyLink);
        OpenFileCommand = new RelayCommand<DownloadItemViewModel>(OpenFile);
        OpenFolderCommand = new RelayCommand<DownloadItemViewModel>(OpenFolder);
        DeleteCommand = new RelayCommand<DownloadItemViewModel>(item =>
            DeleteRequested?.Invoke(this, item));
        InfoCommand = new RelayCommand<DownloadItemViewModel>(item =>
            InfoRequested?.Invoke(this, item));
        SelectNodeCommand = new RelayCommand<FilterNodeViewModel>(SelectNode);
        PauseSelectedCommand = new RelayCommand(() => { if (SelectedItem is not null) PauseResume(SelectedItem); }, () => CanPauseSelected);
        ResumeSelectedCommand = new RelayCommand(() => { if (SelectedItem is not null) PauseResume(SelectedItem); }, () => CanResumeSelected);
        DeleteSelectedCommand = new RelayCommand(() => { if (SelectedItem is not null) DeleteRequested?.Invoke(this, SelectedItem); }, () => SelectedItem is not null);
        OpenDetailsCommand = new RelayCommand(() => { if (SelectedItem is not null) InfoRequested?.Invoke(this, SelectedItem); }, () => SelectedItem is not null);
        FocusSearchCommand = new RelayCommand(() => FocusSearchRequested?.Invoke(this, EventArgs.Empty));
    }

    // ------------------------------------------------------------ collections

    public ObservableCollection<DownloadItemViewModel> Items { get; }

    public FilterNodeViewModel StatusNode { get; }

    public FilterNodeViewModel CategoryNode { get; }

    public ObservableCollection<FilterNodeViewModel> TreeRoots { get; } = [];

    /// <summary>Flattened tree shown in the sidebar (collapsed children are omitted).</summary>
    public ObservableCollection<FilterNodeViewModel> VisibleTree { get; } = [];

    public event EventHandler<DownloadItemViewModel?>? DeleteRequested;

    public event EventHandler<DownloadItemViewModel?>? InfoRequested;

    public event EventHandler<string?>? AddRequested;

    public event EventHandler? BatchRequested;

    /// <summary>Raised when the user asks to scan a web page for downloadable files.</summary>
    public event EventHandler? ScanRequested;

    /// <summary>Raised on the UI thread when a download finishes (for the "Tải xong" window).</summary>
    public event EventHandler<DownloadItem>? ItemCompleted;

    private BatchDownloadViewModel? _batch;

    /// <summary>Batch-add view model; assigned by the window during construction.</summary>
    public BatchDownloadViewModel? Batch
    {
        get => _batch;
        set => SetProperty(ref _batch, value);
    }

    public event EventHandler? SettingsRequested;

    public event EventHandler? AboutRequested;

    public event EventHandler? ExtensionsRequested;

    public event EventHandler? SchedulerRequested;

    public event EventHandler? PatternRequested;

    // ------------------------------------------------------------ filter/sort

    public FilterNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                foreach (var node in TreeRoots.SelectMany(root => root.SelfAndDescendants()))
                {
                    node.IsSelected = ReferenceEquals(node, value);
                }

                RefreshView();
            }
        }
    }

    public DownloadItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value))
            {
                OnPropertyChanged(nameof(HasSelectedItem));
                OnPropertyChanged(nameof(CanPauseSelected));
                OnPropertyChanged(nameof(CanResumeSelected));
                PauseSelectedCommand.RaiseCanExecuteChanged();
                ResumeSelectedCommand.RaiseCanExecuteChanged();
                DeleteSelectedCommand.RaiseCanExecuteChanged();
                OpenDetailsCommand.RaiseCanExecuteChanged();
                PauseResumeSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedItem => SelectedItem is not null;

    public bool CanPauseSelected => SelectedItem?.CanPause == true;

    public bool CanResumeSelected => SelectedItem?.CanResume == true;

    public DetailTab SelectedDetailTab
    {
        get => _selectedDetailTab;
        set
        {
            if (SetProperty(ref _selectedDetailTab, value))
            {
                OnPropertyChanged(nameof(IsGeneralTab));
                OnPropertyChanged(nameof(IsProgressTab));
                OnPropertyChanged(nameof(IsFilesTab));
                OnPropertyChanged(nameof(IsLogTab));
            }
        }
    }

    public bool IsGeneralTab => SelectedDetailTab == DetailTab.General;

    public bool IsProgressTab => SelectedDetailTab == DetailTab.Progress;

    public bool IsFilesTab => SelectedDetailTab == DetailTab.Files;

    public bool IsLogTab => SelectedDetailTab == DetailTab.Log;

    public RelayCommand<FilterNodeViewModel> SelectNodeCommand { get; }

    public RelayCommand PauseSelectedCommand { get; }

    public RelayCommand ResumeSelectedCommand { get; }

    public RelayCommand DeleteSelectedCommand { get; }

    public RelayCommand OpenDetailsCommand { get; }

    public RelayCommand FocusSearchCommand { get; }

    public event EventHandler? FocusSearchRequested;

    private void SelectNode(FilterNodeViewModel? node)
    {
        if (node is null)
        {
            return;
        }

        if (node.HasChildren)
        {
            node.IsExpanded = !node.IsExpanded;
            RebuildVisibleTree();
            return;
        }

        SelectedNode = node;
    }

    private void RebuildVisibleTree()
    {
        VisibleTree.Clear();

        foreach (var root in TreeRoots)
        {
            VisibleTree.Add(root);

            if (root.IsExpanded)
            {
                foreach (var child in root.Children)
                {
                    VisibleTree.Add(child);
                }
            }
        }
    }

    public RelayCommand AddNewCommand { get; }

    public RelayCommand OpenSettingsCommand { get; }

    public RelayCommand OpenAboutCommand { get; }

    public RelayCommand OpenExtensionsCommand { get; }

    public RelayCommand ToggleSortDirectionCommand { get; }

    public RelayCommand PauseAllCommand { get; }

    public RelayCommand ResumeAllCommand { get; }

    public RelayCommand ToggleSpeedLimitCommand { get; }

    public RelayCommand<DownloadItemViewModel> PauseResumeCommand { get; }

    public RelayCommand<DownloadItemViewModel> PauseItemCommand { get; }

    public RelayCommand<DownloadItemViewModel> ResumeItemCommand { get; }

    public RelayCommand<DownloadItemViewModel> RetryCommand { get; }

    public RelayCommand<DownloadItemViewModel> CopyLinkCommand { get; }

    public RelayCommand<DownloadItemViewModel> OpenFileCommand { get; }

    public RelayCommand<DownloadItemViewModel> OpenFolderCommand { get; }

    public RelayCommand<DownloadItemViewModel> DeleteCommand { get; }

    public RelayCommand<DownloadItemViewModel> InfoCommand { get; }

    public RelayCommand AddBatchCommand { get; }

    public RelayCommand OpenScanCommand { get; }

    public RelayCommand PasteFromClipboardCommand { get; }

    public RelayCommand StartQueueCommand { get; }

    public RelayCommand StopQueueCommand { get; }

    public RelayCommand OpenSchedulerCommand { get; }

    public RelayCommand OpenPatternCommand { get; }

    public RelayCommand<string> SetThemeCommand { get; }

    public RelayCommand<string> SetLanguageCommand { get; }

    public RelayCommand PauseResumeSelectedCommand { get; }

    public RelayCommand DeleteCompletedCommand { get; }

    public IReadOnlyList<SortOption> SortOptions { get; private set; } = [];

    public SortOption? SelectedSort
    {
        get => SortOptions.FirstOrDefault(option => option.Field == _sortField);
        set
        {
            if (value is not null && value.Field != _sortField)
            {
                SortField = value.Field;
            }
        }
    }

    public sealed class SortOption : ObservableObject
    {
        public SortOption(SortField field, string labelKey)
        {
            Field = field;
            LabelKey = labelKey;
        }

        public SortField Field { get; }

        public string LabelKey { get; }

        private string _label = string.Empty;

        public string Label
        {
            get => _label;
            set => SetProperty(ref _label, value);
        }

        public void RefreshLabel(Localization.LocalizationManager loc) => Label = loc[LabelKey];
    }

    public SortField SortField
    {
        get => _sortField;
        set
        {
            if (SetProperty(ref _sortField, value))
            {
                _settings.Settings.SortField = value;
                RefreshView();
                ScheduleSave();
            }
        }
    }

    public bool SortAscending
    {
        get => _sortAscending;
        set
        {
            if (SetProperty(ref _sortAscending, value))
            {
                _settings.Settings.SortAscending = value;
                RefreshView();
                ScheduleSave();
                OnPropertyChanged(nameof(SortDirectionIconKey));
            }
        }
    }

    public string SortDirectionIconKey => _sortAscending ? "Icon.Action.SortAsc" : "Icon.Action.SortDesc";

    private void NormalizeQueues()
    {
        var schedules = _settings.Settings.QueueSchedules;
        if (schedules.Count == 0)
        {
            schedules.AddRange(QueueSchedule.CreateDefaults(_loc["Sidebar.NightQueue"], _loc["Sidebar.MainQueue"]));
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var schedule in schedules)
        {
            if (string.IsNullOrWhiteSpace(schedule.Id))
            {
                schedule.Id = schedule.Queue == DownloadQueue.Night ? "night" : "main";
            }

            var id = schedule.Id;
            var suffix = 2;
            while (!seen.Add(id))
            {
                id = $"{schedule.Id}-{suffix++}";
            }

            schedule.Id = id;
        }

        LocalizeDefaultQueueNames();
    }

    /// <summary>Keeps the built-in queue names in the current UI language without touching custom names.</summary>
    private bool LocalizeDefaultQueueNames()
    {
        var nightName = _loc["Sidebar.NightQueue"];
        var mainName = _loc["Sidebar.MainQueue"];
        var changed = false;

        foreach (var schedule in _settings.Settings.QueueSchedules)
        {
            var isNight = schedule.Id.Equals("night", StringComparison.OrdinalIgnoreCase);
            var isMain = schedule.Id.Equals("main", StringComparison.OrdinalIgnoreCase);

            if (!isNight && !isMain)
            {
                continue;
            }

            var localized = isNight ? nightName : mainName;
            var isDefaultName = string.IsNullOrWhiteSpace(schedule.Name) ||
                                schedule.Name.Equals("Hàng đợi ban đêm", StringComparison.OrdinalIgnoreCase) ||
                                schedule.Name.Equals("Hàng đợi chính", StringComparison.OrdinalIgnoreCase) ||
                                schedule.Name.Equals("Night queue", StringComparison.OrdinalIgnoreCase) ||
                                schedule.Name.Equals("Main queue", StringComparison.OrdinalIgnoreCase);

            if (isDefaultName && !schedule.Name.Equals(localized, StringComparison.Ordinal))
            {
                schedule.Name = localized;
                changed = true;
            }
        }

        return changed;
    }

    private void BuildFilterTree()
    {
        NormalizeQueues();
        bool Visible(DownloadItemViewModel item) => item.Model.Status != DownloadStatus.Deleted;

        _allNode = new FilterNodeViewModel("Filter.All", "Sidebar.AllDownloads", "Icon.Content.ClipboardList.Outline", Visible);
        _allNode.AddChild(new FilterNodeViewModel("Filter.Archives", "Sidebar.ArchivesShort", "Icon.Content.Archive.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Archives, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Documents", "Sidebar.Documents", "Icon.File.Text.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Documents, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Images", "Sidebar.Images", "Icon.File.Image.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Images, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Music", "Sidebar.Music", "Icon.Media.Music.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Music, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Others", "Sidebar.Others", "Icon.Action.File.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Others, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Programs", "Sidebar.Programs", "Icon.Hardware.Cpu.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Programs, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Video", "Sidebar.Video", "Icon.File.Video.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Video, 1));
        _allNode.AddChild(new FilterNodeViewModel("Filter.Torrent", "Sidebar.Torrent", "Icon.Cloud.Download.Outline",
            item => Visible(item) && item.Model.Category == DownloadCategory.Torrent, 1));

        TreeRoots.Add(_allNode);
        TreeRoots.Add(new FilterNodeViewModel("Filter.Undone", "Sidebar.Undone", "Icon.Downloads.Arrow.Outline",
            item => item.Model.Status is DownloadStatus.Queued or DownloadStatus.Downloading or DownloadStatus.Paused or DownloadStatus.Failed));
        TreeRoots.Add(new FilterNodeViewModel("Filter.Done", "Sidebar.Done", "Icon.Status.CheckCircle.Outline",
            item => item.Model.Status == DownloadStatus.Completed));
        AddQueueNodes();

        RebuildVisibleTree();
    }

    private readonly List<FilterNodeViewModel> _queueNodes = [];

    private void AddQueueNodes()
    {
        foreach (var schedule in _settings.Settings.QueueSchedules)
        {
            if (string.IsNullOrWhiteSpace(schedule.Id))
            {
                continue;
            }

            var id = schedule.Id;
            var isNight = id == "night" || schedule.Name.Contains("đêm", StringComparison.OrdinalIgnoreCase) ||
                          schedule.Name.Contains("night", StringComparison.OrdinalIgnoreCase);
            var node = new FilterNodeViewModel(
                $"Filter.Queue.{id}",
                isNight ? "Sidebar.NightQueue" : "Sidebar.MainQueue",
                isNight ? "Icon.Action.Clock.Outline" : "Icon.Content.Layers.Outline",
                item => item.Model.Status != DownloadStatus.Deleted && item.Model.Queue == id,
                fixedLabel: schedule.Name);
            _queueNodes.Add(node);
            TreeRoots.Add(node);
        }
    }

    /// <summary>Rebuilds the queue sidebar nodes after queues are renamed, added or removed.</summary>
    public void RebuildQueuesFromSettings()
    {
        var selectedKey = SelectedNode?.Key;
        foreach (var node in _queueNodes)
        {
            TreeRoots.Remove(node);
        }

        _queueNodes.Clear();
        AddQueueNodes();
        RebuildVisibleTree();
        RefreshAllTexts();
        RecomputeCounts();
        RefreshView();

        if (selectedKey is not null)
        {
            var match = TreeRoots.FirstOrDefault(node => node.Key == selectedKey);
            if (match is not null && SelectedNode is not null && match != SelectedNode && !match.HasChildren)
            {
                SelectedNode = match;
            }
        }
    }

    private void BuildSortOptions()
    {
        SortOptions =
        [
            new SortOption(SortField.Name, "Toolbar.Sort.Name"),
            new SortOption(SortField.Size, "Toolbar.Sort.Size"),
            new SortOption(SortField.AddedTime, "Toolbar.Sort.Time"),
            new SortOption(SortField.Status, "Toolbar.Sort.Status"),
            new SortOption(SortField.Speed, "Toolbar.Sort.Speed"),
            new SortOption(SortField.Progress, "Toolbar.Sort.Progress")
        ];

        foreach (var option in SortOptions)
        {
            option.RefreshLabel(_loc);
        }

        OnPropertyChanged(nameof(SortOptions));
        OnPropertyChanged(nameof(SelectedSort));
    }

    private void ToggleSortDirection() => SortAscending = !SortAscending;

    // ------------------------------------------------------------ lifecycle

    public async Task InitializeAsync()
    {
        var settings = _settings.Settings;

        _sortField = settings.SortField;
        _sortAscending = settings.SortAscending;

        SelectedNode = _allNode ?? TreeRoots[0];
        OnPropertyChanged(nameof(SortField));
        OnPropertyChanged(nameof(SortAscending));
        OnPropertyChanged(nameof(SortDirectionIconKey));

        var items = await _store.LoadAsync().ConfigureAwait(true);

        foreach (var model in items)
        {
            if (model.Status is DownloadStatus.Downloading or DownloadStatus.Queued)
            {
                model.Status = DownloadStatus.Queued;
            }

            AddItemInternal(model, startEngine: false);
        }

        _engine.SetMaxConcurrent(settings.MaxConcurrentDownloads);
        _engine.ApplySpeedLimitKBps(settings.SpeedLimitKBps);
        _engine.SetDefaultSegments(settings.SegmentsPerDownload);

        if (settings.AutoResumeOnStartup)
        {
            foreach (var item in Items.Where(item =>
                         item.Model.Status is DownloadStatus.Queued or DownloadStatus.Downloading))
            {
                _engine.Start(item.Model);
            }
        }
        else
        {
            foreach (var item in Items.Where(item =>
                         item.Model.Status is DownloadStatus.Queued or DownloadStatus.Downloading))
            {
                item.Model.Status = DownloadStatus.Paused;
                item.UpdateFromModel();
            }
        }

        _loaded = true;
        RecomputeCounts();
        RefreshView();
        RefreshAllTexts();
        RefreshStats();
        ScheduleSave();
        EnsureScheduleTimer();
        ApplyQueueSchedules(DateTime.Now);
    }

    public Task ShutdownAsync() => _engine.ShutdownAsync();

    public void SaveNow()
    {
        _saveTimer.IsEnabled = false;
        _ = _store.SaveAsync(Items.Select(item => item.Model).ToList());
    }

    /// <summary>Synchronous save for application exit; must complete before the process ends.</summary>
    public void SaveNowBlocking()
    {
        _saveTimer.IsEnabled = false;
        _store.SaveAsync(Items.Select(item => item.Model).ToList()).GetAwaiter().GetResult();
    }

    private void ScheduleSave()
    {
        if (!_loaded)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ------------------------------------------------------------ engine bridge

    public void AddDownload(DownloadItem model, bool start = true)
    {
        if (!start)
        {
            model.Status = model.Queue == "main" ? DownloadStatus.Paused : DownloadStatus.Queued;
        }

        AddItemInternal(model, startEngine: start);
        RecomputeCounts();
        RefreshView();
        ScheduleSave();
    }

    /// <summary>Existing non-deleted download with the same URL, if any.</summary>
    public DownloadItemViewModel? FindByUrl(string url)
    {
        foreach (var item in Items)
        {
            if (item.Model.Status != DownloadStatus.Deleted &&
                string.Equals(item.Model.Url, url, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    public void RefreshStatsAndCounts()
    {
        RefreshStats();
        RecomputeCounts();
        RefreshView();
    }

    private void AddItemInternal(DownloadItem model, bool startEngine)
    {
        if (_byId.ContainsKey(model.Id))
        {
            return;
        }

        var viewModel = new DownloadItemViewModel(this, _loc, model);
        _byId[model.Id] = viewModel;
        Items.Add(viewModel);

        if (startEngine)
        {
            _engine.Start(model);
        }
    }

    private void OnEngineItemChanged(DownloadItem model)
    {
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(() => ApplyEngineUpdate(model));
            return;
        }

        ApplyEngineUpdate(model);
    }

    private void ApplyEngineUpdate(DownloadItem model)
    {
        if (!_byId.TryGetValue(model.Id, out var viewModel))
        {
            return;
        }

        var statusChanged = viewModel.UpdateFromModel();
        CheckQueueFinished(model.Queue);
        RefreshStats();
        if (ReferenceEquals(viewModel, SelectedItem))
        {
            OnPropertyChanged(nameof(CanPauseSelected));
            OnPropertyChanged(nameof(CanResumeSelected));
            PauseSelectedCommand.RaiseCanExecuteChanged();
            ResumeSelectedCommand.RaiseCanExecuteChanged();
            PauseResumeSelectedCommand.RaiseCanExecuteChanged();
        }

        if (statusChanged)
        {
            RecomputeCounts();
            RefreshView();
        }

        ScheduleSave();
    }

    /// <summary>Wires the engine change stream into the UI thread.</summary>
    public void AttachEngine() => _engine.ItemChanged += OnEngineItemChanged;

    private void OnEngineItemCompleted(object? sender, DownloadItem model)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_settings.Settings.PlaySoundOnComplete)
            {
                try
                {
                    System.Media.SystemSounds.Asterisk.Play();
                }
                catch
                {
                }
            }

            ItemCompleted?.Invoke(this, model);
            CheckQueueFinished(model.Queue);

            if (_settings.Settings.NotifyOnComplete)
            {
                var item = Items.FirstOrDefault(i => i.Model == model);
                if (item is not null)
                {
                    var summary = model.TotalBytes > 0 ? $"{model.FileName} · {Format.Bytes(model.TotalBytes)}" : model.FileName;
                    ShowToast(
                        _loc["Toast.Completed"],
                        summary,
                        "Icon.Status.CheckCircle.Outline",
                        "SuccessBrush",
                        actionText: _loc["Item.OpenFile"],
                        action: () => OpenFile(item),
                        secondaryText: _loc["Item.OpenFolder"],
                        secondaryAction: () => OpenFolder(item));
                }
            }

            if (model.ExitAppOnComplete)
            {
                Application.Current.Shutdown();
                return;
            }

            if (model.ShutdownOnComplete)
            {
                switch (model.ShutdownKind)
                {
                    case CompletionAction.Sleep:
                        SystemAutomationService.SleepComputer();
                        break;
                    case CompletionAction.Hibernate:
                        SystemAutomationService.HibernateComputer();
                        break;
                    default:
                        SystemAutomationService.ShutdownComputer();
                        break;
                }
            }
        });
    }

    private void OnEngineItemFailed(object? sender, DownloadItem model)
    {
        var item = Items.FirstOrDefault(i => i.Model == model);
        ShowToast(
            model.FileName,
            _loc["Toast.Failed"],
            "Icon.Status.CloseCircle.Outline",
            "DangerBrush",
            actionText: _loc["Toast.GetNewLink"],
            action: () =>
            {
                if (item is not null)
                {
                    RefreshLinkRequested?.Invoke(this, item);
                }
            });
    }

    public event EventHandler<DownloadItemViewModel>? RefreshLinkRequested;

    private void OnEngineAllCompleted(object? sender, EventArgs e)
    {
        _dispatcher.Invoke(() =>
        {
            var action = _settings.Settings.ActionOnAllCompleted;
            switch (action)
            {
                case CompletionAction.Shutdown:
                    SystemAutomationService.ShutdownComputer();
                    break;
                case CompletionAction.Sleep:
                    SystemAutomationService.SleepComputer();
                    break;
                case CompletionAction.Hibernate:
                    SystemAutomationService.HibernateComputer();
                    break;
                case CompletionAction.ExitApp:
                    Application.Current.Shutdown();
                    break;
            }
        });
    }

    private bool _queueRunning;
    private DispatcherTimer? _scheduleTimer;

    private void EnsureScheduleTimer()
    {
        if (_scheduleTimer is not null)
        {
            return;
        }

        _scheduleTimer = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background,
            (_, _) => ApplyQueueSchedules(DateTime.Now), _dispatcher);
        _scheduleTimer.Start();
    }

    public IReadOnlyList<DownloadItemViewModel> ItemsForQueue(string queueId) =>
        Items.Where(i => i.Model.Queue == queueId && i.Model.Status != DownloadStatus.Deleted).ToList();

    private string? _activeQueueId;
    private bool _queueActionDone;

    public void StartQueueNow(string queueId)
    {
        var schedule = _settings.Settings.QueueSchedules.FirstOrDefault(s => s.Id == queueId);
        _queueRunning = true;
        _activeQueueId = queueId;
        _queueActionDone = false;
        _engine.SetMaxConcurrent(schedule is { MaxConcurrent: > 0 }
            ? schedule.MaxConcurrent
            : _settings.Settings.MaxConcurrentDownloads);
        _engine.StartQueue();

        var pending = Items.Where(i =>
            i.Model.Queue == queueId &&
            i.Model.Status is DownloadStatus.Queued or DownloadStatus.Paused or DownloadStatus.Failed);

        if (schedule?.AutoSort == true)
        {
            pending = pending.OrderBy(i => i.Model.TotalBytes <= 0 ? long.MaxValue : i.Model.TotalBytes);
        }

        foreach (var item in pending)
        {
            _engine.Start(item.Model);
        }

        // A queue can already have all its downloads finished when started again.
        CheckQueueFinished(queueId);

        OnPropertyChanged(nameof(QueueNote));
    }

    public void StopQueueNow()
    {
        _queueRunning = false;
        _activeQueueId = null;
        _engine.StopQueue();
        _engine.SetMaxConcurrent(_settings.Settings.MaxConcurrentDownloads);
        OnPropertyChanged(nameof(QueueNote));
    }

    /// <summary>Runs the queue's after-action once all its downloads are finished.</summary>
    private void CheckQueueFinished(string queueId)
    {
        if (!_queueRunning || _activeQueueId != queueId || _queueActionDone)
        {
            return;
        }

        var schedule = _settings.Settings.QueueSchedules.FirstOrDefault(s => s.Id == queueId);
        if (schedule is null || schedule.AfterAction == QueueAfterAction.None)
        {
            return;
        }

        var items = Items.Where(i => i.Model.Queue == queueId && i.Model.Status != DownloadStatus.Deleted).ToList();
        if (items.Count == 0 || items.Any(i => i.Model.Status is DownloadStatus.Queued or DownloadStatus.Downloading or DownloadStatus.Paused))
        {
            return;
        }

        if (!items.Any(i => i.Model.Status == DownloadStatus.Completed))
        {
            return;
        }

        _queueActionDone = true;
        SystemAutomationService.RunQueueAction(schedule.AfterAction, schedule.AfterCommand);
    }

    /// <summary>Checks the configured queue schedules; called by a timer every 30 s.</summary>
    public void ApplyQueueSchedules(DateTime now)
    {
        var active = _settings.Settings.QueueSchedules.FirstOrDefault(schedule => IsScheduleActive(schedule, now));

        if (active is not null)
        {
            if (!_queueRunning || _activeQueueId != active.Id)
            {
                StartQueueNow(active.Id);
            }
        }
        else if (_queueRunning)
        {
            StopQueueNow();
        }
    }

    private static bool IsScheduleActive(QueueSchedule schedule, DateTime now)
    {
        if (!schedule.Enabled)
        {
            return false;
        }

        if (!TimeSpan.TryParse(schedule.StartTime, out var start) || !TimeSpan.TryParse(schedule.EndTime, out var end))
        {
            return false;
        }

        var time = now.TimeOfDay;
        var crossesMidnight = end <= start;

        if (!crossesMidnight)
        {
            return time >= start && time < end && DayEnabled(schedule, now.DayOfWeek);
        }

        if (time >= start)
        {
            return DayEnabled(schedule, now.DayOfWeek);
        }

        if (time < end)
        {
            return DayEnabled(schedule, now.AddDays(-1).DayOfWeek);
        }

        return false;
    }

    private static bool DayEnabled(QueueSchedule schedule, DayOfWeek day)
    {
        var index = day == DayOfWeek.Sunday ? 6 : (int)day - 1;
        return schedule.Days is { Length: 7 } && schedule.Days[index];
    }

    private void RunQueue() =>
        StartQueueNow(_settings.Settings.QueueSchedules.FirstOrDefault()?.Id ?? "main");

    private void StopQueue() => StopQueueNow();

    public string QueueNote => _queueRunning ? _loc["StatusBar.QueueRunning"] : string.Empty;

    private void ToggleSpeedLimit()
    {
        var settings = _settings.Settings;
        settings.EnableSpeedLimit = !settings.EnableSpeedLimit;
        if (settings.EnableSpeedLimit && settings.SpeedLimitKBps <= 0)
        {
            settings.SpeedLimitKBps = settings.MediumBandwidthLimitKBps;
        }

        _engine.ApplySpeedLimitKBps(settings.EnableSpeedLimit ? settings.SpeedLimitKBps : 0);
        _ = _settings.SaveAsync();
        OnPropertyChanged(nameof(IsSpeedLimitActive));
        OnPropertyChanged(nameof(SpeedLimitStatusText));
        NotifyBandwidthMode();
    }

    public bool IsSpeedLimitActive => _settings.Settings.EnableSpeedLimit && _settings.Settings.SpeedLimitKBps > 0;

    public string SpeedLimitStatusText => IsSpeedLimitActive
        ? $"{_settings.Settings.SpeedLimitKBps} KB/s"
        : _loc["Dialogs.Settings.SpeedLimit.Unlimited"] ?? "Unlimited";

    // ------------------------------------------------------------ item commands

    private void PauseResume(DownloadItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.CanResume)
        {
            _engine.Start(item.Model);
        }
        else if (item.CanPause)
        {
            _engine.Pause(item.Model);
        }

        ApplyEngineUpdate(item.Model);
    }

    private void Pause(DownloadItemViewModel? item)
    {
        if (item is null || !item.CanPause)
        {
            return;
        }

        _engine.Pause(item.Model);
        ApplyEngineUpdate(item.Model);
    }

    private void Resume(DownloadItemViewModel? item)
    {
        if (item is null || !item.CanResume)
        {
            return;
        }

        _engine.Start(item.Model);
        ApplyEngineUpdate(item.Model);
    }

    private void Retry(DownloadItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        _engine.Retry(item.Model);
        ApplyEngineUpdate(item.Model);
    }

    private void CopyLink(DownloadItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(item.Model.Url);
            ShowToast(item.Model.Url, _loc["Messages.LinkCopied"], "Icon.Action.Copy", "AccentBrush");
        }
        catch (Exception)
        {
            // Clipboard can be locked by another process; ignore.
        }
    }

    private void OpenFile(DownloadItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            if (File.Exists(item.Model.FullFilePath))
            {
                Process.Start(new ProcessStartInfo(item.Model.FullFilePath) { UseShellExecute = true });
            }
            else
            {
                ShowToast(item.Model.FileName, _loc["Messages.OpenFailed"], "Icon.Status.Warning", "DangerBrush");
            }
        }
        catch (Exception exception)
        {
            ShowToast(exception.Message, _loc["Messages.OpenFailed"], "Icon.Status.Warning", "DangerBrush");
        }
    }

    private void OpenFolder(DownloadItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            var argument = File.Exists(item.Model.FullFilePath)
                ? $"/select,\"{item.Model.FullFilePath}\""
                : $"\"{item.Model.FolderPath}\"";

            Process.Start(new ProcessStartInfo("explorer.exe", argument));
        }
        catch (Exception exception)
        {
            ShowToast(exception.Message, _loc["Messages.OpenFailed"], "Icon.Status.Warning", "DangerBrush");
        }
    }

    public async Task ConfirmDeleteAsync(DownloadItemViewModel? item, bool deleteFileFromDisk)
    {
        if (item is null)
        {
            return;
        }

        await _engine.RemoveAsync(item.Model, deleteFileFromDisk).ConfigureAwait(true);
        ApplyEngineUpdate(item.Model);
        RecomputeCounts();
        RefreshView();
        ScheduleSave();
        ShowToast(item.Model.FileName, _loc["Messages.Deleted"], "Icon.Action.Delete", "TextSecondaryBrush");
    }

    /// <summary>Removes every finished download from the list (files stay on disk).</summary>
    public async Task DeleteCompletedAsync()
    {
        var targets = Items
            .Where(item => item.Model.Status == DownloadStatus.Completed)
            .Select(item => item.Model)
            .ToList();

        if (targets.Count == 0)
        {
            ShowToast(
                _loc["Toolbar.DeleteDone"],
                _loc["Messages.DeleteCompletedNone"],
                "Icon.Navigation.Cleaner",
                "TextSecondaryBrush");
            return;
        }

        foreach (var model in targets)
        {
            await _engine.RemoveAsync(model, false).ConfigureAwait(true);
            ApplyEngineUpdate(model);
        }

        RecomputeCounts();
        RefreshView();
        ScheduleSave();
        ShowToast(
            _loc["Toolbar.DeleteDone"],
            string.Format(_loc["Messages.DeleteCompleted"], targets.Count),
            "Icon.Navigation.Cleaner",
            "TextSecondaryBrush");
    }

    // ------------------------------------------------------------ view shaping

    private string _searchText = string.Empty;

    /// <summary>Free-text filter over file name and address ("Filter the list…").</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RefreshView();
            }
        }
    }

    public void RefreshView()
    {
        _view ??= (ListCollectionView)CollectionViewSource.GetDefaultView(Items);
        _view.Filter = ApplyFilter;
        _view.CustomSort = Comparer<object?>.Create(CompareItems);
        _view.Refresh();
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(IsDetailsPanelVisible));
    }

    private bool ApplyFilter(object sender)
    {
        if (sender is not DownloadItemViewModel item)
        {
            return false;
        }

        var query = _searchText.Trim();

        if (query.Length > 0 &&
            !item.FileName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
            !item.Model.Url.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var node = SelectedNode;

        if (node is null || node.Key.EndsWith(".Root", StringComparison.Ordinal))
        {
            return item.Model.Status != DownloadStatus.Deleted;
        }

        return node.Match(item);
    }

    private int CompareItems(object? x, object? y)
    {
        if (x is not DownloadItemViewModel left || y is not DownloadItemViewModel right)
        {
            return 0;
        }

        if (_sortField == SortField.Remaining)
        {
            var leftSeconds = left.RemainingSortSeconds;
            var rightSeconds = right.RemainingSortSeconds;

            if (leftSeconds < 0 || rightSeconds < 0)
            {
                if (leftSeconds < 0 && rightSeconds < 0)
                {
                    return 0;
                }

                // Unknown ETA always sorts to the end, in both directions.
                return leftSeconds < 0 ? 1 : -1;
            }

            var eta = leftSeconds.CompareTo(rightSeconds);
            return _sortAscending ? eta : -eta;
        }

        var result = _sortField switch
        {
            SortField.Name => string.Compare(
                left.FileName,
                right.FileName,
                StringComparison.CurrentCultureIgnoreCase),
            SortField.Size => left.Model.TotalBytes.CompareTo(right.Model.TotalBytes),
            SortField.AddedTime => left.Model.CreatedAtUtc.CompareTo(right.Model.CreatedAtUtc),
            SortField.Status => ((int)left.Model.Status).CompareTo((int)right.Model.Status),
            SortField.Speed => left.Model.CurrentSpeedBytesPerSecond
                .CompareTo(right.Model.CurrentSpeedBytesPerSecond),
            SortField.Progress => left.ProgressPercent.CompareTo(right.ProgressPercent),
            SortField.SeedsPeers => left.SeedCount != right.SeedCount
                ? left.SeedCount.CompareTo(right.SeedCount)
                : left.PeerCount.CompareTo(right.PeerCount),
            _ => 0
        };

        return _sortAscending ? result : -result;
    }

    public bool IsListEmpty => Items.Count == 0 || Items.All(item => !ApplyFilter(item));

    // ------------------------------------------------------------ counts & stats

    private void RecomputeCounts()
    {
        foreach (var node in TreeRoots.SelectMany(root => root.SelfAndDescendants()))
        {
            if (node.Key.EndsWith(".Root", StringComparison.Ordinal))
            {
                continue;
            }

            var count = 0;

            foreach (var item in Items)
            {
                if (node.Match(item))
                {
                    count++;
                }
            }

            node.Count = count;
        }
    }

    private void RefreshStats()
    {
        double totalSpeed = 0;
        var active = 0;

        foreach (var item in Items)
        {
            if (item.Model.Status == DownloadStatus.Downloading)
            {
                active++;
                totalSpeed += item.Model.CurrentSpeedBytesPerSecond;
            }
        }

        ActiveCountText = active > 0
            ? string.Format(_loc["StatusBar.ActiveFiles"], active)
            : _loc["StatusBar.IdleFiles"];
        TotalSpeedText = "↓ " + (totalSpeed > 0 ? Format.Speed(totalSpeed) : "0 MB/s");
        _activeSpeed = totalSpeed;
        DiskFreeText = ComputeDiskFreeText();
        OnPropertyChanged(nameof(QueueNote));
        OnPropertyChanged(nameof(WindowTitle));
    }

    private string ComputeDiskFreeText()
    {
        try
        {
            var root = Path.GetPathRoot(_settings.Settings.DownloadFolder);
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    return string.Format(_loc["StatusBar.DiskFree"], drive.Name.TrimEnd('\\'), Format.Bytes(drive.AvailableFreeSpace));
                }
            }
        }
        catch (Exception)
        {
            // Drive info is informational only.
        }

        return string.Empty;
    }

    private string _diskFreeText = string.Empty;

    public string DiskFreeText
    {
        get => _diskFreeText;
        private set => SetProperty(ref _diskFreeText, value);
    }

    // ------------------------------------------------------------ bandwidth mode (Cao / Vừa / Chậm)

    public bool MonitorClipboard
    {
        get => _settings.Settings.MonitorClipboard;
        set
        {
            if (_settings.Settings.MonitorClipboard == value)
            {
                return;
            }

            _settings.Settings.MonitorClipboard = value;
            _ = _settings.SaveAsync();
            OnPropertyChanged();
        }
    }

    public bool IsHighBandwidth
    {
        get => !_settings.Settings.EnableSpeedLimit || _settings.Settings.SpeedLimitKBps <= 0;
        set { if (value) SetBandwidthMode(BandwidthMode.High); }
    }

    public bool IsMediumBandwidth
    {
        get => _settings.Settings.EnableSpeedLimit && _settings.Settings.SpeedLimitKBps == _settings.Settings.MediumBandwidthLimitKBps;
        set { if (value) SetBandwidthMode(BandwidthMode.Medium); }
    }

    public bool IsLowBandwidth
    {
        get => _settings.Settings.EnableSpeedLimit && _settings.Settings.SpeedLimitKBps > 0 && _settings.Settings.SpeedLimitKBps != _settings.Settings.MediumBandwidthLimitKBps;
        set { if (value) SetBandwidthMode(BandwidthMode.Low); }
    }

    private void SetBandwidthMode(BandwidthMode mode)
    {
        var settings = _settings.Settings;
        settings.EnableSpeedLimit = mode != BandwidthMode.High;
        settings.SpeedLimitKBps = mode switch
        {
            BandwidthMode.Medium => settings.MediumBandwidthLimitKBps,
            BandwidthMode.Low => settings.LowBandwidthLimitKBps,
            _ => settings.HighBandwidthLimitKBps
        };

        _engine.ApplySpeedLimitKBps(settings.EnableSpeedLimit ? settings.SpeedLimitKBps : 0);
        _ = _settings.SaveAsync();
        OnPropertyChanged(nameof(IsHighBandwidth));
        OnPropertyChanged(nameof(IsMediumBandwidth));
        OnPropertyChanged(nameof(IsLowBandwidth));
        OnPropertyChanged(nameof(IsSpeedLimitActive));
        OnPropertyChanged(nameof(SpeedLimitStatusText));
    }

    private void NotifyBandwidthMode()
    {
        OnPropertyChanged(nameof(IsHighBandwidth));
        OnPropertyChanged(nameof(IsMediumBandwidth));
        OnPropertyChanged(nameof(IsLowBandwidth));
    }

    private double _activeSpeed;

    public string WindowTitle =>
        _settings.Settings.ShowSpeedInTitle && _activeSpeed > 0
            ? $"[{TotalSpeedText}] {_loc["App.Title"]}"
            : _loc["App.Title"];

    private string _activeCountText = string.Empty;

    public string ActiveCountText
    {
        get => _activeCountText;
        private set => SetProperty(ref _activeCountText, value);
    }

    private string _totalSpeedText = string.Empty;

    public string TotalSpeedText
    {
        get => _totalSpeedText;
        private set => SetProperty(ref _totalSpeedText, value);
    }

    // ------------------------------------------------------------ localization

    public void RefreshAllTexts()
    {
        foreach (var node in TreeRoots.SelectMany(root => root.SelfAndDescendants()))
        {
            node.RefreshLabel(_loc);
        }

        foreach (var item in Items)
        {
            item.RefreshTexts();
        }

        foreach (var option in SortOptions)
        {
            option.RefreshLabel(_loc);
        }

        OnPropertyChanged(nameof(SortOptions));
        OnPropertyChanged(nameof(SelectedSort));

        RefreshStats();
        NotifyBandwidthMode();
        OnPropertyChanged(nameof(SortDirectionIconKey));
        OnPropertyChanged(nameof(SelectedItem));
        if (SelectedItem is not null)
        {
            SelectedItem.RefreshTexts();
        }
    }

    private void OnLanguageChanged(object? sender, LanguageInfo language) =>
        _ = _dispatcher.BeginInvoke(() =>
        {
            if (LocalizeDefaultQueueNames())
            {
                RebuildQueuesFromSettings();
                ScheduleSave();
            }
            else
            {
                RefreshAllTexts();
            }
        });

    private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(IsDetailsPanelVisible));
        RecomputeCounts();
        ScheduleSave();
    }

    // ------------------------------------------------------------ view toggles

    private bool _showSidebar = true;
    private bool _showDetailsPanel = true;
    private bool _showStatusBar = true;

    public bool ShowSidebar
    {
        get => _showSidebar;
        set => SetProperty(ref _showSidebar, value);
    }

    public bool ShowDetailsPanel
    {
        get => _showDetailsPanel;
        set
        {
            if (SetProperty(ref _showDetailsPanel, value))
            {
                OnPropertyChanged(nameof(IsDetailsPanelVisible));
            }
        }
    }

    public bool ShowStatusBar
    {
        get => _showStatusBar;
        set => SetProperty(ref _showStatusBar, value);
    }

    public bool IsDetailsPanelVisible => ShowDetailsPanel && !IsListEmpty;

    // ------------------------------------------------------------ theme / language / clipboard

    public bool IsThemeAuto => _settings.Settings.ThemeMode == ThemeMode.Auto;

    public bool IsThemeLight => _settings.Settings.ThemeMode == ThemeMode.Light;

    public bool IsThemeDark => _settings.Settings.ThemeMode == ThemeMode.Dark;

    private void SetTheme(string? value)
    {
        if (!Enum.TryParse<ThemeMode>(value, true, out var mode))
        {
            return;
        }

        _settings.Settings.ThemeMode = mode;
        _themes.Apply(mode);
        _ = _settings.SaveAsync();
        OnPropertyChanged(nameof(IsThemeAuto));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeDark));
    }

    private void SetLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return;
        }

        _settings.Settings.LanguageCode = code;
        _loc.SetLanguage(code);
        _ = _settings.SaveAsync();
    }

    private void PasteFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText().Trim();
                if (text.Length > 0)
                {
                    AddRequested?.Invoke(this, text);
                }
            }
        }
        catch
        {
            // Clipboard can be locked by another process; ignore.
        }
    }

    // ------------------------------------------------------------ toast

    internal void ShowToast(
        string title,
        string message,
        string iconKey,
        string brushKey,
        string? actionText = null,
        Action? action = null,
        string? secondaryText = null,
        Action? secondaryAction = null)
    {
        var card = new Views.ToastCard
        {
            ToastTitle = title,
            ToastMessage = message,
            ToastIconKey = iconKey,
            ToastBrushKey = brushKey,
            ToastActionText = actionText ?? string.Empty,
            ToastSecondaryActionText = secondaryText ?? string.Empty
        };

        // Anchor inside the app window (not the desktop) so toasts always live
        // with Zidimi; auto-closes after a while, and the × button closes early.
        var toast = Zidimi.UI.Wpf.Controls.ToastPopup.ZidimiToastPopup.Show(
            card,
            duration: TimeSpan.FromSeconds(4),
            placementTarget: Application.Current?.MainWindow);

        card.CloseRequested += (_, _) => toast.Close();
        card.ActionRequested += (_, _) => { toast.Close(); action?.Invoke(); };
        card.SecondaryActionRequested += (_, _) => { toast.Close(); secondaryAction?.Invoke(); };
    }
}
