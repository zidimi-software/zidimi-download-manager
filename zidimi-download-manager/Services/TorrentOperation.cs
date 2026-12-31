using MonoTorrent;
using MonoTorrent.Client;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// One BitTorrent download (magnet link, .torrent file or .torrent URL) on the
/// shared MonoTorrent engine. Mirrors <see cref="DownloadOperation"/>: the item
/// keeps status, progress and speed, so pause and resume work the same way.
/// </summary>
public sealed class TorrentOperation : IDownloadOperation
{
    private const int ProgressIntervalMs = 250;

    private readonly DownloadItem _item;
    private readonly HttpClient _http;
    private readonly Action<DownloadItem> _onChanged;
    private readonly AppSettings? _settings;
    private readonly string _defaultUserAgent;

    private readonly object _sync = new();
    private CancellationTokenSource _cts = new();
    private TorrentManager? _manager;
    private DateTime _lastNotifyUtc = DateTime.UtcNow;
    private long _lastNotifyBytes;
    private double _lastSpeed;

    public TorrentOperation(
        DownloadItem item,
        HttpClient http,
        string defaultUserAgent,
        Action<DownloadItem> onChanged,
        AppSettings? settings = null)
    {
        _item = item;
        _http = http;
        _defaultUserAgent = defaultUserAgent;
        _onChanged = onChanged;
        _settings = settings;
    }

    public DownloadItem Item => _item;

    public bool IsActive { get; private set; }

    public Task RunTask { get; private set; } = Task.CompletedTask;

    public void Pause()
    {
        lock (_sync)
        {
            _item.Status = DownloadStatus.Paused;
            _item.CurrentSeedCount = 0;
            _item.CurrentPeerCount = 0;
            _cts.Cancel();
        }

        _onChanged(_item);
    }

    public void Start()
    {
        if (IsActive)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        RunTask = Task.Run(() => RunAsync(_cts.Token));
    }

    private async Task RunAsync(CancellationToken token)
    {
        IsActive = true;
        _lastNotifyUtc = DateTime.UtcNow;
        _lastNotifyBytes = _item.DownloadedBytes;
        _lastSpeed = 0;
        _item.CurrentSeedCount = 0;
        _item.CurrentPeerCount = 0;

        var engine = TorrentRuntime.GetEngine(_settings);
        TorrentManager? manager = null;

        try
        {
            _item.Status = DownloadStatus.Downloading;
            _item.ErrorMessage = null;
            Directory.CreateDirectory(_item.FolderPath);

            manager = await AddToEngineAsync(engine, token).ConfigureAwait(false);
            _manager = manager;

            // A magnet link has no file list until the metadata arrives from peers.
            while (!manager.HasMetadata)
            {
                token.ThrowIfCancellationRequested();
                EnsureNoTorrentError(manager);
                UpdatePeerCounts(manager);
                await Task.Delay(400, token).ConfigureAwait(false);
            }

            var torrent = manager.Torrent;

            if (torrent is not null)
            {
                _item.FileName = string.IsNullOrWhiteSpace(torrent.Name) ? _item.FileName : torrent.Name;
                _item.TotalBytes = torrent.Size;
            }

            await ApplyFileSelectionAsync(manager).ConfigureAwait(false);
            await manager.StartAsync().ConfigureAwait(false);

            await MonitorAsync(manager, token).ConfigureAwait(false);

            token.ThrowIfCancellationRequested();
            await manager.StopAsync().ConfigureAwait(false);
            await engine.RemoveAsync(manager).ConfigureAwait(false);
            manager = null;
            _manager = null;

            _item.DownloadedBytes = Math.Max(_item.TotalBytes, _item.DownloadedBytes);
            if (_item.TotalBytes > 0)
            {
                _item.DownloadedBytes = _item.TotalBytes;
            }

            _item.CurrentSpeedBytesPerSecond = 0;
            _item.CurrentSeedCount = 0;
            _item.CurrentPeerCount = 0;
            _item.Status = DownloadStatus.Completed;
            _item.CompletedAtUtc = DateTime.UtcNow;
            _item.ErrorMessage = null;
            Notify(force: true);

            if ((_settings?.EnableAntivirusScan == true || _item.ScanAfterDownload) &&
                !string.IsNullOrWhiteSpace(_settings?.AntivirusProgramPath) &&
                !string.IsNullOrWhiteSpace(_item.FullFilePath))
            {
                SystemAutomationService.RunAntivirus(_settings.AntivirusProgramPath, _settings.AntivirusArguments, _item.FullFilePath);
            }
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            if (manager is not null)
            {
                try
                {
                    await manager.PauseAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // The engine may already be stopping; the item keeps its saved state.
                }

                _manager = null;
            }

            _item.Status = _item.Status == DownloadStatus.Deleted ? DownloadStatus.Deleted : DownloadStatus.Paused;
            _item.CurrentSpeedBytesPerSecond = 0;
            _item.CurrentSeedCount = 0;
            _item.CurrentPeerCount = 0;
            Notify(force: true);
        }
        catch (Exception exception)
        {
            if (manager is not null)
            {
                try
                {
                    await engine.RemoveAsync(manager).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Cleanup is best effort; the failure is already recorded below.
                }

                _manager = null;
            }

            _item.ErrorMessage = exception.InnerException?.Message is { Length: > 0 } inner
                ? $"{exception.Message} ({inner})"
                : exception.Message;
            _item.Status = DownloadStatus.Failed;
            _item.CurrentSpeedBytesPerSecond = 0;
            _item.CurrentSeedCount = 0;
            _item.CurrentPeerCount = 0;
            Notify(force: true);
        }
        finally
        {
            IsActive = false;
        }
    }

    private async Task<TorrentManager> AddToEngineAsync(ClientEngine engine, CancellationToken token)
    {
        var torrentSettings = new TorrentSettingsBuilder
        {
            AllowDht = _settings?.TorrentDht ?? true,
            AllowPeerExchange = _settings?.TorrentDht ?? true,
            AllowInitialSeeding = false,
            CreateContainingDirectory = true,
            MaximumUploadRate = (_settings?.TorrentUploadLimitKBps ?? 0) > 0
                ? _settings!.TorrentUploadLimitKBps * 1024
                : 0
        }.ToSettings();

        var source = _item.Url.Trim();

        if (source.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            var magnet = MagnetLink.Parse(source);
            return await engine.AddAsync(magnet, _item.FolderPath, torrentSettings).ConfigureAwait(false);
        }

        Torrent torrent;

        if (File.Exists(source))
        {
            torrent = await Torrent.LoadAsync(source).ConfigureAwait(false);
        }
        else
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            if (!string.IsNullOrWhiteSpace(_defaultUserAgent))
            {
                request.Headers.UserAgent.ParseAdd(_defaultUserAgent);
            }

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            torrent = await Torrent.LoadAsync(new Memory<byte>(bytes)).ConfigureAwait(false);
        }

        return await engine.AddAsync(torrent, _item.FolderPath, torrentSettings).ConfigureAwait(false);
    }

    private async Task ApplyFileSelectionAsync(TorrentManager manager)
    {
        if (_item.TorrentFiles.Count == 0)
        {
            foreach (var file in manager.Files)
            {
                _item.TorrentFiles.Add(new TorrentFileState
                {
                    Path = NormalizePath(file.Path),
                    Length = file.Length,
                    Selected = true,
                    Priority = "Normal"
                });
            }

            return;
        }

        var wanted = _item.TorrentFiles.ToDictionary(
            state => NormalizePath(state.Path),
            state => state,
            StringComparer.OrdinalIgnoreCase);

        foreach (var file in manager.Files)
        {
            var path = NormalizePath(file.Path);
            var selected = !wanted.TryGetValue(path, out var state) || state.Selected;

            var priority = !selected
                ? Priority.DoNotDownload
                : state!.Priority switch
                {
                    "High" => Priority.High,
                    "Low" => Priority.Low,
                    _ => Priority.Normal
                };

            await manager.SetFilePriorityAsync(file, priority).ConfigureAwait(false);
        }
    }

    private async Task MonitorAsync(TorrentManager manager, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            EnsureNoTorrentError(manager);

            var progress = ComputeProgress(manager);
            _item.DownloadedBytes = _item.TotalBytes > 0
                ? (long)Math.Round(_item.TotalBytes * progress)
                : manager.Monitor.DataBytesReceived;
            _item.UploadedBytes = manager.Monitor.DataBytesSent;
            _item.CurrentSpeedBytesPerSecond = manager.Monitor.DownloadRate;
            UpdatePeerCounts(manager);
            Notify(force: false);

            if (progress >= 0.9999)
            {
                break;
            }

            await Task.Delay(ProgressIntervalMs, token).ConfigureAwait(false);
        }

        await SeedAsync(manager, token).ConfigureAwait(false);
    }

    private async Task SeedAsync(TorrentManager manager, CancellationToken token)
    {
        var targetRatio = _item.TorrentStopSeed ? Math.Max(0, _item.TorrentSeedRatio) : 0;

        if (targetRatio <= 0)
        {
            return;
        }

        while (!token.IsCancellationRequested)
        {
            EnsureNoTorrentError(manager);

            var downloaded = manager.Monitor.DataBytesReceived;
            var uploaded = manager.Monitor.DataBytesSent;
            _item.UploadedBytes = uploaded;
            _item.CurrentSpeedBytesPerSecond = 0;
            UpdatePeerCounts(manager);
            Notify(force: false);

            if (downloaded > 0 && uploaded >= downloaded * targetRatio)
            {
                return;
            }

            if (manager.State is TorrentState.Stopped or TorrentState.Paused or TorrentState.Stopping)
            {
                return;
            }

            await Task.Delay(700, token).ConfigureAwait(false);
        }
    }

    private double ComputeProgress(TorrentManager manager)
    {
        if (_item.TorrentFiles.Count == 0)
        {
            return manager.Progress;
        }

        long total = 0;
        double done = 0;

        foreach (var file in manager.Files)
        {
            if (file.Priority == Priority.DoNotDownload)
            {
                continue;
            }

            total += file.Length;
            done += file.Length * file.BitField.PercentComplete;
        }

        return total > 0 ? done / total : manager.Progress;
    }

    private void UpdatePeerCounts(TorrentManager manager)
    {
        try
        {
            var peers = manager.Peers;
            _item.CurrentSeedCount = peers.Seeds;
            _item.CurrentPeerCount = peers.Leechs;
        }
        catch (Exception)
        {
            // Peer counters are best-effort; a stopping manager may reject reads.
        }
    }

    private static void EnsureNoTorrentError(TorrentManager manager)
    {
        if (manager.State == TorrentState.Error)
        {
            throw new InvalidOperationException("The torrent engine reported an error.");
        }
    }

    private static string NormalizePath(string path) =>
        path.Replace('\\', '/');

    private void Notify(bool force)
    {
        var now = DateTime.UtcNow;

        if (!force && (now - _lastNotifyUtc).TotalMilliseconds < ProgressIntervalMs)
        {
            return;
        }

        var seconds = (now - _lastNotifyUtc).TotalSeconds;

        if (seconds >= 0.05 && _item.CurrentSpeedBytesPerSecond <= 0)
        {
            var instant = (Math.Max(_item.DownloadedBytes, 0) - _lastNotifyBytes) / seconds;
            _item.CurrentSpeedBytesPerSecond = _lastSpeed <= 0
                ? instant
                : instant * 0.6 + _lastSpeed * 0.4;
            _lastSpeed = _item.CurrentSpeedBytesPerSecond;
            _item.ActiveSeconds += seconds;
        }

        _lastNotifyBytes = Math.Max(_item.DownloadedBytes, 0);
        _lastNotifyUtc = now;
        _onChanged(_item);
    }
}
