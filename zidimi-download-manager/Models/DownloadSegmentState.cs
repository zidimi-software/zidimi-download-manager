namespace Zidimi.DownloadManager.Models;

/// <summary>Range of one HTTP segment. <see cref="End"/> is inclusive; -1 means "read until EOF".</summary>
public sealed class DownloadSegmentState
{
    public long Start { get; set; }
    public long End { get; set; } = -1;
    public long Position { get; set; }
}
