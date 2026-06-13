using ExplorerBridge.Models;
using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class DriveActionServiceTests
{
    [Fact]
    public void UnmountRecordsVolumeAndRemovesDriveLetterMountPoint()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var commands = new List<IReadOnlyList<string>>();
        var service = CreateService(
            workspace,
            settingsService,
            commands,
            volumeName: @"\\?\Volume{abc}\");

        var result = service.Unmount(CreateDrive());

        Assert.True(result.Success);
        Assert.Equal([@"E:\", "/d"], commands.Single());
        var unmountedDrive = Assert.Single(settingsService.Current.UnmountedDrives);
        Assert.Equal(@"\\?\Volume{abc}\", unmountedDrive.VolumeName);
        Assert.Equal("E:", unmountedDrive.PreferredDriveLetter);
        Assert.Equal("MEDIA", unmountedDrive.VolumeLabel);
    }

    [Fact]
    public void ForceUnmountRunsPowerShellDismountBeforeRemovingDriveLetter()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var commands = new List<IReadOnlyList<string>>();
        var powerShellCommands = new List<IReadOnlyList<string>>();
        var service = CreateService(
            workspace,
            settingsService,
            commands,
            powerShellCommands: powerShellCommands);

        var result = service.Unmount(CreateDrive(), force: true);

        Assert.True(result.Success);
        Assert.Equal([@"E:\", "/d"], commands.Single());
        var powerShellCommand = Assert.Single(powerShellCommands);
        Assert.Contains(powerShellCommand, argument => argument.Contains("Get-Command -Name Dismount-Volume", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("Dismount-Volume", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("fsutil.exe volume dismount", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("-Force", StringComparison.Ordinal));
    }

    [Fact]
    public void ForceUnmountRequestsElevationWhenCurrentProcessIsNotAdministrator()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var commands = new List<IReadOnlyList<string>>();
        var powerShellCommands = new List<IReadOnlyList<string>>();
        var elevatedScripts = new List<string>();
        var service = CreateService(
            workspace,
            settingsService,
            commands,
            powerShellCommands: powerShellCommands,
            elevatedScripts: elevatedScripts,
            isAdministrator: () => false);

        var result = service.Unmount(CreateDrive(), force: true);

        Assert.True(result.Success);
        Assert.Empty(commands);
        Assert.Empty(powerShellCommands);
        var script = Assert.Single(elevatedScripts);
        Assert.Contains("Get-Command -Name Dismount-Volume", script);
        Assert.Contains("Dismount-Volume", script);
        Assert.Contains("fsutil.exe volume dismount", script);
        Assert.Contains("mountvol.exe", script);
        Assert.Single(settingsService.Current.UnmountedDrives);
    }

    [Fact]
    public void MountRestoresPreferredDriveLetterAndRemovesRecord()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        settingsService.Current.UnmountedDrives.Add(CreateUnmountedDrive());
        settingsService.Save();
        var commands = new List<IReadOnlyList<string>>();
        var service = CreateService(workspace, settingsService, commands);

        var result = service.Mount(settingsService.Current.UnmountedDrives.Single());

        Assert.True(result.Success);
        Assert.Equal([@"E:\", @"\\?\Volume{abc}\"], commands.Single());
        Assert.Empty(settingsService.Current.UnmountedDrives);
    }

    [Fact]
    public void MountUsesAnotherLetterWhenPreferredLetterIsBusy()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        settingsService.Current.UnmountedDrives.Add(CreateUnmountedDrive());
        settingsService.Save();
        var commands = new List<IReadOnlyList<string>>();
        var service = CreateService(
            workspace,
            settingsService,
            commands,
            driveLetterAvailable: letter => letter.Equals("F:", StringComparison.OrdinalIgnoreCase));

        var result = service.Mount(settingsService.Current.UnmountedDrives.Single());

        Assert.True(result.Success);
        Assert.Equal([@"F:\", @"\\?\Volume{abc}\"], commands.Single());
    }

    [Fact]
    public void EjectUsesInjectedRunner()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            ejectRunner: drive => DriveActionResult.Ok($"Eject requested for {drive.DisplayName}."),
            driveLetterReleasedWaiter: (_, _) => true);

        var result = service.Eject(CreateDrive());

        Assert.True(result.Success);
        Assert.Contains("Eject completed", result.Message);
    }

    [Fact]
    public void EjectReportsStillMountedWhenDriveLetterDoesNotRelease()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            ejectRunner: drive => DriveActionResult.Ok($"Eject requested for {drive.DisplayName}."),
            driveLetterReleasedWaiter: (_, _) => false);

        var result = service.Eject(CreateDrive());

        Assert.False(result.Success);
        Assert.Contains("still mounted", result.Message);
    }

    [Fact]
    public void ForceEjectRunsPowerShellDismountBeforeShellEject()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var powerShellCommands = new List<IReadOnlyList<string>>();
        var ejectRequested = false;
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            powerShellRunner: arguments =>
            {
                powerShellCommands.Add(arguments.ToArray());
                return new DriveActionCommandResult(0, "ok", string.Empty);
            },
            ejectRunner: drive =>
            {
                ejectRequested = true;
                return DriveActionResult.Ok($"Eject requested for {drive.DisplayName}.");
            },
            isAdministrator: () => true,
            driveLetterReleasedWaiter: (_, _) => true);

        var result = service.Eject(CreateDrive(), force: true);

        Assert.True(result.Success);
        Assert.True(ejectRequested);
        var powerShellCommand = Assert.Single(powerShellCommands);
        Assert.Contains(powerShellCommand, argument => argument.Contains("Get-Command -Name Dismount-Volume", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("Dismount-Volume", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("fsutil.exe volume dismount", StringComparison.Ordinal));
        Assert.Contains(powerShellCommand, argument => argument.Contains("-Force", StringComparison.Ordinal));
    }

    [Fact]
    public void ForceEjectRequestsElevationWhenCurrentProcessIsNotAdministrator()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var elevatedScripts = new List<string>();
        var ejectRequested = false;
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            ejectRunner: _ =>
            {
                ejectRequested = true;
                return DriveActionResult.Ok("unexpected");
            },
            elevatedPowerShellRunner: script =>
            {
                elevatedScripts.Add(script);
                return new DriveActionCommandResult(0, "ok", string.Empty);
            },
            isAdministrator: () => false,
            driveLetterReleasedWaiter: (_, _) => true);

        var result = service.Eject(CreateDrive(), force: true);

        Assert.True(result.Success);
        Assert.False(ejectRequested);
        var script = Assert.Single(elevatedScripts);
        Assert.Contains("Get-Command -Name Dismount-Volume", script);
        Assert.Contains("Dismount-Volume", script);
        Assert.Contains("fsutil.exe volume dismount", script);
        Assert.Contains("InvokeVerb('Eject')", script);
    }

    [Fact]
    public void ForceEjectReportsStillMountedWhenDriveLetterDoesNotRelease()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            powerShellRunner: _ => new DriveActionCommandResult(0, "ok", string.Empty),
            ejectRunner: drive => DriveActionResult.Ok($"Eject requested for {drive.DisplayName}."),
            isAdministrator: () => true,
            driveLetterReleasedWaiter: (_, _) => false);

        var result = service.Eject(CreateDrive(), force: true);

        Assert.False(result.Success);
        Assert.Contains("still mounted", result.Message);
    }

    [Fact]
    public void ForceEjectReportsFailureWhenDismountAndEjectFail()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            powerShellRunner: _ => new DriveActionCommandResult(1, string.Empty, "access denied"),
            ejectRunner: _ => DriveActionResult.Fail("busy"),
            isAdministrator: () => true);

        var result = service.Eject(CreateDrive(), force: true);

        Assert.False(result.Success);
        Assert.Contains("busy", result.Message);
        Assert.Contains("access denied", result.Message);
    }

    private static DriveActionService CreateService(
        TestWorkspace workspace,
        SettingsService settingsService,
        List<IReadOnlyList<string>> commands,
        string volumeName = @"\\?\Volume{abc}\",
        List<IReadOnlyList<string>>? powerShellCommands = null,
        Func<string, bool>? driveLetterAvailable = null,
        List<string>? elevatedScripts = null,
        Func<bool>? isAdministrator = null)
    {
        return new DriveActionService(
            settingsService,
            new LogService(Path.Combine(workspace.Root, "drive-action-logs")),
            volumeNameResolver: _ => volumeName,
            mountVolRunner: arguments =>
            {
                commands.Add(arguments.ToArray());
                return new DriveActionCommandResult(0, "ok", string.Empty);
            },
            powerShellRunner: arguments =>
            {
                powerShellCommands?.Add(arguments.ToArray());
                return new DriveActionCommandResult(0, "ok", string.Empty);
            },
            driveLetterAvailable: driveLetterAvailable ?? (_ => true),
            ejectRunner: drive => DriveActionResult.Ok($"Eject requested for {drive.DisplayName}."),
            elevatedPowerShellRunner: script =>
            {
                elevatedScripts?.Add(script);
                return new DriveActionCommandResult(0, "ok", string.Empty);
            },
            isAdministrator: isAdministrator ?? (() => true),
            driveLetterReleasedWaiter: (_, _) => true);
    }

    private static ExternalDriveInfo CreateDrive() => new()
    {
        DriveLetter = "E:",
        RootPath = @"E:\",
        VolumeLabel = "MEDIA",
        FileSystem = "exFAT",
        Model = "Samsung Portable SSD",
        DetectedType = "External SSD"
    };

    private static UnmountedDriveInfo CreateUnmountedDrive() => new()
    {
        VolumeName = @"\\?\Volume{abc}\",
        PreferredDriveLetter = "E:",
        VolumeLabel = "MEDIA",
        FileSystem = "exFAT",
        Model = "Samsung Portable SSD",
        DisplayName = "E: MEDIA"
    };
}
