using System.Collections.ObjectModel;
using Zidimi.Core.Commands;
using Zidimi.Core.Mvvm;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class QueueScheduleRow : ObservableObject
{
    private string _name = string.Empty;
    private bool _enabled;
    private bool _recurring;
    private string _startTime = "23:00";
    private string _endTime = "06:00";
    private bool _day1 = true;
    private bool _day2 = true;
    private bool _day3 = true;
    private bool _day4 = true;
    private bool _day5 = true;
    private bool _day6;
    private bool _day7;
    private int _retryCount = 10;
    private bool _openFileWhenDone;
    private bool _disconnectWhenDone;
    private bool _exitAppWhenDone;
    private bool _shutdownWhenDone;
    private int _shutdownModeIndex = 1;
    private int _maxConcurrent = 1;
    private bool _autoSort;
    private int _afterActionIndex;
    private string _afterCommand = string.Empty;
    private readonly Localization.LocalizationManager _loc;

    public QueueScheduleRow(QueueSchedule model, Localization.LocalizationManager loc)
    {
        Model = model;
        _loc = loc;
        _name = model.Name;
        _enabled = model.Enabled;
        _recurring = model.Recurring;
        _startTime = model.StartTime;
        _endTime = model.EndTime;
        var days = model.Days is { Length: 7 } ? model.Days : [true, true, true, true, true, true, false];
        _day1 = days[0];
        _day2 = days[1];
        _day3 = days[2];
        _day4 = days[3];
        _day5 = days[4];
        _day6 = days[5];
        _day7 = days[6];
        _retryCount = model.RetryCount;
        _openFileWhenDone = model.OpenFileWhenDone;
        _disconnectWhenDone = model.DisconnectWhenDone;
        _exitAppWhenDone = model.ExitAppWhenDone;
        _shutdownWhenDone = model.ShutdownWhenDone;
        _shutdownModeIndex = model.ShutdownMode switch
        {
            CompletionAction.Shutdown => 0,
            CompletionAction.Hibernate => 2,
            _ => 1
        };
        _maxConcurrent = model.MaxConcurrent;
        _autoSort = model.AutoSort;
        _afterActionIndex = (int)model.AfterAction;
        _afterCommand = model.AfterCommand;
    }

    public bool AutoSort { get => _autoSort; set => SetProperty(ref _autoSort, value); }

    public int AfterActionIndex
    {
        get => _afterActionIndex;
        set
        {
            if (SetProperty(ref _afterActionIndex, Math.Clamp(value, 0, 7)))
            {
                OnPropertyChanged(nameof(IsRunCommandSelected));
            }
        }
    }

    public bool IsRunCommandSelected => AfterActionIndex == (int)QueueAfterAction.RunCommand;

    public string AfterCommand { get => _afterCommand; set => SetProperty(ref _afterCommand, value); }

    public QueueSchedule Model { get; }

    public string Name { get => _name; set => SetProperty(ref _name, value); }

    public bool Enabled { get => _enabled; set => SetProperty(ref _enabled, value); }

    public bool Recurring { get => _recurring; set { if (SetProperty(ref _recurring, value)) OnPropertyChanged(nameof(OneTime)); } }

    public bool OneTime { get => !_recurring; set => Recurring = !value; }

    public string StartTime { get => _startTime; set => SetProperty(ref _startTime, value); }

    public string EndTime { get => _endTime; set => SetProperty(ref _endTime, value); }

    public bool Day1 { get => _day1; set => SetProperty(ref _day1, value); }
    public bool Day2 { get => _day2; set => SetProperty(ref _day2, value); }
    public bool Day3 { get => _day3; set => SetProperty(ref _day3, value); }
    public bool Day4 { get => _day4; set => SetProperty(ref _day4, value); }
    public bool Day5 { get => _day5; set => SetProperty(ref _day5, value); }
    public bool Day6 { get => _day6; set => SetProperty(ref _day6, value); }
    public bool Day7 { get => _day7; set => SetProperty(ref _day7, value); }

    public int RetryCount { get => _retryCount; set => SetProperty(ref _retryCount, Math.Clamp(value, 0, 100)); }

    public bool OpenFileWhenDone { get => _openFileWhenDone; set => SetProperty(ref _openFileWhenDone, value); }

    public bool DisconnectWhenDone { get => _disconnectWhenDone; set => SetProperty(ref _disconnectWhenDone, value); }

    public bool ExitAppWhenDone { get => _exitAppWhenDone; set => SetProperty(ref _exitAppWhenDone, value); }

    public bool ShutdownWhenDone { get => _shutdownWhenDone; set => SetProperty(ref _shutdownWhenDone, value); }

    public int ShutdownModeIndex { get => _shutdownModeIndex; set => SetProperty(ref _shutdownModeIndex, value); }

    public int MaxConcurrent { get => _maxConcurrent; set => SetProperty(ref _maxConcurrent, Math.Clamp(value, 1, 16)); }

    public void WriteToModel(QueueSchedule model)
    {
        model.Name = string.IsNullOrWhiteSpace(Name) ? _loc["Dialogs.Scheduler.DefaultQueueName"] : Name.Trim();
        model.Enabled = Enabled;
        model.Recurring = Recurring;
        model.StartTime = StartTime;
        model.EndTime = EndTime;
        model.Days = [Day1, Day2, Day3, Day4, Day5, Day6, Day7];
        model.RetryCount = RetryCount;
        model.OpenFileWhenDone = OpenFileWhenDone;
        model.DisconnectWhenDone = DisconnectWhenDone;
        model.ExitAppWhenDone = ExitAppWhenDone;
        model.ShutdownWhenDone = ShutdownWhenDone;
        model.ShutdownMode = ShutdownModeIndex switch
        {
            0 => CompletionAction.Shutdown,
            2 => CompletionAction.Hibernate,
            _ => CompletionAction.Sleep
        };
        model.MaxConcurrent = MaxConcurrent;
        model.AutoSort = AutoSort;
        model.AfterAction = (QueueAfterAction)AfterActionIndex;
        model.AfterCommand = AfterCommand ?? string.Empty;
    }
}

public sealed class QueueFileRow : ObservableObject
{
    private int _index;

    public QueueFileRow(int index, DownloadItemViewModel item, Localization.LocalizationManager loc)
    {
        _index = index;
        Item = item;
        SizeText = item.Model.TotalBytes > 0 ? Format.Bytes(item.Model.TotalBytes) : loc["Item.SizeUnknown"];
    }

    public DownloadItemViewModel Item { get; }

    public string FileName => Item.FileName;

    public string SizeText { get; }

    public int Index { get => _index; set => SetProperty(ref _index, value); }
}

/// <summary>Scheduler window view model, matching docs/ui_template/code/Scheduler.dc.html.</summary>
public sealed class SchedulerViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly MainViewModel _main;
    private readonly Localization.LocalizationManager _loc;

    public SchedulerViewModel(SettingsService settings, MainViewModel main, Localization.LocalizationManager loc)
    {
        _settings = settings;
        _main = main;
        _loc = loc;

        var schedules = settings.Settings.QueueSchedules;
        if (schedules.Count == 0)
        {
            schedules.AddRange(QueueSchedule.CreateDefaults(_loc["Sidebar.NightQueue"], _loc["Sidebar.MainQueue"]));
        }

        // Give every old schedule a queue id, then make the ids unique.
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
            Schedules.Add(new QueueScheduleRow(schedule, loc));
        }

        NewCommand = new RelayCommand(AddNew);
        DeleteCommand = new RelayCommand(DeleteSelected, () => SelectedSchedule is not null && Schedules.Count > 1);
        ApplyCommand = new RelayCommand(Apply);
        StartNowCommand = new RelayCommand(() => { if (SelectedSchedule is not null) _main.StartQueueNow(SelectedSchedule.Model.Id); Apply(); });
        StopCommand = new RelayCommand(() => _main.StopQueueNow());

        MoveUpCommand = new RelayCommand(() => Move(SelectedFile, -1));
        MoveDownCommand = new RelayCommand(() => Move(SelectedFile, 1));
        RemoveFromQueueCommand = new RelayCommand(() => RemoveFromQueue(SelectedFile));

        SelectedSchedule = Schedules[0];
    }

    public ObservableCollection<QueueScheduleRow> Schedules { get; } = [];

    public ObservableCollection<QueueFileRow> QueueFiles { get; } = [];

    public IReadOnlyList<int> ConcurrentOptions { get; } = [1, 2, 3, 4, 5, 6, 8];

    public bool IsScheduleTab { get; private set; } = true;

    public RelayCommand NewCommand { get; }

    public RelayCommand DeleteCommand { get; }

    public RelayCommand ApplyCommand { get; }

    public RelayCommand StartNowCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand MoveUpCommand { get; }

    public RelayCommand MoveDownCommand { get; }

    public RelayCommand RemoveFromQueueCommand { get; }

    private QueueFileRow? _selectedFile;

    public QueueFileRow? SelectedFile
    {
        get => _selectedFile;
        set => SetProperty(ref _selectedFile, value);
    }

    private QueueScheduleRow? _selectedSchedule;

    public QueueScheduleRow? SelectedSchedule
    {
        get => _selectedSchedule;
        set
        {
            if (SetProperty(ref _selectedSchedule, value))
            {
                foreach (var row in Schedules)
                {
                    row.Model.ToString();
                }

                OnPropertyChanged(nameof(IsSelected));
                OnPropertyChanged(nameof(NextRunText));
                DeleteCommand.RaiseCanExecuteChanged();
                RefreshQueueFiles();
            }
        }
    }

    public bool IsSelected => SelectedSchedule is not null;

    public string NextRunText
    {
        get
        {
            if (SelectedSchedule is null)
            {
                return string.Empty;
            }

            return string.Format(_loc["Dialogs.Scheduler.NextRun"], SelectedSchedule.StartTime);
        }
    }

    public void SetTab(bool scheduleTab)
    {
        IsScheduleTab = scheduleTab;
        OnPropertyChanged(nameof(IsScheduleTab));
    }

    public void RefreshQueueFiles()
    {
        QueueFiles.Clear();
        if (SelectedSchedule is null)
        {
            return;
        }

        var index = 1;
        foreach (var item in _main.ItemsForQueue(SelectedSchedule.Model.Id))
        {
            QueueFiles.Add(new QueueFileRow(index++, item, _loc));
        }
    }

    private void AddNew()
    {
        var model = new QueueSchedule
        {
            Id = "q" + Guid.NewGuid().ToString("N")[..8],
            Name = string.Format(_loc["Dialogs.Scheduler.NewQueueName"], Schedules.Count + 1),
            Queue = DownloadQueue.Main,
            Enabled = false,
            Recurring = true
        };
        var row = new QueueScheduleRow(model, _loc);
        Schedules.Add(row);
        SelectedSchedule = row;
    }

    private void DeleteSelected()
    {
        if (SelectedSchedule is null || Schedules.Count <= 1)
        {
            return;
        }

        var index = Schedules.IndexOf(SelectedSchedule);
        Schedules.Remove(SelectedSchedule);
        SelectedSchedule = Schedules[Math.Clamp(index, 0, Schedules.Count - 1)];
    }

    private void Move(QueueFileRow? row, int delta)
    {
        if (row is null)
        {
            return;
        }

        var index = QueueFiles.IndexOf(row);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= QueueFiles.Count)
        {
            return;
        }

        QueueFiles.Move(index, target);
        Reindex();
        var items = _main.Items;
        var sourceIndex = items.IndexOf(row.Item);
        if (sourceIndex >= 0)
        {
            items.Move(sourceIndex, sourceIndex + delta);
        }

        _main.SaveNow();
    }

    private void Reindex()
    {
        for (var i = 0; i < QueueFiles.Count; i++)
        {
            QueueFiles[i].Index = i + 1;
        }
    }

    private void RemoveFromQueue(QueueFileRow? row)
    {
        if (row is null)
        {
            return;
        }

        row.Item.Model.Queue = "main";
        row.Item.Model.Status = DownloadStatus.Paused;
        _main.RefreshStatsAndCounts();
        _main.SaveNow();
        RefreshQueueFiles();
    }

    public void ReloadQueueFiles() => RefreshQueueFiles();

    public void Apply()
    {
        var scheduleList = new List<QueueSchedule>();
        foreach (var row in Schedules)
        {
            var model = row.Model;
            row.WriteToModel(model);
            scheduleList.Add(model);
        }

        _settings.Settings.QueueSchedules = scheduleList;
        _ = _settings.SaveAsync();
        _main.RebuildQueuesFromSettings();
    }
}
