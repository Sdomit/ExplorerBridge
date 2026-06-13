using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ExplorerBridge.Infrastructure;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class DriveUsageService
{
    private const int InitialHandleBufferLength = 0x100000;
    private const int MaxHandleBufferLength = 0x4000000;
    private const int ObjectQueryBufferLength = 0x10000;
    private const int QueryDosDeviceBufferLength = 4096;
    private const int MaxSamplePaths = 3;
    private const int CloseWaitMilliseconds = 3000;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);

    private readonly LogService _logService;
    private readonly Func<string, IReadOnlyList<DriveUsageHandle>> _handleScanner;
    private readonly Func<int, DriveUsageProcessInfo?> _processInfoResolver;
    private readonly Func<string, DriveUsageProcess, bool> _closeRequester;

    public DriveUsageService(
        LogService logService,
        Func<string, IReadOnlyList<DriveUsageHandle>>? handleScanner = null,
        Func<int, DriveUsageProcessInfo?>? processInfoResolver = null,
        Func<string, DriveUsageProcess, bool>? closeRequester = null)
    {
        _logService = logService;
        _handleScanner = handleScanner ?? ScanHandlesForDrive;
        _processInfoResolver = processInfoResolver ?? ResolveProcessInfo;
        _closeRequester = closeRequester ?? RequestProcessClose;
    }

    public DriveUsageReport Scan(ExternalDriveInfo drive)
    {
        var rootPath = NormalizeRootPath(drive.RootPath);
        var driveLetter = NormalizeDriveLetter(drive.DriveLetter);
        if (string.IsNullOrWhiteSpace(rootPath) || string.IsNullOrWhiteSpace(driveLetter))
        {
            return new DriveUsageReport
            {
                DriveLetter = drive.DriveLetter,
                RootPath = drive.RootPath,
                Warning = "Drive does not have a valid drive letter."
            };
        }

        var warning = string.Empty;
        IReadOnlyList<DriveUsageHandle> handles = [];
        try
        {
            handles = _handleScanner(rootPath);
        }
        catch (Exception ex)
        {
            _logService.Error($"Drive usage scan failed for {drive.DisplayName}", ex);
            warning = $"Could not inspect all drive handles: {ex.Message}";
        }

        return new DriveUsageReport
        {
            DriveLetter = driveLetter,
            RootPath = rootPath,
            ScannedDateTime = DateTimeOffset.Now,
            Blockers = BuildBlockerList(rootPath, handles, ref warning),
            Warning = warning
        };
    }

    public DriveUsageCloseResult RequestClose(string rootPath, IEnumerable<DriveUsageProcess> blockers)
    {
        var normalizedRoot = NormalizeRootPath(rootPath);
        var result = new DriveUsageCloseResult();

        foreach (var blocker in blockers)
        {
            if (!blocker.CanRequestClose)
            {
                result.Skipped.Add($"{blocker.DisplayName}: no visible window to close.");
                continue;
            }

            try
            {
                if (_closeRequester(normalizedRoot, blocker))
                {
                    result.Closed.Add($"{blocker.DisplayName}: close requested.");
                }
                else
                {
                    result.Skipped.Add($"{blocker.DisplayName}: close request was not available.");
                }
            }
            catch (Exception ex)
            {
                result.Failed.Add($"{blocker.DisplayName}: {ex.Message}");
                _logService.Error($"Drive blocker close request failed for {blocker.DisplayName}", ex);
            }
        }

        return result;
    }

    private IReadOnlyList<DriveUsageProcess> BuildBlockerList(
        string rootPath,
        IReadOnlyList<DriveUsageHandle> handles,
        ref string warning)
    {
        var currentProcessId = Environment.ProcessId;
        var grouped = handles
            .Where(handle => handle.ProcessId > 4 &&
                             handle.ProcessId != currentProcessId &&
                             PathBelongsToRoot(handle.Path, rootPath))
            .GroupBy(handle => handle.ProcessId)
            .OrderBy(group => group.Key)
            .ToList();

        var blockers = new List<DriveUsageProcess>();
        foreach (var group in grouped)
        {
            var processInfo = _processInfoResolver(group.Key);
            if (processInfo is null)
            {
                warning = AppendWarning(warning, $"Could not read process details for PID {group.Key}.");
                continue;
            }

            var samplePaths = group
                .Select(handle => handle.Path)
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxSamplePaths)
                .ToList();

            blockers.Add(new DriveUsageProcess
            {
                ProcessId = processInfo.ProcessId,
                ProcessName = processInfo.ProcessName,
                WindowTitle = processInfo.WindowTitle,
                ExecutablePath = processInfo.ExecutablePath,
                CanRequestClose = processInfo.CanRequestClose,
                IsExplorer = processInfo.IsExplorer,
                SamplePaths = samplePaths,
                HandleCount = group.Count()
            });
        }

        return blockers;
    }

    private static IReadOnlyList<DriveUsageHandle> ScanHandlesForDrive(string rootPath)
    {
        var driveLetter = NormalizeDriveLetter(rootPath);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return [];
        }

        var devicePath = ResolveDevicePath(driveLetter);
        if (string.IsNullOrWhiteSpace(devicePath))
        {
            return [];
        }

        var handles = QuerySystemHandles();
        var results = new List<DriveUsageHandle>();
        var currentProcess = NativeMethods.GetCurrentProcess();
        var currentProcessId = Environment.ProcessId;
        var objectTypeCache = new Dictionary<byte, string>();

        foreach (var handle in handles)
        {
            var processId = handle.UniqueProcessId.ToInt64();
            if (processId <= 4 || processId == currentProcessId || processId > int.MaxValue)
            {
                continue;
            }

            var sourceProcess = NativeMethods.OpenProcess(
                NativeMethods.ProcessDuplicateHandle | NativeMethods.ProcessQueryLimitedInformation,
                false,
                (int)processId);
            if (sourceProcess == IntPtr.Zero)
            {
                continue;
            }

            try
            {
                if (!NativeMethods.DuplicateHandle(
                        sourceProcess,
                        handle.HandleValue,
                        currentProcess,
                        out var duplicatedHandle,
                        0,
                        false,
                        NativeMethods.DuplicateSameAccess))
                {
                    continue;
                }

                try
                {
                    var objectTypeIndex = (byte)Math.Min(handle.ObjectTypeIndex, byte.MaxValue);
                    if (!objectTypeCache.TryGetValue(objectTypeIndex, out var objectType))
                    {
                        objectType = QueryObjectString(duplicatedHandle, NativeMethods.ObjectTypeInformation);
                        objectTypeCache[objectTypeIndex] = objectType;
                    }

                    if (!string.Equals(objectType, "File", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var objectName = QueryObjectString(duplicatedHandle, NativeMethods.ObjectNameInformation);
                    if (!objectName.StartsWith(devicePath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    results.Add(new DriveUsageHandle((int)processId, ToDrivePath(objectName, devicePath, driveLetter)));
                }
                finally
                {
                    _ = NativeMethods.CloseHandle(duplicatedHandle);
                }
            }
            finally
            {
                _ = NativeMethods.CloseHandle(sourceProcess);
            }
        }

        return results;
    }

    private static IReadOnlyList<NativeMethods.SystemHandleTableEntryInfoEx> QuerySystemHandles()
    {
        var length = InitialHandleBufferLength;
        while (length <= MaxHandleBufferLength)
        {
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                var status = NativeMethods.NtQuerySystemInformation(
                    NativeMethods.SystemExtendedHandleInformation,
                    buffer,
                    length,
                    out var returnLength);
                if (status == StatusInfoLengthMismatch)
                {
                    length = Math.Max(length * 2, returnLength);
                    continue;
                }

                if (status < 0)
                {
                    return [];
                }

                var count = IntPtr.Size == 8
                    ? Marshal.ReadInt64(buffer)
                    : Marshal.ReadInt32(buffer);
                var handleOffset = IntPtr.Size * 2;
                var entrySize = Marshal.SizeOf<NativeMethods.SystemHandleTableEntryInfoEx>();
                var handles = new List<NativeMethods.SystemHandleTableEntryInfoEx>((int)Math.Min(count, 100000));

                for (long i = 0; i < count; i++)
                {
                    var entryPtr = IntPtr.Add(buffer, handleOffset + (int)(i * entrySize));
                    handles.Add(Marshal.PtrToStructure<NativeMethods.SystemHandleTableEntryInfoEx>(entryPtr));
                }

                return handles;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return [];
    }

    private static string QueryObjectString(IntPtr handle, int objectInformationClass)
    {
        var buffer = Marshal.AllocHGlobal(ObjectQueryBufferLength);
        try
        {
            var status = NativeMethods.NtQueryObject(
                handle,
                objectInformationClass,
                buffer,
                ObjectQueryBufferLength,
                out _);
            if (status < 0)
            {
                return string.Empty;
            }

            var unicodeString = Marshal.PtrToStructure<NativeMethods.UnicodeString>(buffer);
            if (unicodeString.Length == 0 || unicodeString.Buffer == IntPtr.Zero)
            {
                return string.Empty;
            }

            return Marshal.PtrToStringUni(unicodeString.Buffer, unicodeString.Length / 2) ?? string.Empty;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static DriveUsageProcessInfo? ResolveProcessInfo(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            var processName = process.ProcessName;
            var windowTitle = process.MainWindowTitle ?? string.Empty;
            var executablePath = TryGetExecutablePath(process);
            var isExplorer = processName.Equals("explorer", StringComparison.OrdinalIgnoreCase);
            var canRequestClose = isExplorer || process.MainWindowHandle != IntPtr.Zero;

            return new DriveUsageProcessInfo(
                processId,
                processName,
                windowTitle,
                executablePath,
                canRequestClose,
                isExplorer);
        }
        catch
        {
            return null;
        }
    }

    private static bool RequestProcessClose(string rootPath, DriveUsageProcess blocker)
    {
        if (blocker.IsExplorer)
        {
            return CloseExplorerWindowsForDrive(rootPath);
        }

        using var process = Process.GetProcessById(blocker.ProcessId);
        if (process.HasExited || process.MainWindowHandle == IntPtr.Zero)
        {
            return false;
        }

        if (!process.CloseMainWindow())
        {
            return false;
        }

        _ = process.WaitForExit(CloseWaitMilliseconds);
        return true;
    }

    private static bool CloseExplorerWindowsForDrive(string rootPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null)
            {
                return false;
            }

            dynamic shell = Activator.CreateInstance(shellType)!;
            var closedAny = false;
            foreach (dynamic window in shell.Windows())
            {
                string locationUrl = Convert.ToString(window.LocationURL) ?? string.Empty;
                var path = TryGetPathFromLocationUrl(locationUrl);
                if (!PathBelongsToRoot(path, rootPath))
                {
                    continue;
                }

                window.Quit();
                closedAny = true;
            }

            return closedAny;
        }
        catch
        {
            return false;
        }
    }

    private static string TryGetPathFromLocationUrl(string locationUrl)
    {
        if (!Uri.TryCreate(locationUrl, UriKind.Absolute, out var uri) || !uri.IsFile)
        {
            return string.Empty;
        }

        return uri.LocalPath;
    }

    private static string TryGetExecutablePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ResolveDevicePath(string driveLetter)
    {
        var normalized = NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(QueryDosDeviceBufferLength);
        var length = NativeMethods.QueryDosDevice(normalized.TrimEnd(':'), buffer, buffer.Capacity);
        if (length == 0)
        {
            return string.Empty;
        }

        var value = buffer.ToString();
        var terminatorIndex = value.IndexOf('\0', StringComparison.Ordinal);
        return terminatorIndex >= 0 ? value[..terminatorIndex] : value;
    }

    private static string ToDrivePath(string objectName, string devicePath, string driveLetter)
    {
        var suffix = objectName.Length > devicePath.Length ? objectName[devicePath.Length..] : string.Empty;
        suffix = suffix.TrimStart('\\');
        return string.IsNullOrWhiteSpace(suffix)
            ? $"{NormalizeDriveLetter(driveLetter)}\\"
            : $"{NormalizeDriveLetter(driveLetter)}\\{suffix}";
    }

    private static string NormalizeRootPath(string rootPath)
    {
        var driveLetter = NormalizeDriveLetter(rootPath);
        return string.IsNullOrWhiteSpace(driveLetter) ? string.Empty : $"{driveLetter}\\";
    }

    private static string NormalizeDriveLetter(string driveLetter)
    {
        var trimmed = driveLetter.Trim().TrimEnd('\\');
        if (trimmed.Length == 1 && char.IsLetter(trimmed[0]))
        {
            return $"{char.ToUpperInvariant(trimmed[0])}:";
        }

        if (trimmed.Length >= 2 && char.IsLetter(trimmed[0]) && trimmed[1] == ':')
        {
            return $"{char.ToUpperInvariant(trimmed[0])}:";
        }

        return string.Empty;
    }

    private static bool PathBelongsToRoot(string path, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(rootPath))
        {
            return false;
        }

        var normalizedRoot = NormalizeRootPath(rootPath);
        return !string.IsNullOrWhiteSpace(normalizedRoot) &&
               path.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static string AppendWarning(string current, string warning) =>
        string.IsNullOrWhiteSpace(current) ? warning : $"{current} {warning}";
}
