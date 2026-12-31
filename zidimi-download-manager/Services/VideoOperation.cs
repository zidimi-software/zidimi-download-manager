using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>Runs yt-dlp for a detected web-video page (YouTube, Vimeo…).</summary>
public sealed class VideoOperation : IDownloadOperation
{
    private static readonly Regex ProgressRegex = new(
        @"\[download\]\s+(\d+(?:\.\d+)?)%(?:\s+of\s+~?\s*([\d.]+)\s*(\w+))?(?:\s+at\s+([\d.]+)\s*(\w+)/s)?",
        RegexOptions.Compiled);

    private readonly Action<DownloadItem> _changed;
    private readonly CancellationTokenSource _cts = new();
    private Process? _process;

    public VideoOperation(DownloadItem item, Action<DownloadItem> changed)
    {
        Item = item;
        _changed = changed;
    }

    public DownloadItem Item { get; }

    public Task RunTask { get; private set; } = Task.CompletedTask;

    public void Start() => RunTask = Task.Run(RunAsync);

    public void Pause()
    {
        try
        {
            _cts.Cancel();
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Already gone.
        }
    }

    private async Task RunAsync()
    {
        var ytDlp = FindYtDlp();

        if (ytDlp is null)
        {
            Item.Status = DownloadStatus.Failed;
            Item.ErrorMessage = "yt-dlp not found. Install yt-dlp and add it to PATH.";
            _changed(Item);
            return;
        }

        Directory.CreateDirectory(Item.FolderPath);
        var baseName = Path.GetFileNameWithoutExtension(Item.FileName);
        var selector = string.IsNullOrWhiteSpace(Item.VideoFormatSelector) ? "best" : Item.VideoFormatSelector!;
        var args = $"-c --no-playlist --newline --merge-output-format mp4 -f \"{selector}\" " +
                   $"-o \"{Path.Combine(Item.FolderPath, baseName)}.%(ext)s\" \"{Item.Url}\"";

        try
        {
            _process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ytDlp,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            _process.Start();
            Item.Status = DownloadStatus.Downloading;

            while (await _process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                ApplyProgress(line);
            }

            await _process.WaitForExitAsync(_cts.Token).ConfigureAwait(false);

            if (_cts.IsCancellationRequested)
            {
                Item.Status = DownloadStatus.Paused;
                Item.CurrentSpeedBytesPerSecond = 0;
                _changed(Item);
                return;
            }

            if (_process.ExitCode != 0)
            {
                Item.Status = DownloadStatus.Failed;
                Item.ErrorMessage = $"yt-dlp exited with code {_process.ExitCode}.";
                _changed(Item);
                return;
            }

            FinalizeOutput(baseName);
        }
        catch (OperationCanceledException)
        {
            Item.Status = DownloadStatus.Paused;
            Item.CurrentSpeedBytesPerSecond = 0;
            _changed(Item);
        }
        catch (Exception exception)
        {
            Item.Status = DownloadStatus.Failed;
            Item.ErrorMessage = exception.Message;
            _changed(Item);
        }
    }

    private void ApplyProgress(string line)
    {
        var match = ProgressRegex.Match(line);
        if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
        {
            return;
        }

        var total = ParseBytes(match.Groups[2].Value, match.Groups[3].Value);
        if (total > 0)
        {
            Item.TotalBytes = total;
            Item.DownloadedBytes = (long)(total * Math.Clamp(percent / 100d, 0d, 1d));
        }

        var speed = ParseBytes(match.Groups[4].Value, match.Groups[5].Value);
        Item.CurrentSpeedBytesPerSecond = speed;
        _changed(Item);
    }

    private void FinalizeOutput(string baseName)
    {
        try
        {
            var output = Directory.EnumerateFiles(Item.FolderPath, baseName + ".*")
                .Where(path => !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase))
                .Where(path => !path.EndsWith(".zidimi-part", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (output is not null && !string.Equals(output, Item.FullFilePath, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(Item.FullFilePath))
                {
                    File.Delete(Item.FullFilePath);
                }

                File.Move(output, Item.FullFilePath);
            }

            var length = File.Exists(Item.FullFilePath) ? new FileInfo(Item.FullFilePath).Length : 0;
            Item.TotalBytes = length;
            Item.DownloadedBytes = length;
            Item.SpeedLimitEnabled = false;
            Item.CurrentSpeedBytesPerSecond = 0;
            Item.Status = DownloadStatus.Completed;
            Item.CompletedAtUtc = DateTime.UtcNow;
            _changed(Item);
        }
        catch (Exception exception)
        {
            Item.Status = DownloadStatus.Failed;
            Item.ErrorMessage = exception.Message;
            _changed(Item);
        }
    }

    private static string? FindYtDlp()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "yt-dlp.exe");
        if (File.Exists(local))
        {
            return local;
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in new[] { "yt-dlp.exe", "yt-dlp" })
            {
                try
                {
                    var candidate = Path.Combine(dir.Trim(), name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                }
            }
        }

        return null;
    }

    private static long ParseBytes(string number, string unit)
    {
        if (string.IsNullOrWhiteSpace(number) ||
            !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return 0;
        }

        return unit.ToUpperInvariant() switch
        {
            "KIB" or "KB" => (long)(value * 1024),
            "MIB" or "MB" => (long)(value * 1024 * 1024),
            "GIB" or "GB" => (long)(value * 1024 * 1024 * 1024),
            _ => (long)value
        };
    }
}
