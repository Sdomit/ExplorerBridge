using ExplorerBridge.Models;
using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class DriveUsageServiceTests
{
    [Fact]
    public void ScanGroupsHandlesByProcessAndSkipsSystemAndCurrentProcess()
    {
        using var workspace = new TestWorkspace();
        var closeRequests = new List<int>();
        var service = new DriveUsageService(
            new LogService(Path.Combine(workspace.Root, "logs")),
            handleScanner: _ =>
            [
                new DriveUsageHandle(4, @"E:\system.lock"),
                new DriveUsageHandle(Environment.ProcessId, @"E:\self.lock"),
                new DriveUsageHandle(1234, @"E:\project\clip.mov"),
                new DriveUsageHandle(1234, @"E:\project\audio.wav"),
                new DriveUsageHandle(5678, @"C:\not-on-drive.txt")
            ],
            processInfoResolver: pid => pid == 1234
                ? new DriveUsageProcessInfo(pid, "editor", "Editor", @"C:\Apps\editor.exe", true, false)
                : null,
            closeRequester: (_, process) =>
            {
                closeRequests.Add(process.ProcessId);
                return true;
            });

        var report = service.Scan(CreateDrive());

        var blocker = Assert.Single(report.Blockers);
        Assert.Equal(1234, blocker.ProcessId);
        Assert.Equal(2, blocker.HandleCount);
        Assert.Equal(2, blocker.SamplePaths.Count);
        Assert.Empty(closeRequests);
    }

    [Fact]
    public void RequestCloseSkipsUnclosableProcessesAndRequestsGracefulCloseOnlyForClosableProcesses()
    {
        using var workspace = new TestWorkspace();
        var closeRequests = new List<int>();
        var service = new DriveUsageService(
            new LogService(Path.Combine(workspace.Root, "logs")),
            handleScanner: _ => [],
            processInfoResolver: _ => null,
            closeRequester: (_, process) =>
            {
                closeRequests.Add(process.ProcessId);
                return true;
            });

        var result = service.RequestClose(@"E:\", [
            new DriveUsageProcess
            {
                ProcessId = 111,
                ProcessName = "closable",
                CanRequestClose = true
            },
            new DriveUsageProcess
            {
                ProcessId = 222,
                ProcessName = "worker",
                CanRequestClose = false
            }
        ]);

        Assert.Equal([111], closeRequests);
        Assert.Single(result.Closed);
        Assert.Single(result.Skipped);
        Assert.Empty(result.Failed);
    }

    private static ExternalDriveInfo CreateDrive() => new()
    {
        DriveLetter = "E:",
        RootPath = @"E:\",
        VolumeLabel = "MEDIA",
        FileSystem = "NTFS",
        Model = "USB SSD",
        DetectedType = "External SSD"
    };
}
