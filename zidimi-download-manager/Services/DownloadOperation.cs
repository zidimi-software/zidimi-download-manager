using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Lifecycle of a single download: probe the server, plan HTTP range segments,
/// stream them in parallel into a partial file, then move it to its final name.
/// State required to resume lives on <see cref="DownloadItem"/> so a restart of
/// the application can pick up where the previous run stopped.
/// </summary>
public sealed class DownloadOperation : IDownloadOperation
{
    private const int ReadBufferSize = 256 * 1024;
    private const long MinSegmentSize = 1024 * 1024;
    private const int MaxSegments = 32;
    private const int MaxSegmentRetries = 3;
    private const int ProgressIntervalMs = 120;

    private readonly DownloadItem _item;
    private readonly HttpClient _http;
    private readonly SpeedLimiter _limiter;
    private readonly Action<DownloadItem> _onChanged;
    private readonly string _defaultUserAgent;
    private readonly int _defaultSegments;

    private CancellationTokenSource _cts = new();
    private readonly object _sync = new();
    private DateTime _lastNotifyUtc = DateTime.UtcNow;
    private long _lastNotifyBytes;
    private double _lastSpeed;
    private DateTime _activeStartedUtc;
    private bool _restartRequested;

    private readonly AppSettings? _settings;
    private readonly long _minSegmentSize;
    private readonly int _maxRetries;
    private readonly int _retryDelaySeconds;
    private readonly FileConflictAction _conflictAction;
    private readonly bool _preallocate;

    public DownloadOperation(
        DownloadItem item,
        HttpClient http,
        SpeedLimiter limiter,
        string defaultUserAgent,
        int defaultSegments,
        Action<DownloadItem> onChanged,
        AppSettings? settings = null)
    {
        _item = item;
        _http = http;
        _limiter = limiter;
        _defaultUserAgent = defaultUserAgent;
        _defaultSegments = Math.Clamp(defaultSegments, 1, MaxSegments);
        _onChanged = onChanged;
        _settings = settings;

        _minSegmentSize = Math.Max(256 * 1024, (settings?.MinSegmentSizeMB ?? 1) * 1024 * 1024L);
        _maxRetries = Math.Clamp(settings?.MaxRetries ?? 5, 1, 20);
        _retryDelaySeconds = Math.Clamp(settings?.RetryIntervalSeconds ?? 3, 1, 30);
        _conflictAction = settings?.ConflictAction ?? FileConflictAction.AutoRename;
        _preallocate = settings?.PreallocateDiskSpace ?? true;
    }

    public Guid ItemId => _item.Id;

    public DownloadItem Item => _item;

    public bool IsActive { get; private set; }

    public Task RunTask { get; private set; } = Task.CompletedTask;

    public void Pause()
    {
        lock (_sync)
        {
            _item.Status = DownloadStatus.Paused;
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
        _restartRequested = false;
        _activeStartedUtc = DateTime.UtcNow;
        _lastNotifyUtc = _activeStartedUtc;
        _lastNotifyBytes = SumDownloaded();
        _lastSpeed = 0;

        try
        {
            SetStatus(DownloadStatus.Downloading);

            var resume = _item.Segments.Count > 0 && File.Exists(_item.PartialFilePath);

            if (!resume)
            {
                ResetProgress();
                await ProbeAsync(token).ConfigureAwait(false);
                PlanSegments();
                AllocatePartialFile();
            }

            await DownloadSegmentsAsync(resume, token).ConfigureAwait(false);
            await FinalizeAsync(token).ConfigureAwait(false);

            SetStatus(DownloadStatus.Completed);
            _item.CompletedAtUtc = DateTime.UtcNow;
            _item.ErrorMessage = null;
            Notify(force: true);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // Cancellation usually surfaces as OperationCanceledException, but can
            // race the transport layer and appear as a socket error instead. Either
            // way the download is parked, not failed, and stays resumable.
            SetStatus(_item.Status == DownloadStatus.Deleted
                ? DownloadStatus.Deleted
                : DownloadStatus.Paused);
            _item.CurrentSpeedBytesPerSecond = 0;
            Notify(force: true);
        }
        catch (Exception exception)
        {
            var inner = exception.InnerException?.Message;

            _item.ErrorMessage = string.IsNullOrEmpty(inner)
                ? exception.Message
                : $"{exception.Message} ({inner})";

            SetStatus(DownloadStatus.Failed);
            _item.CurrentSpeedBytesPerSecond = 0;
            Notify(force: true);
        }
        finally
        {
            IsActive = false;
        }
    }

    private void SetStatus(DownloadStatus status) => _item.Status = status;

    private void ResetProgress()
    {
        _item.Segments.Clear();
        _item.DownloadedBytes = 0;
        _item.TotalBytes = -1;
        _item.IsRangeSupported = false;
        _item.SegmentCount = 0;
        _item.CurrentSpeedBytesPerSecond = 0;
    }

    // ---------------------------------------------------------------- probe

    private async Task ProbeAsync(CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _item.Url);
        request.Headers.Range = new RangeHeaderValue(0, 0);
        ApplyHeaders(request);

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);

        EnsureSuccess(response);

        _item.ETag = response.Headers.ETag?.Tag;
        _item.LastModifiedUtc = response.Content.Headers.LastModified?.UtcDateTime.ToString("O");

        var dispositionName = ExtractDispositionName(response.Content);
        var total = -1L;

        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            var range = response.Content.Headers.ContentRange;

            if (range?.HasLength == true && range.Length.HasValue)
            {
                total = range.Length.Value;
            }

            _item.IsRangeSupported = total > 0;
        }
        else
        {
            total = response.Content.Headers.ContentLength ?? -1;
            _item.IsRangeSupported = response.Headers.AcceptRanges.Contains("bytes") && total > 0;
        }

        _item.TotalBytes = total;

        if (_item.Segments.Count == 0)
        {
            // A name typed in the Add dialog wins; otherwise derive it from the
            // server's Content-Disposition or the URL.
            var urlName = ExtractUrlName(_item.Url);
            var candidate = string.IsNullOrWhiteSpace(_item.FileName)
                ? FirstNonEmpty(dispositionName, urlName, "download")
                : _item.FileName;
            _item.FileName = FindUniquePath(_item.FolderPath, SanitizeFileName(candidate));
            _item.Category = CategoryResolver.FromFileName(_item.FileName);
        }
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new HttpRequestException(
            $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}".Trim(),
            null,
            response.StatusCode);
    }

    private static string? ExtractDispositionName(HttpContent content)
    {
        try
        {
            var disposition = content.Headers.ContentDisposition;

            if (disposition is null)
            {
                return null;
            }

            var name = disposition.FileNameStar ?? disposition.FileName;

            return string.IsNullOrWhiteSpace(name) ? null : name.Trim('"');
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? ExtractUrlName(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var lastSegment = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault();

        if (string.IsNullOrEmpty(lastSegment))
        {
            return null;
        }

        try
        {
            return Uri.UnescapeDataString(lastSegment);
        }
        catch (UriFormatException)
        {
            return lastSegment;
        }
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);

        foreach (var character in name)
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        var result = builder.ToString().Trim().TrimEnd('.');

        if (result.Length > 180)
        {
            var extension = Path.GetExtension(result);
            result = string.Concat(result.AsSpan(0, 180 - extension.Length), extension);
        }

        return result.Length == 0 ? "download" : result;
    }

    private string FindUniquePath(string folder, string fileName, string? ownPartialPath = null)
    {
        if (_conflictAction == FileConflictAction.Overwrite)
        {
            return fileName;
        }

        // A name is occupied by either its final file or an in-flight partial
        // download, so two concurrent downloads can never share a part file.
        // The caller's own partial never counts as an occupant (resume/finalize).
        static bool IsOccupied(string folder, string fileName, string? ownPartial)
        {
            var final = Path.Combine(folder, fileName);

            if (File.Exists(final))
            {
                return true;
            }

            var partial = final + ".zidimi-part";

            return File.Exists(partial) &&
                !string.Equals(partial, ownPartial, StringComparison.OrdinalIgnoreCase);
        }

        if (!IsOccupied(folder, fileName, ownPartialPath))
        {
            return fileName;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);

        for (var index = 1; index < 1000; index++)
        {
            var candidate = $"{stem} ({index}){extension}";

            if (!IsOccupied(folder, candidate, ownPartialPath))
            {
                return candidate;
            }
        }

        return $"{stem} ({Guid.NewGuid():N}){extension}";
    }

    // ------------------------------------------------------------- segments

    private void PlanSegments()
    {
        if (!_item.IsRangeSupported || _item.TotalBytes <= 0)
        {
            _item.Segments = [new DownloadSegmentState()];
            _item.SegmentCount = 1;
            return;
        }

        var total = _item.TotalBytes;
        var desired = Math.Max(1, Math.Min(total / _minSegmentSize + 1, _defaultSegments));

        var segmentSize = Math.Max(total / desired, _minSegmentSize);
        var segments = new List<DownloadSegmentState>();
        var offset = 0L;

        while (offset < total)
        {
            var end = Math.Min(offset + segmentSize, total) - 1;
            segments.Add(new DownloadSegmentState { Start = offset, End = end, Position = offset });
            offset = end + 1;
        }

        _item.Segments = segments;
        _item.SegmentCount = segments.Count;
    }

    private void AllocatePartialFile()
    {
        if (_preallocate && _item.TotalBytes > 0 && !File.Exists(_item.PartialFilePath))
        {
            using var stream = new FileStream(
                _item.PartialFilePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.ReadWrite);
            stream.SetLength(_item.TotalBytes);
        }
    }

    private async Task DownloadSegmentsAsync(bool isResume, CancellationToken token)
    {
        var guard = !isResume;
        var tasks = _item.Segments.Select(segment =>
            DownloadSegmentAsync(segment, token, guard)).ToArray();

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (RestartRequiredException)
        {
            if (_restartRequested)
            {
                throw new HttpRequestException("Server no longer accepts range requests.");
            }

            _restartRequested = true;
            ResetProgress();
            DeletePartialFile();
            await ProbeAsync(token).ConfigureAwait(false);
            PlanSegments();
            AllocatePartialFile();
            await DownloadSegmentsAsync(isResume: false, token).ConfigureAwait(false);
        }
    }

    private async Task DownloadSegmentAsync(
        DownloadSegmentState segment,
        CancellationToken token,
        bool allowRestartGuard)
    {
        var attempt = 0;

        while (true)
        {
            try
            {
                await DownloadSegmentRangeAsync(segment, token, allowRestartGuard)
                    .ConfigureAwait(false);
                return;
            }
            catch (Exception exception)
                when (attempt < _maxRetries &&
                      !token.IsCancellationRequested &&
                      exception is not RestartRequiredException &&
                      exception is HttpRequestException or IOException)
            {
                // Servers and middle boxes drop individual connections routinely;
                // a failed segment resumes from its saved position instead of
                // discarding the whole download.
                attempt++;
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, _retryDelaySeconds * attempt)), token)
                    .ConfigureAwait(false);
            }
        }
    }

    private async Task DownloadSegmentRangeAsync(
        DownloadSegmentState segment,
        CancellationToken token,
        bool allowRestartGuard)
    {
        var isFirstPass = true;
        var throttle = _item.SpeedLimitEnabled && _item.SpeedLimitKBps > 0
            ? new SegmentThrottle(_item.SpeedLimitKBps * 1024L / Math.Max(1, _item.Segments.Count))
            : null;

        while (segment.End < 0 || segment.Position <= segment.End)
        {
            token.ThrowIfCancellationRequested();

            var isRangedRequest = segment.End >= 0 || segment.Position > 0;

            using var request = new HttpRequestMessage(HttpMethod.Get, _item.Url);

            if (isRangedRequest)
            {
                request.Headers.Range = segment.End >= 0
                    ? new RangeHeaderValue(segment.Position, segment.End)
                    : new RangeHeaderValue(segment.Position, null);
            }

            ApplyHeaders(request);

            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);

            if (allowRestartGuard && isFirstPass)
            {
                ValidateContinuity(response);
            }

            isFirstPass = false;

            EnsureSuccess(response);

            if (isRangedRequest &&
                response.StatusCode != HttpStatusCode.PartialContent &&
                segment.Position > 0)
            {
                throw new RestartRequiredException();
            }

            await using var stream = await response.Content
                .ReadAsStreamAsync(token)
                .ConfigureAwait(false);

            await using var file = new FileStream(
                _item.PartialFilePath,
                FileMode.OpenOrCreate,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete,
                ReadBufferSize,
                useAsync: true);

            file.Seek(segment.Position, SeekOrigin.Begin);

            var buffer = new byte[ReadBufferSize];
            int read;

            while ((read = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                await _limiter.WaitAsync(read, token).ConfigureAwait(false);
                if (throttle is not null)
                {
                    await throttle.WaitAsync(read, token).ConfigureAwait(false);
                }

                await file.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                segment.Position += read;
                Notify(force: false);

                if (segment.End >= 0 && segment.Position > segment.End)
                {
                    break;
                }
            }

            if (segment.End < 0)
            {
                break;
            }
        }

        Notify(force: false);
    }

    private void ValidateContinuity(HttpResponseMessage response)
    {
        if (string.IsNullOrEmpty(_item.ETag))
        {
            return;
        }

        var etag = response.Headers.ETag?.Tag;

        if (!string.IsNullOrEmpty(etag) &&
            !string.Equals(etag, _item.ETag, StringComparison.Ordinal))
        {
            throw new RestartRequiredException();
        }
    }

    private void ApplyHeaders(HttpRequestMessage request)
    {
        var userAgent = string.IsNullOrWhiteSpace(_item.UserAgent)
            ? _defaultUserAgent
            : _item.UserAgent!;

        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            request.Headers.UserAgent.ParseAdd(userAgent);
        }

        if (!string.IsNullOrWhiteSpace(_item.Token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _item.Token);
        }
        else if (!string.IsNullOrWhiteSpace(_item.Username))
        {
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{_item.Username}:{_item.Password}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        }
    }

    // ------------------------------------------------------------ finalize

    private async Task FinalizeAsync(CancellationToken token)
    {
        // All segment writers have completed and disposed their streams (Task.WhenAll),
        // so the partial file is safe to rename.

        if (!File.Exists(_item.PartialFilePath))
        {
            File.Create(_item.PartialFilePath).Dispose();
        }

        token.ThrowIfCancellationRequested();

        var finalName = FindUniquePath(_item.FolderPath, _item.FileName, _item.PartialFilePath);

        if (!string.Equals(finalName, _item.FileName, StringComparison.OrdinalIgnoreCase))
        {
            _item.FileName = finalName;
        }

        File.Move(_item.PartialFilePath, _item.FullFilePath, overwrite: _conflictAction == FileConflictAction.Overwrite);
        _item.Segments.Clear();
        _item.SegmentCount = 0;
        _item.CurrentSpeedBytesPerSecond = 0;

        if (_item.TotalBytes < 0)
        {
            _item.TotalBytes = new FileInfo(_item.FullFilePath).Length;
        }

        _item.DownloadedBytes = _item.TotalBytes;

        if ((_settings?.EnableAntivirusScan == true || _item.ScanAfterDownload) &&
            !string.IsNullOrWhiteSpace(_settings?.AntivirusProgramPath))
        {
            SystemAutomationService.RunAntivirus(_settings.AntivirusProgramPath, _settings.AntivirusArguments, _item.FullFilePath);
        }
    }

    private void DeletePartialFile()
    {
        try
        {
            if (File.Exists(_item.PartialFilePath))
            {
                File.Delete(_item.PartialFilePath);
            }
        }
        catch (IOException)
        {
        }
    }

    // ------------------------------------------------------------- progress

    private long SumDownloaded()
    {
        lock (_sync)
        {
            long sum = 0;

            foreach (var segment in _item.Segments)
            {
                var length = segment.End >= 0 ? segment.End - segment.Start + 1 : -1;
                var done = length >= 0
                    ? Math.Min(segment.Position - segment.Start, length)
                    : segment.Position - segment.Start;

                if (done > 0)
                {
                    sum += done;
                }
            }

            return sum;
        }
    }

    private void Notify(bool force)
    {
        var now = DateTime.UtcNow;

        lock (_sync)
        {
            if (!force && (now - _lastNotifyUtc).TotalMilliseconds < ProgressIntervalMs)
            {
                return;
            }

            var downloaded = _item.Status == DownloadStatus.Completed
                ? Math.Max(_item.TotalBytes, 0)
                : SumDownloaded();
            var seconds = (now - _lastNotifyUtc).TotalSeconds;

            if (seconds >= 0.05)
            {
                var instant = (downloaded - _lastNotifyBytes) / seconds;
                _item.CurrentSpeedBytesPerSecond = _lastSpeed <= 0
                    ? instant
                    : instant * 0.6 + _lastSpeed * 0.4;
                _lastSpeed = _item.CurrentSpeedBytesPerSecond;
                _item.ActiveSeconds += seconds;
            }

            _item.DownloadedBytes = downloaded;
            _lastNotifyBytes = downloaded;
            _lastNotifyUtc = now;
        }

        _onChanged(_item);
    }

    /// <summary>Per-download speed limit (Detail window), shared by the item's segments.</summary>
    private sealed class SegmentThrottle
    {
        private readonly long _bytesPerSecond;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _sent;

        public SegmentThrottle(long bytesPerSecond)
        {
            _bytesPerSecond = Math.Max(1024, bytesPerSecond);
        }

        public async ValueTask WaitAsync(int bytes, CancellationToken token)
        {
            _sent += bytes;
            var expectedMs = _sent * 1000d / _bytesPerSecond;
            var delay = expectedMs - _clock.Elapsed.TotalMilliseconds;
            if (delay >= 10)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(delay, 1000d)), token).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Server state no longer matches local state; the download must restart cleanly.</summary>
    private sealed class RestartRequiredException : Exception
    {
    }
}
