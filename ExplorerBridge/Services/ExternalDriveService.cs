using System.IO;
using System.Management;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class ExternalDriveService
{
    private readonly LogService _logService;

    public ExternalDriveService(LogService logService)
    {
        _logService = logService;
    }

    public IReadOnlyList<ExternalDriveInfo> GetExternalDrives()
    {
        _logService.Info("Drive scan started");

        var diskMetadataByDriveLetter = GetDiskMetadataByDriveLetter();
        var drives = new List<ExternalDriveInfo>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!HasDriveLetter(drive))
            {
                continue;
            }

            var driveLetter = drive.Name[..2];
            diskMetadataByDriveLetter.TryGetValue(driveLetter, out var metadata);

            if (drive.DriveType == DriveType.Network)
            {
                continue;
            }

            var isExternal = metadata?.IsExternal == true || drive.DriveType == DriveType.Removable;
            if (!isExternal)
            {
                if (drive.DriveType == DriveType.Fixed)
                {
                    _logService.Info($"Drive skipped because internal: {driveLetter}");
                }

                continue;
            }

            if (!TryIsReady(drive))
            {
                continue;
            }

            var driveInfo = CreateDriveInfo(drive, metadata ?? DiskMetadata.UnknownExternal);
            drives.Add(driveInfo);
            _logService.Info($"Drive detected as external USB: {driveInfo.DriveLetter}");
        }

        return drives
            .OrderBy(drive => drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private Dictionary<string, DiskMetadata> GetDiskMetadataByDriveLetter()
    {
        var metadataByDriveLetter = new Dictionary<string, DiskMetadata>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, InterfaceType, PNPDeviceID, MediaType, Model FROM Win32_DiskDrive");

            foreach (ManagementObject disk in searcher.Get().Cast<ManagementObject>())
            {
                var metadata = DiskMetadata.FromDisk(disk);
                foreach (ManagementObject partition in disk.GetRelated("Win32_DiskPartition").Cast<ManagementObject>())
                {
                    foreach (ManagementObject logicalDisk in partition.GetRelated("Win32_LogicalDisk").Cast<ManagementObject>())
                    {
                        var logicalDriveId = GetString(logicalDisk, "DeviceID");
                        if (string.IsNullOrWhiteSpace(logicalDriveId))
                        {
                            continue;
                        }

                        metadataByDriveLetter[logicalDriveId] = metadata;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logService.Error("WMI drive mapping failed", ex);
        }

        return metadataByDriveLetter;
    }

    private static ExternalDriveInfo CreateDriveInfo(DriveInfo drive, DiskMetadata metadata)
    {
        var driveLetter = drive.Name[..2];
        return new ExternalDriveInfo
        {
            DriveLetter = driveLetter,
            RootPath = drive.Name,
            VolumeLabel = TryRead(() => drive.VolumeLabel, string.Empty),
            FileSystem = TryRead(() => drive.DriveFormat, string.Empty),
            TotalSizeBytes = TryRead(() => drive.TotalSize, 0L),
            FreeSpaceBytes = TryRead(() => drive.AvailableFreeSpace, 0L),
            DriveType = drive.DriveType,
            IsReady = true,
            InterfaceType = metadata.InterfaceType,
            Model = metadata.Model,
            DetectedType = DetectExternalType(drive, metadata)
        };
    }

    private static bool TryIsReady(DriveInfo drive)
    {
        try
        {
            return drive.IsReady;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasDriveLetter(DriveInfo drive) =>
        drive.Name.Length >= 3 && drive.Name[1] == ':' && drive.Name.EndsWith('\\');

    private static T TryRead<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch
        {
            return fallback;
        }
    }

    private static string DetectExternalType(DriveInfo drive, DiskMetadata metadata)
    {
        var text = $"{metadata.InterfaceType} {metadata.PnpDeviceId} {metadata.MediaType} {metadata.Model}"
            .ToUpperInvariant();

        if (text.Contains("SD CARD", StringComparison.Ordinal) ||
            text.Contains("SD\\", StringComparison.Ordinal) ||
            text.Contains("SDHC", StringComparison.Ordinal) ||
            text.Contains("SDXC", StringComparison.Ordinal))
        {
            return "SD Card";
        }

        if (text.Contains("SSD", StringComparison.Ordinal) ||
            text.Contains("SOLID STATE", StringComparison.Ordinal))
        {
            return "External SSD";
        }

        if (text.Contains("HDD", StringComparison.Ordinal) ||
            text.Contains("HARD DISK", StringComparison.Ordinal) ||
            drive.DriveType == DriveType.Fixed)
        {
            return "External HDD";
        }

        if (drive.DriveType == DriveType.Removable)
        {
            return "USB Key";
        }

        return "Unknown External";
    }

    private static string GetString(ManagementBaseObject managementObject, string propertyName) =>
        Convert.ToString(managementObject[propertyName]) ?? string.Empty;

    private sealed record DiskMetadata(
        string DeviceId,
        string InterfaceType,
        string PnpDeviceId,
        string MediaType,
        string Model,
        bool IsExternal)
    {
        public static DiskMetadata UnknownExternal { get; } = new(
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            true);

        public static DiskMetadata FromDisk(ManagementBaseObject disk)
        {
            var metadata = new DiskMetadata(
                GetString(disk, "DeviceID"),
                GetString(disk, "InterfaceType"),
                GetString(disk, "PNPDeviceID"),
                GetString(disk, "MediaType"),
                GetString(disk, "Model"),
                IsExternalDisk(disk));

            return metadata;
        }

        private static bool IsExternalDisk(ManagementBaseObject disk)
        {
            var interfaceType = GetString(disk, "InterfaceType");
            var pnpDeviceId = GetString(disk, "PNPDeviceID");
            var mediaType = GetString(disk, "MediaType");
            var model = GetString(disk, "Model");
            var text = $"{interfaceType} {pnpDeviceId} {mediaType} {model}";

            return interfaceType.Equals("USB", StringComparison.OrdinalIgnoreCase) ||
                   interfaceType.Equals("SD", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("USBSTOR", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("USB\\", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("SD\\", StringComparison.OrdinalIgnoreCase) ||
                   text.Contains("SD CARD", StringComparison.OrdinalIgnoreCase);
        }
    }
}
