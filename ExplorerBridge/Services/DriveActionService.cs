using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using ExplorerBridge.Infrastructure;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class DriveActionService
{
    private const int VolumeNameBufferLength = 1024;
    private const int MountVolTimeoutMilliseconds = 15000;
    private const int PowerShellTimeoutMilliseconds = 20000;
    private const int EjectVerificationTimeoutMilliseconds = 8000;
    private const int EjectVerificationPollMilliseconds = 500;

    private readonly SettingsService _settingsService;
    private readonly LogService _logService;
    private readonly Func<string, string?> _volumeNameResolver;
    private readonly Func<IReadOnlyList<string>, DriveActionCommandResult> _mountVolRunner;
    private readonly Func<IReadOnlyList<string>, DriveActionCommandResult> _powerShellRunner;
    private readonly Func<string, DriveActionCommandResult> _elevatedPowerShellRunner;
    private readonly Func<string, bool> _driveLetterAvailable;
    private readonly Func<string, TimeSpan, bool> _driveLetterReleasedWaiter;
    private readonly Func<ExternalDriveInfo, DriveActionResult> _ejectRunner;
    private readonly Func<bool> _isAdministrator;

    public DriveActionService(
        SettingsService settingsService,
        LogService logService,
        Func<string, string?>? volumeNameResolver = null,
        Func<IReadOnlyList<string>, DriveActionCommandResult>? mountVolRunner = null,
        Func<IReadOnlyList<string>, DriveActionCommandResult>? powerShellRunner = null,
        Func<string, bool>? driveLetterAvailable = null,
        Func<ExternalDriveInfo, DriveActionResult>? ejectRunner = null,
        Func<string, DriveActionCommandResult>? elevatedPowerShellRunner = null,
        Func<bool>? isAdministrator = null,
        Func<string, TimeSpan, bool>? driveLetterReleasedWaiter = null)
    {
        _settingsService = settingsService;
        _logService = logService;
        _volumeNameResolver = volumeNameResolver ?? TryResolveVolumeName;
        _mountVolRunner = mountVolRunner ?? RunMountVol;
        _powerShellRunner = powerShellRunner ?? RunPowerShell;
        _elevatedPowerShellRunner = elevatedPowerShellRunner ?? RunElevatedPowerShell;
        _driveLetterAvailable = driveLetterAvailable ?? IsDriveLetterAvailable;
        _driveLetterReleasedWaiter = driveLetterReleasedWaiter ??
            ((driveLetter, timeout) => WaitForDriveLetterRelease(driveLetter, timeout, _driveLetterAvailable));
        _ejectRunner = ejectRunner ?? TryEjectWithShell;
        _isAdministrator = isAdministrator ?? IsCurrentProcessAdministrator;
    }

    public bool IsRunningAsAdministrator => _isAdministrator();

    public IReadOnlyList<UnmountedDriveInfo> GetUnmountedDrives() =>
        _settingsService.Current.UnmountedDrives
            .OrderByDescending(drive => drive.UnmountedDateTime)
            .Select(drive => new UnmountedDriveInfo
            {
                VolumeName = drive.VolumeName,
                PreferredDriveLetter = drive.PreferredDriveLetter,
                VolumeLabel = drive.VolumeLabel,
                FileSystem = drive.FileSystem,
                Model = drive.Model,
                DisplayName = drive.DisplayName,
                UnmountedDateTime = drive.UnmountedDateTime
            })
            .ToList();

    public void ClearUnmountedDrives()
    {
        _settingsService.Current.UnmountedDrives.Clear();
        _settingsService.Save();
        _logService.Info("Unmounted drive records cleared");
    }

    public void PruneMountedRecords(IEnumerable<ExternalDriveInfo> mountedDrives)
    {
        var mountedVolumeNames = mountedDrives
            .Select(drive => _volumeNameResolver(NormalizeRootPath(drive.RootPath)))
            .Where(volumeName => !string.IsNullOrWhiteSpace(volumeName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (mountedVolumeNames.Count == 0)
        {
            return;
        }

        var removed = _settingsService.Current.UnmountedDrives.RemoveAll(drive =>
            mountedVolumeNames.Contains(drive.VolumeName));

        if (removed > 0)
        {
            _settingsService.Save();
            _logService.Info($"Pruned {removed} mounted volume record(s)");
        }
    }

    public DriveActionResult Unmount(ExternalDriveInfo drive, bool force = false)
    {
        var rootPath = NormalizeRootPath(drive.RootPath);
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return DriveActionResult.Fail("Drive does not have a valid drive letter.");
        }

        var volumeName = _volumeNameResolver(rootPath);
        if (string.IsNullOrWhiteSpace(volumeName))
        {
            return DriveActionResult.Fail($"Could not resolve the volume id for {drive.DriveLetter}.");
        }

        if (force && !IsRunningAsAdministrator)
        {
            var elevatedResult = TryForceUnmountWithElevation(drive, rootPath);
            if (!elevatedResult.Success)
            {
                return DriveActionResult.Fail(CreateMountVolFailureMessage("Could not force unmount drive", elevatedResult));
            }

            RecordUnmountedDrive(volumeName, drive);
            _logService.Info($"Drive force unmount requested with elevation: {drive.DisplayName}");
            return DriveActionResult.Ok($"Force unmounted {drive.DisplayName}.");
        }

        var forceResult = force ? TryForceDismount(drive) : null;
        var commandResult = _mountVolRunner([rootPath, "/d"]);
        if (!commandResult.Success)
        {
            _logService.Error($"Unmount failed for {drive.DisplayName}: {commandResult.Message}");
            return DriveActionResult.Fail(CreateForceAwareFailureMessage(
                force ? "Could not force unmount drive" : "Could not unmount drive",
                commandResult,
                forceResult));
        }

        RecordUnmountedDrive(volumeName, drive);

        if (force)
        {
            _logService.Info($"Drive force unmount requested: {drive.DisplayName}");
            return DriveActionResult.Ok(CreateForceAwareSuccessMessage(
                $"Force unmounted {drive.DisplayName}.",
                forceResult));
        }

        _logService.Info($"Drive unmounted: {drive.DisplayName}");
        return DriveActionResult.Ok($"Unmounted {drive.DisplayName}.");
    }

    public DriveActionResult Mount(UnmountedDriveInfo drive)
    {
        if (string.IsNullOrWhiteSpace(drive.VolumeName))
        {
            return DriveActionResult.Fail("Unmounted drive record is missing its volume id.");
        }

        var driveLetter = FindAvailableDriveLetter(drive.PreferredDriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return DriveActionResult.Fail("No available drive letter was found.");
        }

        var rootPath = ToRootPath(driveLetter);
        var commandResult = _mountVolRunner([rootPath, drive.VolumeName]);
        if (!commandResult.Success)
        {
            _logService.Error($"Mount failed for {drive.DisplayName}: {commandResult.Message}");
            return DriveActionResult.Fail(CreateMountVolFailureMessage("Could not mount drive", commandResult));
        }

        _settingsService.Current.UnmountedDrives.RemoveAll(existing =>
            string.Equals(existing.VolumeName, drive.VolumeName, StringComparison.OrdinalIgnoreCase));
        _settingsService.Save();

        _logService.Info($"Drive mounted: {drive.DisplayName} as {rootPath}");
        return DriveActionResult.Ok($"Mounted {drive.DisplayName} as {rootPath}.");
    }

    public DriveActionResult Eject(ExternalDriveInfo drive, bool force = false)
    {
        if (!force)
        {
            var safeEjectResult = _ejectRunner(drive);
            if (!safeEjectResult.Success)
            {
                return safeEjectResult;
            }

            return VerifyEjectCompleted(drive, "eject", $"Eject completed for {drive.DisplayName}.");
        }

        if (!IsRunningAsAdministrator)
        {
            var elevatedResult = TryForceEjectWithElevation(drive);
            if (!elevatedResult.Success)
            {
                _logService.Error($"Force eject with elevation failed for {drive.DisplayName}: {elevatedResult.Message}");
                return DriveActionResult.Fail(CreateMountVolFailureMessage("Could not force eject drive", elevatedResult));
            }

            _logService.Info($"Drive force eject requested with elevation: {drive.DisplayName}");
            return VerifyEjectCompleted(drive, "force eject", $"Force eject completed for {drive.DisplayName}.");
        }

        var forceResult = TryForceDismount(drive);
        var ejectResult = _ejectRunner(drive);
        if (ejectResult.Success)
        {
            _logService.Info($"Drive force eject requested: {drive.DisplayName}");
            return VerifyEjectCompleted(
                drive,
                "force eject",
                CreateForceAwareSuccessMessage($"Force eject completed for {drive.DisplayName}.", forceResult));
        }

        _logService.Error($"Force eject failed for {drive.DisplayName}: {ejectResult.Message}");
        return DriveActionResult.Fail(CreateForceAwareFailureMessage(
            "Could not force eject drive",
            new DriveActionCommandResult(1, string.Empty, ejectResult.Message),
            forceResult));
    }

    private void RecordUnmountedDrive(string volumeName, ExternalDriveInfo drive)
    {
        _settingsService.Current.UnmountedDrives.RemoveAll(existing =>
            string.Equals(existing.VolumeName, volumeName, StringComparison.OrdinalIgnoreCase));
        _settingsService.Current.UnmountedDrives.Insert(0, new UnmountedDriveInfo
        {
            VolumeName = volumeName,
            PreferredDriveLetter = drive.DriveLetter,
            VolumeLabel = drive.VolumeLabel,
            FileSystem = drive.FileSystem,
            Model = drive.Model,
            DisplayName = drive.DisplayName,
            UnmountedDateTime = DateTimeOffset.Now
        });
        _settingsService.Save();
    }

    private string? FindAvailableDriveLetter(string preferredDriveLetter)
    {
        var normalizedPreferred = NormalizeDriveLetter(preferredDriveLetter);
        if (!string.IsNullOrWhiteSpace(normalizedPreferred) && _driveLetterAvailable(normalizedPreferred))
        {
            return normalizedPreferred;
        }

        for (var letter = 'D'; letter <= 'Z'; letter++)
        {
            var candidate = $"{letter}:";
            if (_driveLetterAvailable(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? TryResolveVolumeName(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return null;
        }

        var buffer = new StringBuilder(VolumeNameBufferLength);
        if (NativeMethods.GetVolumeNameForVolumeMountPoint(rootPath, buffer, buffer.Capacity))
        {
            return buffer.ToString();
        }

        _ = Marshal.GetLastWin32Error();
        return null;
    }

    private static DriveActionCommandResult RunMountVol(IReadOnlyList<string> arguments)
    {
        return RunCommand(
            "mountvol.exe",
            arguments,
            MountVolTimeoutMilliseconds,
            "mountvol did not finish in time.");
    }

    private static DriveActionCommandResult RunPowerShell(IReadOnlyList<string> arguments)
    {
        return RunCommand(
            "powershell.exe",
            arguments,
            PowerShellTimeoutMilliseconds,
            "PowerShell force dismount did not finish in time.");
    }

    private static DriveActionCommandResult RunElevatedPowerShell(string script)
    {
        var resultPath = Path.Combine(
            Path.GetTempPath(),
            $"ExplorerBridge-force-{Guid.NewGuid():N}.json");
        var encodedCommand = BuildElevatedPowerShellWrapper(script, resultPath);

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encodedCommand}",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };

        try
        {
            process.Start();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new DriveActionCommandResult(1223, string.Empty, "Administrator approval was canceled.");
        }
        catch (Exception ex)
        {
            return new DriveActionCommandResult(1, string.Empty, $"Could not request administrator approval: {ex.Message}");
        }

        if (!process.WaitForExit(PowerShellTimeoutMilliseconds))
        {
            TryKill(process);
            _ = process.WaitForExit(5000);
            DeleteTemporaryFile(resultPath);
            return new DriveActionCommandResult(1, string.Empty, "Administrator force action did not finish in time.");
        }

        return ReadElevatedPowerShellResult(resultPath, process.ExitCode);
    }

    private static DriveActionCommandResult RunCommand(
        string fileName,
        IReadOnlyList<string> arguments,
        int timeoutMilliseconds,
        string timeoutMessage)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };

        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(timeoutMilliseconds))
        {
            TryKill(process);
            _ = process.WaitForExit(5000);
            return new DriveActionCommandResult(
                1,
                GetCompletedOutput(outputTask),
                CombineCommandMessages(timeoutMessage, GetCompletedOutput(errorTask)));
        }

        return new DriveActionCommandResult(
            process.ExitCode,
            outputTask.GetAwaiter().GetResult(),
            errorTask.GetAwaiter().GetResult());
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch
        {
            // The process may have exited between timeout detection and kill.
        }
    }

    private static string GetCompletedOutput(Task<string> task) =>
        task.IsCompletedSuccessfully ? task.Result : string.Empty;

    private static string CombineCommandMessages(string first, string second) =>
        string.IsNullOrWhiteSpace(second) ? first : $"{first} {second.Trim()}";

    private DriveActionCommandResult TryForceDismount(ExternalDriveInfo drive)
    {
        var driveLetter = NormalizeDriveLetter(drive.DriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return new DriveActionCommandResult(1, string.Empty, "Drive does not have a valid drive letter.");
        }

        var letter = driveLetter.TrimEnd(':');
        var command = string.Join('\n',
            "$ErrorActionPreference = 'Stop'",
            "$driveLetter = $args[0]",
            BuildForceDismountScript());
        var result = _powerShellRunner([
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-Command",
            command,
            letter
        ]);

        if (!result.Success)
        {
            _logService.Error($"Force dismount failed for {drive.DisplayName}: {result.Message}");
        }

        return result;
    }

    private DriveActionResult VerifyEjectCompleted(ExternalDriveInfo drive, string actionName, string successMessage)
    {
        var driveLetter = NormalizeDriveLetter(drive.DriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return DriveActionResult.Fail("Drive does not have a valid drive letter.");
        }

        if (_driveLetterReleasedWaiter(driveLetter, TimeSpan.FromMilliseconds(EjectVerificationTimeoutMilliseconds)))
        {
            return DriveActionResult.Ok(successMessage);
        }

        return DriveActionResult.Fail(
            $"Windows accepted the {actionName} request for {drive.DisplayName}, but {driveLetter} is still mounted.");
    }

    private DriveActionCommandResult TryForceUnmountWithElevation(ExternalDriveInfo drive, string rootPath)
    {
        var driveLetter = NormalizeDriveLetter(drive.DriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return new DriveActionCommandResult(1, string.Empty, "Drive does not have a valid drive letter.");
        }

        var script = BuildElevatedForceUnmountScript(driveLetter, rootPath);
        var result = _elevatedPowerShellRunner(script);
        if (!result.Success)
        {
            _logService.Error($"Force unmount with elevation failed for {drive.DisplayName}: {result.Message}");
        }

        return result;
    }

    private DriveActionCommandResult TryForceEjectWithElevation(ExternalDriveInfo drive)
    {
        var driveLetter = NormalizeDriveLetter(drive.DriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return new DriveActionCommandResult(1, string.Empty, "Drive does not have a valid drive letter.");
        }

        var rootPath = NormalizeRootPath(drive.RootPath);
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return new DriveActionCommandResult(1, string.Empty, "Drive does not have a valid drive letter.");
        }

        var script = BuildElevatedForceEjectScript(driveLetter, rootPath, drive.DisplayName);
        var result = _elevatedPowerShellRunner(script);
        if (!result.Success)
        {
            _logService.Error($"Force eject with elevation failed for {drive.DisplayName}: {result.Message}");
        }

        return result;
    }

    private static string BuildElevatedForceUnmountScript(string driveLetter, string rootPath)
    {
        var letter = EscapePowerShellSingleQuotedString(driveLetter.TrimEnd(':'));
        var escapedRootPath = EscapePowerShellSingleQuotedString(rootPath);
        return string.Join('\n',
            $"$driveLetter = '{letter}'",
            $"$rootPath = '{escapedRootPath}'",
            BuildForceDismountScript(),
            "& mountvol.exe $rootPath /d | Out-Null");
    }

    private static string BuildElevatedForceEjectScript(string driveLetter, string rootPath, string displayName)
    {
        var letter = EscapePowerShellSingleQuotedString(driveLetter.TrimEnd(':'));
        var escapedRootPath = EscapePowerShellSingleQuotedString(rootPath);
        var escapedDisplayName = EscapePowerShellSingleQuotedString(displayName);
        return string.Join('\n',
            $"$driveLetter = '{letter}'",
            $"$rootPath = '{escapedRootPath}'",
            $"$displayName = '{escapedDisplayName}'",
            BuildForceDismountScript(),
            "$shell = New-Object -ComObject Shell.Application",
            "$computer = $shell.Namespace(17)",
            "if ($null -eq $computer) { throw 'Windows shell eject support is not available.' }",
            "$item = $computer.ParseName($rootPath)",
            "if ($null -eq $item) { $item = $computer.ParseName($driveName) }",
            "if ($null -eq $item) { throw \"Eject is not available for $displayName.\" }",
            "$verbs = $item.Verbs()",
            "$handled = $false",
            "foreach ($verb in $verbs)",
            "{",
            "    $verbName = [string]$verb.Name",
            "    if (-not [string]::IsNullOrWhiteSpace($verbName) -and $verbName.Replace('&', '').Trim().Contains('Eject'))",
            "    {",
            "        $verb.DoIt()",
            "        $handled = $true",
            "        break",
            "    }",
            "}",
            "if (-not $handled) { $item.InvokeVerb('Eject') }",
            "Write-Output \"Eject requested for $displayName.\"");
    }

    private static string BuildForceDismountScript()
    {
        return string.Join('\n',
            "$driveName = ('{0}:' -f $driveLetter)",
            "Import-Module Storage -ErrorAction SilentlyContinue",
            "$dismountVolume = Get-Command -Name Dismount-Volume -ErrorAction SilentlyContinue",
            "if ($null -ne $dismountVolume)",
            "{",
            "    Dismount-Volume -DriveLetter $driveLetter -Force -Confirm:$false -ErrorAction Stop | Out-Null",
            "    Write-Output 'Force dismount used Dismount-Volume.'",
            "}",
            "else",
            "{",
            "    & fsutil.exe volume dismount $driveName | Out-Null",
            "    if ($LASTEXITCODE -ne 0) { throw \"fsutil volume dismount failed with exit code $LASTEXITCODE.\" }",
            "    Write-Output 'Force dismount used fsutil volume dismount.'",
            "}");
    }

    private static string BuildElevatedPowerShellWrapper(string script, string resultPath)
    {
        var escapedResultPath = EscapePowerShellSingleQuotedString(resultPath);
        var wrapper = string.Join('\n',
            "$ErrorActionPreference = 'Stop'",
            "$result = [ordered]@{ ExitCode = 0; Output = ''; Error = '' }",
            "try",
            "{",
            "    $output = & {",
            script.Trim(),
            "    } 2>&1 | Out-String",
            "    $result.Output = $output.Trim()",
            "}",
            "catch",
            "{",
            "    $result.ExitCode = 1",
            "    $result.Error = $_.Exception.Message",
            "}",
            $"$result | ConvertTo-Json -Compress | Set-Content -Path '{escapedResultPath}' -Encoding UTF8",
            "exit $result.ExitCode");

        return Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapper));
    }

    private static DriveActionCommandResult ReadElevatedPowerShellResult(string resultPath, int exitCode)
    {
        try
        {
            if (!File.Exists(resultPath))
            {
                return exitCode == 0
                    ? new DriveActionCommandResult(0, string.Empty, string.Empty)
                    : new DriveActionCommandResult(exitCode, string.Empty, "Administrator force action did not report details.");
            }

            var json = File.ReadAllText(resultPath);
            var result = JsonSerializer.Deserialize<ElevatedPowerShellResult>(json);
            if (result is null)
            {
                return exitCode == 0
                    ? new DriveActionCommandResult(0, string.Empty, string.Empty)
                    : new DriveActionCommandResult(exitCode, string.Empty, "Administrator force action did not report details.");
            }

            var finalExitCode = result.ExitCode == 0 ? exitCode : result.ExitCode;
            return new DriveActionCommandResult(
                finalExitCode,
                result.Output ?? string.Empty,
                result.Error ?? string.Empty);
        }
        catch (Exception ex)
        {
            return exitCode == 0
                ? new DriveActionCommandResult(0, string.Empty, string.Empty)
                : new DriveActionCommandResult(exitCode, string.Empty, $"Administrator force action completed but the result could not be read: {ex.Message}");
        }
        finally
        {
            DeleteTemporaryFile(resultPath);
        }
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Temp cleanup is best-effort only.
        }
    }

    private static bool IsCurrentProcessAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool WaitForDriveLetterRelease(
        string driveLetter,
        TimeSpan timeout,
        Func<string, bool> driveLetterAvailable)
    {
        var normalized = NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        var deadline = DateTimeOffset.UtcNow.Add(timeout);
        do
        {
            if (driveLetterAvailable(normalized))
            {
                return true;
            }

            Thread.Sleep(EjectVerificationPollMilliseconds);
        }
        while (DateTimeOffset.UtcNow < deadline);

        return driveLetterAvailable(normalized);
    }

    private static string EscapePowerShellSingleQuotedString(string value) =>
        value.Replace("'", "''", StringComparison.Ordinal);

    private static bool IsDriveLetterAvailable(string driveLetter)
    {
        var normalized = NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        return !DriveInfo.GetDrives().Any(drive =>
            drive.Name.StartsWith(normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static DriveActionResult TryEjectWithShell(ExternalDriveInfo drive)
    {
        if (string.IsNullOrWhiteSpace(drive.DriveLetter))
        {
            return DriveActionResult.Fail("Drive does not have a valid drive letter.");
        }

        try
        {
            dynamic? shell = ShellComInterop.CreateShellApplication();
            dynamic? computer = shell?.Namespace(17);
            if (computer is null)
            {
                return DriveActionResult.Fail("Windows shell eject support is not available.");
            }

            dynamic? item = computer.ParseName(drive.RootPath) ?? computer.ParseName(drive.DriveLetter);
            if (item is null)
            {
                return DriveActionResult.Fail($"Eject is not available for {drive.DisplayName}.");
            }

            foreach (object verbObject in item.Verbs())
            {
                dynamic verb = verbObject;
                var verbName = Convert.ToString(verb.Name)?.Replace("&", string.Empty, StringComparison.Ordinal).Trim();
                if (verbName?.Contains("Eject", StringComparison.OrdinalIgnoreCase) == true)
                {
                    verb.DoIt();
                    return DriveActionResult.Ok($"Eject requested for {drive.DisplayName}.");
                }
            }

            item.InvokeVerb("Eject");
            return DriveActionResult.Ok($"Eject requested for {drive.DisplayName}.");
        }
        catch (Exception ex)
        {
            return DriveActionResult.Fail($"Could not request eject: {ex.Message}");
        }
    }

    private static string CreateMountVolFailureMessage(string prefix, DriveActionCommandResult result)
    {
        var details = result.Message;
        return string.IsNullOrWhiteSpace(details) ? $"{prefix}." : $"{prefix}: {details}";
    }

    private static string CreateForceAwareFailureMessage(
        string prefix,
        DriveActionCommandResult actionResult,
        DriveActionCommandResult? forceResult)
    {
        var message = CreateMountVolFailureMessage(prefix, actionResult);
        if (forceResult is null || forceResult.Success)
        {
            return message;
        }

        return $"{message} Force dismount also reported: {forceResult.Message}";
    }

    private static string CreateForceAwareSuccessMessage(string prefix, DriveActionCommandResult? forceResult)
    {
        if (forceResult?.Success == true)
        {
            return prefix;
        }

        var detail = string.IsNullOrWhiteSpace(forceResult?.Message)
            ? "Windows did not confirm the force dismount."
            : forceResult.Message;
        return $"{prefix} Force dismount reported: {detail}";
    }

    private static string NormalizeRootPath(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return string.Empty;
        }

        var driveLetter = NormalizeDriveLetter(rootPath);
        return string.IsNullOrWhiteSpace(driveLetter) ? string.Empty : ToRootPath(driveLetter);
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

    private static string ToRootPath(string driveLetter) => $"{NormalizeDriveLetter(driveLetter)}\\";

    private sealed record ElevatedPowerShellResult(int ExitCode, string? Output, string? Error);
}
