using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class ProjectWorkspaceServiceTests
{
    [Fact]
    public void AddPathReplacesDuplicatePathCaseInsensitively()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateService(workspace, settingsService);
        var project = service.AddWorkspace("Film");

        service.AddPath(project.Id, "Assets", @"C:\Work\Assets");
        service.AddPath(project.Id, "Assets Updated", @"c:\work\assets");

        var savedProject = Assert.Single(settingsService.Current.ProjectWorkspaces);
        var path = Assert.Single(savedProject.Paths);
        Assert.Equal("Assets Updated", path.Label);
        Assert.Equal(@"c:\work\assets", path.Path);
    }

    [Fact]
    public void RemoveMissingPathsKeepsExistingFolders()
    {
        using var workspace = new TestWorkspace();
        var existingFolder = Path.Combine(workspace.Root, "existing");
        Directory.CreateDirectory(existingFolder);
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateService(workspace, settingsService);
        var project = service.AddWorkspace("Work");
        service.AddPath(project.Id, "Existing", existingFolder);
        service.AddPath(project.Id, "Missing", Path.Combine(workspace.Root, "missing"));

        var removed = service.RemoveMissingPaths(project.Id);

        Assert.Equal(1, removed);
        var savedProject = Assert.Single(settingsService.Current.ProjectWorkspaces);
        var path = Assert.Single(savedProject.Paths);
        Assert.Equal(existingFolder, path.Path);
    }

    private static ProjectWorkspaceService CreateService(TestWorkspace workspace, SettingsService settingsService)
    {
        var logService = new LogService(Path.Combine(workspace.Root, "project-logs"));
        return new ProjectWorkspaceService(settingsService, logService);
    }
}
