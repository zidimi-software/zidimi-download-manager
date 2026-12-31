using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zidimi.DownloadManager.Models;

/// <summary>Legacy queue ids kept so old settings and downloads still load.</summary>
public enum DownloadQueue
{
    Main,
    Night
}

/// <summary>Action to run after all downloads of a queue finish.</summary>
public enum QueueAfterAction
{
    None,
    Sleep,
    Hibernate,
    Shutdown,
    Lock,
    ExitApp,
    RunCommand,
    Sound
}

/// <summary>Reads a queue id from old numeric enum values or from string ids.</summary>
public sealed class QueueIdJsonConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number))
        {
            return number == (int)DownloadQueue.Night ? "night" : "main";
        }

        var value = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;

        if (string.IsNullOrWhiteSpace(value) ||
            value.Equals("Main", StringComparison.OrdinalIgnoreCase))
        {
            return "main";
        }

        if (value.Equals("Night", StringComparison.OrdinalIgnoreCase))
        {
            return "night";
        }

        return value.Trim();
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(string.IsNullOrWhiteSpace(value) ? "main" : value);
}
