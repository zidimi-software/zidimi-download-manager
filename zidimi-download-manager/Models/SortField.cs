using System.Text.Json.Serialization;

namespace Zidimi.DownloadManager.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SortField
{
    Name,
    Size,
    AddedTime,
    Status,
    Speed,
    Progress,
    Remaining,
    SeedsPeers
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ThemeMode
{
    Light,
    Dark,
    Auto
}
