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

    public double FreePercentage =>
        TotalSizeBytes <= 0 ? 0 : Math.Round((double)FreeSpaceBytes / TotalSizeBytes * 100, 1);

    public string DisplayName =>
        string.IsNullOrWhiteSpace(VolumeLabel) ? RootPath : $"{DriveLetter} {VolumeLabel}";

    public string TotalSizeText => ByteFormatter.Format(TotalSizeBytes);

    public string FreeSpaceText => ByteFormatter.Format(FreeSpaceBytes);

    public string DriveTypeText => DriveType.ToString();
}
