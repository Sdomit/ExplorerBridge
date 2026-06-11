using System.IO;
using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class ProjectPathEntry
{
    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("added_date_time")]
    public DateTimeOffset AddedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonIgnore]
    public bool Exists => Directory.Exists(Path);

    [JsonIgnore]
    public string DisplayLabel => string.IsNullOrWhiteSpace(Label) ? Path : Label;
}
