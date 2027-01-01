using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Shared contract for the browser-extension bridge: the browser spawns this
/// executable as a native-messaging host and every message is relayed to the
/// running GUI instance over a named pipe.
/// </summary>
public static class AppInterop
{
    public const string NativeHostName = "com.zidimi.downloadmanager";

    /// <summary>Named pipe used between host-mode processes and the GUI instance.</summary>
    public static readonly string PipeName = $"zidimi-dm-ipc-{Sanitize(Environment.UserName)}";

    public const string HostFlag = "--native-host";

    public const string HostOriginPrefix = "chrome-extension://";

    public static string AppVersion =>
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Browsers pass the extension origin (chrome-extension://…/) as argv.</summary>
    public static bool IsNativeHostInvocation(IReadOnlyList<string> args) =>
        args.Any(argument =>
            argument.Equals(HostFlag, StringComparison.OrdinalIgnoreCase) ||
            argument.StartsWith(HostOriginPrefix, StringComparison.OrdinalIgnoreCase));

    public static bool IsValidHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";

    private static string Sanitize(string value) =>
        new string(value.Select(character => char.IsLetterOrDigit(character) ? character : '-').ToArray());
}

public sealed class InteropRequest
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("referrer")]
    public string? Referrer { get; set; }

    [JsonPropertyName("pageUrl")]
    public string? PageUrl { get; set; }

    /// <summary>Optional destination folder override; the app default is used otherwise.</summary>
    [JsonPropertyName("folder")]
    public string? Folder { get; set; }

    /// <summary>Quality picked in the extension popup ("1080p", "720p", "480p" or "audio").</summary>
    [JsonPropertyName("quality")]
    public string? Quality { get; set; }

    /// <summary>Optional queue id (for example "night").</summary>
    [JsonPropertyName("queue")]
    public string? Queue { get; set; }
}

public sealed class InteropResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

/// <summary>Native-messaging framing: uint32 little-endian length + UTF-8 JSON.</summary>
public static class NativeMessagingFrame
{
    public const int MaxMessageBytes = 16 * 1024 * 1024;

    public static async Task<string?> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var header = new byte[4];

        for (var offset = 0; offset < header.Length;)
        {
            var read = await stream
                .ReadAsync(header.AsMemory(offset, header.Length - offset), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                return null;
            }

            offset += read;
        }

        var length = BitConverter.ToUInt32(header, 0);

        if (length == 0)
        {
            return string.Empty;
        }

        if (length > MaxMessageBytes)
        {
            return null;
        }

        var buffer = new byte[length];

        for (var offset = 0; offset < buffer.Length;)
        {
            var read = await stream
                .ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                return null;
            }

            offset += read;
        }

        return Encoding.UTF8.GetString(buffer);
    }

    public static async Task WriteAsync(Stream stream, string json, CancellationToken cancellationToken = default)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var header = BitConverter.GetBytes((uint)body.Length);

        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}

public static class InteropJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };
}
