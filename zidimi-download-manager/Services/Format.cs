using Zidimi.Core.Formatting;

namespace Zidimi.DownloadManager.Services;

public static class Format
{
    public static string Bytes(long bytes) => ByteSizeFormatter.Format(bytes);

    public static string Speed(double bytesPerSecond) =>
        bytesPerSecond <= 0 ? string.Empty : $"{ByteSizeFormatter.Format((long)bytesPerSecond)}/s";

    /// <summary>Compact, culture-neutral duration: mm:ss or h:mm:ss.</summary>
    public static string Duration(double totalSeconds)
    {
        if (totalSeconds < 0 || double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds))
        {
            return "--:--";
        }

        var seconds = (long)Math.Round(totalSeconds);
        var hours = seconds / 3600;
        var minutes = seconds % 3600 / 60;
        var secs = seconds % 60;

        return hours > 0
            ? $"{hours}:{minutes:D2}:{secs:D2}"
            : $"{minutes}:{secs:D2}";
    }

    public static string Clock(DateTime localTime) => localTime.ToString("HH:mm:ss");
}
