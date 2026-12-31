using System.Collections.Concurrent;
using System.Net.Http;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Queue manager for downloads. Starts operations while the concurrency budget
/// allows, parks the rest, and promotes queued items as slots free up.
/// </summary>
public sealed class DownloadEngine : IDisposable
{
    private HttpClient _http;
    private readonly SpeedLimiter _limiter = new();
    private readonly ConcurrentDictionary<Guid, DownloadItem> _items = new();
    private readonly ConcurrentDictionary<Guid, IDownloadOperation> _active = new();
    private readonly ConcurrentQueue<Guid> _pending = new();
    private readonly string _defaultUserAgent;
    private AppSettings? _settings;
    private int _maxConcurrent = 3;
    private int _defaultSegments = 8;
    private readonly object _pumpGate = new();
    private bool _hasEverRan;
    private bool _queueStopped;

    public DownloadEngine(string defaultUserAgent, AppSettings? settings = null)
    {
        _defaultUserAgent = defaultUserAgent;
        _settings = settings;
        _http = CreateHttpClient(settings);
    }

    public SpeedLimiter Limiter => _limiter;

    public int MaxConcurrentDownloads => _maxConcurrent;

    /// <summary>True while the pending queue is parked (active downloads keep running).</summary>
    public bool IsQueueStopped => _queueStopped;

    public event Action<DownloadItem>? ItemChanged;

    public event EventHandler<DownloadItem>? ItemCompleted;

    public event EventHandler<DownloadItem>? ItemFailed;

    public event EventHandler? AllCompleted;

    public void AttachSettings(AppSettings settings)
    {
        _settings = settings;
        ApplySettings(settings);
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        SetMaxConcurrent(settings.MaxConcurrentDownloads);
        SetDefaultSegments(settings.SegmentsPerDownload);
        UpdateSpeedLimits(settings);

        // Reconfigure HTTP client for proxy or timeout changes
        try
        {
            var newClient = CreateHttpClient(settings);
            var oldClient = _http;
            _http = newClient;
            oldClient.Dispose();
        }
        catch
        {
        }
    }

    public void SetMaxConcurrent(int value)
    {
        _maxConcurrent = Math.Clamp(value, 1, 16);
        Pump();
    }

    /// <summary>Sets the preferred number of HTTP range segments for new downloads.</summary>
    public void SetDefaultSegments(int value) => _defaultSegments = Math.Clamp(value, 1, 32);

    public void ApplySpeedLimitKBps(int kilobytesPerSecond) =>
        _limiter.SetLimit(kilobytesPerSecond <= 0 ? 0 : kilobytesPerSecond * 1024L);

    public void UpdateSpeedLimits(AppSettings? settings)
    {
        if (settings == null) return;

        if (settings.EnableScheduledSpeedLimit &&
            TimeOnly.TryParse(settings.ScheduleStartTime, out var start) &&
            TimeOnly.TryParse(settings.ScheduleEndTime, out var end))
        {
            var now = TimeOnly.FromDateTime(DateTime.Now);
            bool inSchedule = start <= end
                ? (now >= start && now <= end)
                : (now >= start || now <= end);

            if (inSchedule)
            {
                ApplySpeedLimitKBps(settings.ScheduledSpeedLimitKBps);
                return;
            }
        }

        if (settings.EnableSpeedLimit && settings.SpeedLimitKBps > 0)
        {
            ApplySpeedLimitKBps(settings.SpeedLimitKBps);
        }
        else
        {
            ApplySpeedLimitKBps(0);
        }
    }

    public void PauseAll()
    {
        lock (_pumpGate)
        {
            foreach (var op in _active.Values)
            {
                op.Pause();
            }

            while (_pending.TryDequeue(out var id))
            {
                if (_items.TryGetValue(id, out var item) && item.Status is DownloadStatus.Queued)
                {
                    item.Status = DownloadStatus.Paused;
                    ItemChanged?.Invoke(item);
                }
            }
        }
    }

    /// <summary>Parks the pending queue: active downloads continue, nothing new starts.</summary>
    public void StopQueue()
    {
        lock (_pumpGate)
        {
            _queueStopped = true;
        }
    }

    /// <summary>Releases the parked queue and promotes pending items into free slots.</summary>
    public void StartQueue()
    {
        lock (_pumpGate)
        {
            _queueStopped = false;
        }

        Pump();
    }

    public void ResumeAll()
    {
        foreach (var item in _items.Values)
        {
            if (item.Status is DownloadStatus.Paused or DownloadStatus.Failed or DownloadStatus.Queued)
            {
                Start(item);
            }
        }
    }

    /// <summary>Queues or starts a download. Safe to call repeatedly for the same item.</summary>
    public void Start(DownloadItem item)
    {
        _items[item.Id] = item;

        lock (_pumpGate)
        {
            if (_active.ContainsKey(item.Id) || _pending.Contains(item.Id))
            {
                return;
            }

            if (item.Status is DownloadStatus.Deleted)
            {
                return;
            }

            item.ErrorMessage = null;

            if (!_queueStopped && _active.Count < _maxConcurrent)
            {
                StartOperation(item);
            }
            else
            {
                item.Status = DownloadStatus.Queued;
                _pending.Enqueue(item.Id);
                ItemChanged?.Invoke(item);
            }
        }
    }

    public void Pause(DownloadItem item)
    {
        _items[item.Id] = item;

        if (_active.TryGetValue(item.Id, out var operation))
        {
            operation.Pause();
            return;
        }

        // Still queued: pull it back out before it ever starts.
        item.Status = DownloadStatus.Paused;
        RemovePending(item.Id);
        ItemChanged?.Invoke(item);
    }

    public void Retry(DownloadItem item)
    {
        _items[item.Id] = item;

        if (item.Status == DownloadStatus.Completed)
        {
            // Re-download from scratch.
            item.DownloadedBytes = 0;
            item.Segments.Clear();
            item.CompletedAtUtc = null;
            item.ActiveSeconds = 0;

            try
            {
                if (File.Exists(item.FullFilePath))
                {
                    File.Delete(item.FullFilePath);
                }
            }
            catch (IOException)
            {
            }
        }

        item.ErrorMessage = null;

        if (item.Status == DownloadStatus.Deleted)
        {
            item.Status = DownloadStatus.Queued;
        }

        Start(item);
    }

    public async Task RemoveAsync(DownloadItem item, bool deleteFileFromDisk)
    {
        _items[item.Id] = item;
        RemovePending(item.Id);

        if (_active.TryGetValue(item.Id, out var operation))
        {
            operation.Pause();

            try
            {
                await operation.RunTask.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Operation failures are recorded on the item itself.
            }

            _active.TryRemove(item.Id, out _);
        }

        if (deleteFileFromDisk)
        {
            DeleteQuietly(item.PartialFilePath);
            DeleteQuietly(item.FullFilePath);
        }

        item.Status = DownloadStatus.Deleted;
        item.CurrentSpeedBytesPerSecond = 0;
        ItemChanged?.Invoke(item);
    }

    /// <summary>
    /// Cancels all active work (used at application exit); state stays resumable.
    /// Items that were mid-flight become Queued so the next launch resumes them,
    /// while items the user had already paused stay Paused.
    /// </summary>
    public async Task ShutdownAsync()
    {
        var operations = _active.Values.ToArray();

        foreach (var operation in operations)
        {
            operation.Pause();
        }

        foreach (var operation in operations)
        {
            try
            {
                await operation.RunTask.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        foreach (var operation in operations)
        {
            if (operation.Item.Status == DownloadStatus.Paused)
            {
                operation.Item.Status = DownloadStatus.Queued;
            }
        }

        TorrentRuntime.Shutdown();
    }

    private void StartOperation(DownloadItem item)
    {
        item.Status = DownloadStatus.Downloading;
        _hasEverRan = true;

        var ua = ResolveUserAgent(_settings, _defaultUserAgent);

        IDownloadOperation operation;

        // Detected web-video pages go through yt-dlp.
        if (item.IsVideo && !IsTorrentSource(item))
        {
            var videoOperation = new VideoOperation(item, OnItemChanged);
            videoOperation.Start();
            operation = videoOperation;
        }
        // Magnets and .torrent sources go to the BitTorrent engine; everything
        // else uses the HTTP segment engine.
        else if (IsTorrentSource(item))
        {
            item.IsTorrent = true;
            operation = new TorrentOperation(item, _http, ua, OnItemChanged, _settings);
            ((TorrentOperation)operation).Start();
        }
        else
        {
            // A per-task segment choice (Add dialog) is honoured for fresh downloads.
            var desiredSegments = item.SegmentCount > 0 && item.Segments.Count == 0
                ? item.SegmentCount
                : _defaultSegments;

            var httpOperation = new DownloadOperation(
                item,
                _http,
                _limiter,
                ua,
                desiredSegments,
                OnItemChanged,
                _settings);
            httpOperation.Start();
            operation = httpOperation;
        }

        _active[item.Id] = operation;

        _ = operation.RunTask.ContinueWith(
            _ => OnOperationFinished(item),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void OnOperationFinished(DownloadItem item)
    {
        if (_active.TryRemove(item.Id, out _))
        {
            if (item.Status == DownloadStatus.Completed)
            {
                ItemCompleted?.Invoke(this, item);
            }
            else if (item.Status == DownloadStatus.Failed)
            {
                ItemFailed?.Invoke(this, item);
            }
        }

        Pump();

        if (_hasEverRan && _active.IsEmpty && _pending.IsEmpty)
        {
            _hasEverRan = false;
            AllCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Pump()
    {
        lock (_pumpGate)
        {
            while (!_queueStopped && _active.Count < _maxConcurrent && _pending.TryPeek(out var nextId))
            {
                _pending.TryDequeue(out _);

                if (_items.TryGetValue(nextId, out var item) &&
                    item.Status is DownloadStatus.Queued or DownloadStatus.Paused &&
                    !_active.ContainsKey(nextId))
                {
                    item.Status = DownloadStatus.Queued;
                    StartOperation(item);
                }
            }
        }
    }

    private void OnItemChanged(DownloadItem item) => ItemChanged?.Invoke(item);

    private void RemovePending(Guid id)
    {
        // ConcurrentQueue cannot remove arbitrary items; drain and re-enqueue instead.
        if (_pending.IsEmpty || !_pending.Contains(id))
        {
            return;
        }

        var drained = new List<Guid>();

        while (_pending.TryDequeue(out var current))
        {
            if (current != id)
            {
                drained.Add(current);
            }
        }

        foreach (var kept in drained)
        {
            _pending.Enqueue(kept);
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static HttpClient CreateHttpClient(AppSettings? settings)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            ConnectTimeout = TimeSpan.FromSeconds(Math.Clamp(settings?.NetworkTimeoutSeconds ?? 20, 5, 120))
        };

        if (settings is not null)
        {
            switch (settings.ProxyType)
            {
                case ProxyType.Direct:
                    handler.UseProxy = false;
                    handler.Proxy = null;
                    break;

                case ProxyType.System:
                    handler.UseProxy = true;
                    handler.Proxy = System.Net.WebRequest.GetSystemWebProxy();
                    break;

                case ProxyType.Http:
                    if (!string.IsNullOrWhiteSpace(settings.ProxyHost))
                    {
                        var proxy = new System.Net.WebProxy(settings.ProxyHost, settings.ProxyPort)
                        {
                            BypassProxyOnLocal = settings.BypassProxyForLocal
                        };
                        if (!string.IsNullOrWhiteSpace(settings.ProxyUsername))
                        {
                            proxy.Credentials = new System.Net.NetworkCredential(settings.ProxyUsername, settings.ProxyPassword);
                        }
                        handler.UseProxy = true;
                        handler.Proxy = proxy;
                    }
                    break;

                case ProxyType.Socks5:
                    if (!string.IsNullOrWhiteSpace(settings.ProxyHost))
                    {
                        var proxy = new System.Net.WebProxy($"socks5://{settings.ProxyHost}:{settings.ProxyPort}")
                        {
                            BypassProxyOnLocal = settings.BypassProxyForLocal
                        };
                        if (!string.IsNullOrWhiteSpace(settings.ProxyUsername))
                        {
                            proxy.Credentials = new System.Net.NetworkCredential(settings.ProxyUsername, settings.ProxyPassword);
                        }
                        handler.UseProxy = true;
                        handler.Proxy = proxy;
                    }
                    break;
            }
        }

        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>True for magnet links and for sources that point at a .torrent file.</summary>
    public static bool IsTorrentSource(DownloadItem item)
    {
        if (item.IsTorrent)
        {
            return true;
        }

        var url = item.Url.Trim();

        if (url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var withoutQuery = url.Split('?', '#')[0];
        return withoutQuery.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase);
    }

    public static string ResolveUserAgent(AppSettings? settings, string defaultUserAgent)
    {
        if (settings == null)
        {
            return defaultUserAgent;
        }

        return settings.UserAgentPreset switch
        {
            "Chrome" => "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
            "Firefox" => "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0",
            "Edge" => "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
            "IDM" => "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Internet Download Manager/6.42",
            "Custom" => !string.IsNullOrWhiteSpace(settings.CustomUserAgent) ? settings.CustomUserAgent : defaultUserAgent,
            _ => defaultUserAgent
        };
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
