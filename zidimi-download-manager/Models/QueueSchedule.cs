namespace Zidimi.DownloadManager.Models;

/// <summary>A download queue: schedule, limits, auto-sort and the action after it finishes.</summary>
public sealed class QueueSchedule
{
    /// <summary>Stable queue id; downloads refer to it.</summary>
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Legacy queue mapping, kept so old settings files still load.</summary>
    public DownloadQueue Queue { get; set; } = DownloadQueue.Night;

    public bool Enabled { get; set; } = true;

    /// <summary>False = one-time run, true = recurring every week.</summary>
    public bool Recurring { get; set; }

    public string StartTime { get; set; } = "23:00";

    public string EndTime { get; set; } = "06:00";

    /// <summary>Monday..Sunday.</summary>
    public bool[] Days { get; set; } = [true, true, true, true, true, true, false];

    public int RetryCount { get; set; } = 10;

    public bool OpenFileWhenDone { get; set; }

    public bool DisconnectWhenDone { get; set; }

    public bool ExitAppWhenDone { get; set; }

    public bool ShutdownWhenDone { get; set; }

    public CompletionAction ShutdownMode { get; set; } = CompletionAction.Sleep;

    public int MaxConcurrent { get; set; } = 1;

    /// <summary>Sort queued files (smallest first) when the queue starts.</summary>
    public bool AutoSort { get; set; }

    /// <summary>Action run when every download of this queue is finished.</summary>
    public QueueAfterAction AfterAction { get; set; } = QueueAfterAction.None;

    /// <summary>Command line for <see cref="QueueAfterAction.RunCommand"/>.</summary>
    public string AfterCommand { get; set; } = string.Empty;

    public static List<QueueSchedule> CreateDefaults(string? nightName = null, string? mainName = null) =>
    [
        new QueueSchedule
        {
            Id = "night",
            Name = nightName ?? string.Empty,
            Queue = DownloadQueue.Night,
            Enabled = true,
            StartTime = "23:00",
            EndTime = "06:00",
            Days = [true, true, true, true, true, true, false]
        },
        new QueueSchedule
        {
            Id = "main",
            Name = mainName ?? string.Empty,
            Queue = DownloadQueue.Main,
            Enabled = false,
            Recurring = true,
            StartTime = "08:00",
            EndTime = "18:00",
            Days = [true, true, true, true, true, false, false]
        }
    ];
}
