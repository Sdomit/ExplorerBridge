using System.IO;
using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class RecentPathInfo
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("last_used_date_time")]
    public DateTimeOffset LastUsedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonPropertyName("source")]
    public string Source { get; set; } = RecentPathSources.Manual;

    [JsonIgnore]
    public bool Exists => Directory.Exists(Path);
}
