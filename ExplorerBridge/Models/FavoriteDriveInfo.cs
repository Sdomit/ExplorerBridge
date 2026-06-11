using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class FavoriteDriveInfo
{
    [JsonPropertyName("drive_letter")]
    public string DriveLetter { get; set; } = string.Empty;

    [JsonPropertyName("root_path")]
    public string RootPath { get; set; } = string.Empty;

    [JsonPropertyName("volume_label")]
    public string VolumeLabel { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("alias")]
    public string Alias { get; set; } = string.Empty;

    [JsonPropertyName("added_date_time")]
    public DateTimeOffset AddedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonPropertyName("last_seen_date_time")]
    public DateTimeOffset LastSeenDateTime { get; set; } = DateTimeOffset.Now;
}
