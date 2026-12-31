using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>One running download: either the HTTP segment engine or the BitTorrent engine.</summary>
public interface IDownloadOperation
{
    DownloadItem Item { get; }

    Task RunTask { get; }

    void Pause();
}
