using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class ProjectWorkspace
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("paths")]
    public List<ProjectPathEntry> Paths { get; set; } = [];

    [JsonPropertyName("created_date_time")]
    public DateTimeOffset CreatedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonPropertyName("last_used_date_time")]
    public DateTimeOffset? LastUsedDateTime { get; set; }
}
