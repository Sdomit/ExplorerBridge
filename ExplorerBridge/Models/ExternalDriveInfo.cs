using System.IO;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.Models;

public sealed class ExternalDriveInfo
{
    public string DriveLetter { get; init; } = string.Empty;

    public string RootPath { get; init; } = string.Empty;

    public string VolumeLabel { get; init; } = string.Empty;

    public string FileSystem { get; init; } = string.Empty;

    public long TotalSizeBytes { get; init; }

    public long FreeSpaceBytes { get; init; }

    public string DetectedType { get; init; } = "Unknown External";

    public DriveType DriveType { get; init; } = DriveType.Unknown;

    public bool IsReady { get; init; }

    public string InterfaceType { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public bool IsFavorite { get; set; }

    public string Alias { get; set; } = string.Empty;

    public double FreePercentage =>
        TotalSizeBytes <= 0 ? 0 : Math.Round((double)FreeSpaceBytes / TotalSizeBytes * 100, 1);

    public double UsedPercentage =>
        TotalSizeBytes <= 0 ? 0 : Math.Round((double)(TotalSizeBytes - FreeSpaceBytes) / TotalSizeBytes * 100, 1);

    public string DisplayName =>
        !string.IsNullOrWhiteSpace(Alias)
            ? Alias
            : string.IsNullOrWhiteSpace(VolumeLabel)
                ? RootPath
                : $"{DriveLetter} {VolumeLabel}";

    public string SecondaryDisplayName =>
        string.IsNullOrWhiteSpace(VolumeLabel) ? RootPath : $"{DriveLetter} {VolumeLabel}";

    public string TotalSizeText => ByteFormatter.Format(TotalSizeBytes);

    public string FreeSpaceText => ByteFormatter.Format(FreeSpaceBytes);

    public string DriveTypeText => DriveType.ToString();

    public string FavoriteText => IsFavorite ? "Unpin" : "Pin";

    public string DeviceCategory => ClassifyDeviceCategory(DetectedType, InterfaceType, DriveType);

    public int DeviceCategorySortOrder => DeviceCategory switch
    {
        "HDD Drives" => 0,
        "USB Devices" => 1,
        _ => 2
    };

    public string CategoryBadgeText => DeviceCategory switch
    {
        "HDD Drives" => "HDD",
        "USB Devices" => "USB",
        _ => "Other"
    };

    public string CapacitySummary => $"{FreeSpaceText} free of {TotalSizeText}";

    public string StorageSummary
    {
        get
        {
            var parts = new[]
            {
                string.IsNullOrWhiteSpace(FileSystem) ? null : FileSystem,
                string.IsNullOrWhiteSpace(DriveTypeText) ? null : DriveTypeText,
                CapacitySummary
            };

            return string.Join(" • ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        }
    }

    public static string ClassifyDeviceCategory(string detectedType, string interfaceType, DriveType driveType)
    {
        if (!string.IsNullOrWhiteSpace(detectedType) &&
            detectedType.Contains("HDD", StringComparison.OrdinalIgnoreCase))
        {
            return "HDD Drives";
        }

        if ((!string.IsNullOrWhiteSpace(detectedType) &&
             detectedType.Contains("USB", StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(interfaceType) &&
             interfaceType.Contains("USB", StringComparison.OrdinalIgnoreCase)) ||
            driveType == DriveType.Removable)
        {
            return "USB Devices";
        }

        return "Other External Drives";
    }
}
