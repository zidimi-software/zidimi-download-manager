using System.Text.Json;
using System.Text.Json.Serialization;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>Atomic JSON persistence for the download list (enables resume across restarts).</summary>
public sealed class DownloadStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public DownloadStore()
    {
        AppPaths.EnsureRoot();
        _filePath = AppPaths.DownloadsFile;
    }

    public async Task<List<DownloadItem>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        try
        {
            await using var stream = new FileStream(
                _filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            var items = await JsonSerializer.DeserializeAsync<List<DownloadItem>>(
                stream,
                JsonOptions,
                cancellationToken).ConfigureAwait(false);

            return items ?? [];
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return [];
        }
    }

    public async Task SaveAsync(IReadOnlyList<DownloadItem> items, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var tempPath = _filePath + ".tmp";

            await using (var stream = new FileStream(
                tempPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, items, JsonOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch (IOException)
        {
            // Disk or sharing problems must never crash the UI loop; next save retries.
        }
        finally
        {
            _gate.Release();
        }
    }
}
