using System.Text.Json;
using System.Text.RegularExpressions;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>Detects web-video pages (YouTube, Vimeo) and reads title, duration, thumbnail and qualities.</summary>
public static class VideoDetector
{
    private static readonly Regex LengthRegex = new("\"lengthSeconds\"\\s*:\\s*\"(\\d+)\"", RegexOptions.Compiled);
    private static readonly Regex QualityRegex = new("\"qualityLabel\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex VimeoIdRegex = new(@"(?:vimeo\.com/(?:video/)?)(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex YouTubeIdRegex = new(@"(?:youtube\.com/(?:watch\?(?:.*&)?v=|shorts/|embed/|live/)|youtu\.be/)([A-Za-z0-9_-]{6,})", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] StandardHeights = ["2160", "1440", "1080", "720", "480", "360"];

    public static bool TryParse(string? rawUrl, out string site, out string videoId)
    {
        site = string.Empty;
        videoId = string.Empty;

        if (string.IsNullOrWhiteSpace(rawUrl) || !Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();

        if (host is "youtu.be" || host.EndsWith("youtube.com", StringComparison.Ordinal))
        {
            var match = YouTubeIdRegex.Match(rawUrl);
            if (match.Success)
            {
                site = "YouTube";
                videoId = match.Groups[1].Value;
                return true;
            }
        }
        else if (host.EndsWith("vimeo.com", StringComparison.Ordinal))
        {
            var match = VimeoIdRegex.Match(rawUrl);
            if (match.Success)
            {
                site = "Vimeo";
                videoId = match.Groups[1].Value;
                return true;
            }
        }

        return false;
    }

    public static async Task<VideoInfo?> DetectAsync(string rawUrl, HttpClient http, CancellationToken cancellationToken)
    {
        if (!TryParse(rawUrl, out var site, out var id))
        {
            return null;
        }

        try
        {
            return site == "YouTube"
                ? await DetectYouTubeAsync(id, http, cancellationToken).ConfigureAwait(false)
                : await DetectVimeoAsync(id, rawUrl, http, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<VideoInfo?> DetectYouTubeAsync(string id, HttpClient http, CancellationToken token)
    {
        var pageUrl = $"https://www.youtube.com/watch?v={id}";
        var info = new VideoInfo { Site = "YouTube", Title = "YouTube video " + id };

        using (var oembed = await http.GetAsync(
                   $"https://www.youtube.com/oembed?url={Uri.EscapeDataString(pageUrl)}&format=json", token).ConfigureAwait(false))
        {
            if (oembed.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await oembed.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("title", out var title)) info.Title = title.GetString() ?? info.Title;
                if (doc.RootElement.TryGetProperty("author_name", out var author)) info.Author = author.GetString() ?? string.Empty;
                if (doc.RootElement.TryGetProperty("thumbnail_url", out var thumb)) info.ThumbnailUrl = thumb.GetString();
            }
        }

        try
        {
            using var page = await http.GetAsync(pageUrl, token).ConfigureAwait(false);
            var html = await page.Content.ReadAsStringAsync(token).ConfigureAwait(false);

            var length = LengthRegex.Match(html);
            if (length.Success && int.TryParse(length.Groups[1].Value, out var seconds)) info.DurationSeconds = seconds;

            var heights = new SortedSet<int>();
            foreach (Match match in QualityRegex.Matches(html))
            {
                var height = Regex.Match(match.Groups[1].Value, @"^(\d+)p");
                if (height.Success && int.TryParse(height.Groups[1].Value, out var h) && h is >= 144 and <= 4320)
                {
                    heights.Add(h);
                }
            }

            foreach (var height in heights.Reverse())
            {
                info.Qualities.Add(new VideoQuality(
                    $"MP4 · {height}p",
                    $"bestvideo[height<={height}]+bestaudio/best[height<={height}]/best",
                    false));
            }
        }
        catch
        {
            // Page scraping is best effort; fall back to the standard list below.
        }

        AddFallbackQualities(info);
        return info;
    }

    private static async Task<VideoInfo?> DetectVimeoAsync(string id, string rawUrl, HttpClient http, CancellationToken token)
    {
        var pageUrl = $"https://vimeo.com/{id}";
        var info = new VideoInfo { Site = "Vimeo", Title = "Vimeo video " + id };

        using var oembed = await http.GetAsync(
            $"https://vimeo.com/api/oembed.json?url={Uri.EscapeDataString(pageUrl)}", token).ConfigureAwait(false);

        if (!oembed.IsSuccessStatusCode)
        {
            return null;
        }

        using var doc = JsonDocument.Parse(await oembed.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        var root = doc.RootElement;
        if (root.TryGetProperty("title", out var title)) info.Title = title.GetString() ?? info.Title;
        if (root.TryGetProperty("author_name", out var author)) info.Author = author.GetString() ?? string.Empty;
        if (root.TryGetProperty("duration", out var duration)) info.DurationSeconds = duration.GetInt32();
        if (root.TryGetProperty("thumbnail_url", out var thumb)) info.ThumbnailUrl = thumb.GetString();

        AddFallbackQualities(info);
        return info;
    }

    private static void AddFallbackQualities(VideoInfo info)
    {
        if (info.Qualities.Count == 0)
        {
            foreach (var height in StandardHeights)
            {
                info.Qualities.Add(new VideoQuality(
                    $"MP4 · {height}p",
                    $"bestvideo[height<={height}]+bestaudio/best[height<={height}]/best",
                    false));
            }
        }

        info.Qualities.Add(new VideoQuality("Âm thanh · MP3", "bestaudio/best", true));
    }
}
