namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Shared token-bucket rate limiter used to cap the combined speed of all
/// active segment readers. A limit of zero disables throttling.
/// </summary>
public sealed class SpeedLimiter
{
    private long _limitBytesPerSecond;
    private double _availableTokens;
    private long _lastRefillTicks = DateTime.UtcNow.Ticks;
    private readonly object _gate = new();

    public void SetLimit(long bytesPerSecond)
    {
        lock (_gate)
        {
            _limitBytesPerSecond = Math.Max(0, bytesPerSecond);
            _availableTokens = _limitBytesPerSecond;
            _lastRefillTicks = DateTime.UtcNow.Ticks;
        }
    }

    public async ValueTask WaitAsync(int bytes, CancellationToken cancellationToken)
    {
        while (true)
        {
            long delayMilliseconds;

            lock (_gate)
            {
                if (_limitBytesPerSecond <= 0)
                {
                    return;
                }

                Refill();

                if (_availableTokens >= bytes)
                {
                    _availableTokens -= bytes;
                    return;
                }

                var deficit = bytes - _availableTokens;
                delayMilliseconds = Math.Clamp(
                    (long)(deficit / _limitBytesPerSecond * 1000d),
                    10,
                    250);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(delayMilliseconds), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private void Refill()
    {
        var now = DateTime.UtcNow.Ticks;
        var elapsedSeconds = (now - _lastRefillTicks) / (double)TimeSpan.TicksPerSecond;

        if (elapsedSeconds <= 0)
        {
            return;
        }

        _availableTokens = Math.Min(
            _availableTokens + elapsedSeconds * _limitBytesPerSecond,
            _limitBytesPerSecond);
        _lastRefillTicks = now;
    }
}
