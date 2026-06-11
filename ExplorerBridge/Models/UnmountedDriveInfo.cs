using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class UnmountedDriveInfo
{
    [JsonPropertyName("volume_name")]
    public string VolumeName { get; set; } = string.Empty;

    [JsonPropertyName("preferred_drive_letter")]
    public string PreferredDriveLetter { get; set; } = string.Empty;

    [JsonPropertyName("volume_label")]
    public string VolumeLabel { get; set; } = string.Empty;

    [JsonPropertyName("file_system")]
    public string FileSystem { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("unmounted_date_time")]
    public DateTimeOffset UnmountedDateTime { get; set; } = DateTimeOffset.Now;

    [JsonIgnore]
    public string MountText => string.IsNullOrWhiteSpace(PreferredDriveLetter)
        ? "Mount"
        : $"Mount {PreferredDriveLetter}";
}
