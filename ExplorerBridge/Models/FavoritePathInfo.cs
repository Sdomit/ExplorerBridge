using System.IO;
using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class FavoritePathInfo
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("added_date_time")]
    public DateTimeOffset AddedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonPropertyName("last_used_date_time")]
    public DateTimeOffset? LastUsedDateTime { get; set; }

    [JsonIgnore]
    public bool Exists => Directory.Exists(Path);

    [JsonIgnore]
    public string MenuLabel => string.IsNullOrWhiteSpace(DisplayName) ? Path : DisplayName;
}
