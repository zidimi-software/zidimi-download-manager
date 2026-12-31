namespace Zidimi.DownloadManager.Models;

/// <summary>One selectable quality of a web video.</summary>
public sealed record VideoQuality(string Label, string Selector, bool AudioOnly)
{
    public override string ToString() => Label;
}

/// <summary>Metadata detected for a page-level video (YouTube, Vimeo…).</summary>
public sealed class VideoInfo
{
    public string Site { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public string? ThumbnailUrl { get; set; }
    public List<VideoQuality> Qualities { get; set; } = [];
}
