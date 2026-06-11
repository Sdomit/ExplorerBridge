using System.Diagnostics;
using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class PathActionServiceTests
{
    [Fact]
    public void OpenTerminalPassesFolderAsStructuredArgumentAndWorkingDirectory()
    {
        using var workspace = new TestWorkspace();
        var folder = Path.Combine(workspace.Root, "folder") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(folder);
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var starts = new List<ProcessStartInfo>();
        var service = CreateService(workspace, settingsService, startInfo =>
        {
            starts.Add(startInfo);
            return starts.Count > 1;
        });

        var opened = service.OpenTerminal(folder, out var message);

        Assert.True(opened);
        Assert.Equal("Opened PowerShell.", message);
        Assert.Equal("wt.exe", starts[0].FileName);
        Assert.Equal(["-d", folder], starts[0].ArgumentList);
        Assert.Equal("powershell.exe", starts[1].FileName);
        Assert.Equal(["-NoExit"], starts[1].ArgumentList);
        Assert.Equal(folder, starts[1].WorkingDirectory);
    }

    [Fact]
    public void OpenCodePassesFolderAsStructuredShellArgument()
    {
        using var workspace = new TestWorkspace();
        var folder = Path.Combine(workspace.Root, "folder") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(folder);
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        settingsService.Current.CodeCommand = "code";
        settingsService.Save();
        ProcessStartInfo? started = null;
        var service = CreateService(workspace, settingsService, startInfo =>
        {
            started = startInfo;
            return true;
        });

        var opened = service.OpenCode(folder, out var message);

        Assert.True(opened);
        Assert.Equal("Opened in code editor.", message);
        Assert.NotNull(started);
        Assert.Equal("code", started.FileName);
        Assert.True(started.UseShellExecute);
        Assert.Equal([folder], started.ArgumentList);
    }

    private static PathActionService CreateService(
        TestWorkspace workspace,
        SettingsService settingsService,
        Func<ProcessStartInfo, bool> processStarter)
    {
        var logService = new LogService(Path.Combine(workspace.Root, "path-action-logs"));
        return new PathActionService(settingsService, logService, processStarter);
    }
}
