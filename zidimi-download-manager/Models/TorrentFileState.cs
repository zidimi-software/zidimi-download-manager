namespace Zidimi.DownloadManager.Models;

/// <summary>One file inside a torrent, as chosen in the Add torrent window.</summary>
public sealed class TorrentFileState
{
    public string Path { get; set; } = string.Empty;

    public long Length { get; set; }

    public bool Selected { get; set; } = true;

    /// <summary>High, Normal or Low.</summary>
    public string Priority { get; set; } = "Normal";
}
