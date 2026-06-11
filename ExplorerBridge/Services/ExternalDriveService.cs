using System.IO;
using System.Management;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class ExternalDriveService
{
    private readonly LogService _logService;
    private readonly SettingsService? _settingsService;

    public ExternalDriveService(LogService logService, SettingsService? settingsService = null)
    {
        _logService = logService;
        _settingsService = settingsService;
    }

    public IReadOnlyList<ExternalDriveInfo> GetExternalDrives()
    {
        _logService.Info("Drive scan started");

        var diskMetadataByDriveLetter = GetDiskMetadataByDriveLetter();
        var includedFixedDriveLetters = GetIncludedFixedDriveLetters();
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

            var isIncludedFixedDrive = IsIncludedFixedDrive(drive, includedFixedDriveLetters);
            var isExternal = metadata?.IsExternal == true ||
                             drive.DriveType == DriveType.Removable ||
                             isIncludedFixedDrive;
            if (!isExternal)
            {
                if (drive.DriveType == DriveType.Fixed)
                {
                    _logService.Info($"Drive skipped because internal: {driveLetter} {metadata?.DetectionSummary}".Trim());
                }

                continue;
            }

            if (!TryIsReady(drive))
            {
                continue;
            }

            var driveInfo = CreateDriveInfo(drive, metadata ?? DiskMetadata.UnknownExternal, isIncludedFixedDrive);
            drives.Add(driveInfo);
            _logService.Info($"Drive detected as external: {driveInfo.DriveLetter} {driveInfo.InterfaceType}".Trim());
        }

        return drives
            .OrderBy(drive => drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private Dictionary<string, DiskMetadata> GetDiskMetadataByDriveLetter()
    {
        var metadataByDriveLetter = new Dictionary<string, DiskMetadata>(StringComparer.OrdinalIgnoreCase);
        var storageMetadataByDiskNumber = GetStorageMetadataByDiskNumber();

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Index, InterfaceType, PNPDeviceID, MediaType, Model FROM Win32_DiskDrive");

            foreach (ManagementObject disk in searcher.Get().Cast<ManagementObject>())
            {
                var diskNumber = GetNullableInt(disk, "Index");
                storageMetadataByDiskNumber.TryGetValue(diskNumber ?? -1, out var storageMetadata);
                var metadata = DiskMetadata.FromDisk(disk, storageMetadata);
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

    private Dictionary<int, StorageDiskMetadata> GetStorageMetadataByDiskNumber()
    {
        var metadataByDiskNumber = new Dictionary<int, StorageDiskMetadata>();

        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT Number, FriendlyName, BusType FROM MSFT_Disk"));

            foreach (ManagementObject disk in searcher.Get().Cast<ManagementObject>())
            {
                var diskNumber = GetNullableInt(disk, "Number");
                if (diskNumber is null)
                {
                    continue;
                }

                metadataByDiskNumber[diskNumber.Value] = new StorageDiskMetadata(
                    GetString(disk, "FriendlyName"),
                    GetNullableInt(disk, "BusType"));
            }
        }
        catch (Exception ex)
        {
            _logService.Error("Windows storage disk mapping failed", ex);
        }

        return metadataByDiskNumber;
    }

    private static ExternalDriveInfo CreateDriveInfo(DriveInfo drive, DiskMetadata metadata, bool isIncludedFixedDrive)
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
            InterfaceType = metadata.InterfaceDescription,
            Model = metadata.Model,
            DetectedType = isIncludedFixedDrive && !metadata.IsExternal
                ? "Included Fixed Drive"
                : DetectExternalType(drive, metadata)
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

    private HashSet<string> GetIncludedFixedDriveLetters() =>
        (_settingsService?.Current.IncludedFixedDriveLetters ?? [])
            .Select(SettingsService.NormalizeIncludedFixedDriveLetter)
            .Where(letter => !string.IsNullOrWhiteSpace(letter))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool IsIncludedFixedDrive(DriveInfo drive, HashSet<string> includedFixedDriveLetters) =>
        drive.DriveType == DriveType.Fixed &&
        HasDriveLetter(drive) &&
        includedFixedDriveLetters.Contains(drive.Name[..2]);

    private static int? GetNullableInt(ManagementBaseObject managementObject, string propertyName)
    {
        var value = managementObject[propertyName];
        return value is null ? null : Convert.ToInt32(value);
    }

    internal sealed record StorageDiskMetadata(string FriendlyName, int? BusType);

    internal sealed record DiskMetadata(
        string DeviceId,
        string InterfaceType,
        string PnpDeviceId,
        string MediaType,
        string Model,
        StorageDiskMetadata? StorageMetadata,
        bool IsExternal)
    {
        public static DiskMetadata UnknownExternal { get; } = new(
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            null,
            true);

        public string InterfaceDescription
        {
            get
            {
                var parts = new[]
                {
                    InterfaceType,
                    StorageMetadata?.BusType is null ? string.Empty : GetStorageBusTypeName(StorageMetadata.BusType.Value)
                };

                var description = string.Join(" / ", parts.Where(part => !string.IsNullOrWhiteSpace(part)).Distinct(StringComparer.OrdinalIgnoreCase));
                return string.IsNullOrWhiteSpace(description) ? "Unknown" : description;
            }
        }

        public string DetectionSummary =>
            $"({InterfaceDescription}; {MediaType}; {Model})";

        public static DiskMetadata FromDisk(ManagementBaseObject disk, StorageDiskMetadata? storageMetadata)
        {
            var metadata = new DiskMetadata(
                GetString(disk, "DeviceID"),
                GetString(disk, "InterfaceType"),
                GetString(disk, "PNPDeviceID"),
                GetString(disk, "MediaType"),
                GetString(disk, "Model"),
                storageMetadata,
                IsExternalDisk(
                    GetString(disk, "InterfaceType"),
                    GetString(disk, "PNPDeviceID"),
                    GetString(disk, "MediaType"),
                    GetString(disk, "Model"),
                    storageMetadata?.BusType));

            return metadata;
        }

        internal static bool IsExternalDisk(
            string interfaceType,
            string pnpDeviceId,
            string mediaType,
            string model,
            int? storageBusType)
        {
            var text = $"{interfaceType} {pnpDeviceId} {mediaType} {model}";

            return interfaceType.Equals("USB", StringComparison.OrdinalIgnoreCase) ||
                   interfaceType.Equals("SD", StringComparison.OrdinalIgnoreCase) ||
                   IsExternalStorageBus(storageBusType) ||
                   pnpDeviceId.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("USBSTOR", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("USB\\", StringComparison.OrdinalIgnoreCase) ||
                   pnpDeviceId.Contains("SD\\", StringComparison.OrdinalIgnoreCase) ||
                   mediaType.Contains("External", StringComparison.OrdinalIgnoreCase) ||
                   text.Contains("SD CARD", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsExternalStorageBus(int? storageBusType) =>
            storageBusType is 7 or 12 or 13;

        private static string GetStorageBusTypeName(int storageBusType) => storageBusType switch
        {
            7 => "USB",
            12 => "SD",
            13 => "MMC",
            11 => "SATA",
            17 => "NVMe",
            15 => "Virtual",
            _ => $"Bus {storageBusType}"
        };
    }
}
