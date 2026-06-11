using ExplorerBridge.Models;

namespace ExplorerBridge.Tests;

public sealed class SettingsServiceTests
{
    [Fact]
    public void LoadCreatesDefaultSettingsFileInConfiguredDirectory()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();

        var settings = service.Load();

        Assert.True(File.Exists(service.SettingsPath));
        Assert.True(settings.EnableDriveLauncher);
        Assert.True(settings.EnablePathSync);
        Assert.True(settings.ShowToastNotifications);
        Assert.Equal(10, settings.RememberRecentPathsCount);
        Assert.Equal("Ctrl + Alt + D", settings.HotkeyShowDrives.DisplayText);
        Assert.Equal("Ctrl + Alt + SPACE", settings.HotkeyQuickPalette.DisplayText);
        Assert.True(settings.ShowDriveEventNotifications);
        Assert.False(settings.EnableForceDriveActions);
        Assert.True(settings.EnableOpenTerminalAction);
        Assert.True(settings.EnableOpenCodeAction);
        Assert.Equal("code", settings.CodeCommand);
    }

    [Fact]
    public void SaveNormalizesRecentLimitAndHotkeyActions()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();
        service.Load();

        service.Current.RememberRecentPathsCount = 0;
        service.Current.HotkeyShowDrives.Action = "wrong-action";
        service.Save();

        Assert.Equal(10, service.Current.RememberRecentPathsCount);
        Assert.Equal(HotkeyActions.ShowDrives, service.Current.HotkeyShowDrives.Action);
    }

    [Fact]
    public void SaveNormalizesNewFeatureSettingsAndProjects()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();
        service.Load();

        service.Current.LowSpaceWarningPercent = 200;
        service.Current.CodeCommand = "  ";
        service.Current.IncludedFixedDriveLetters = [" c:\\ ", "E", "e:", "B:", "O:\\"];
        service.Current.ProjectWorkspaces =
        [
            new ProjectWorkspace
            {
                Id = "",
                Name = "  Media Project  ",
                Paths =
                [
                    new ProjectPathEntry { Label = "", Path = "\"C:\\Work\\Assets\"" },
                    new ProjectPathEntry { Label = "Assets Again", Path = @"c:\work\assets" }
                ]
            }
        ];

        service.Save();

        Assert.Equal(90, service.Current.LowSpaceWarningPercent);
        Assert.Equal("code", service.Current.CodeCommand);
        Assert.Equal(["E:", "O:"], service.Current.IncludedFixedDriveLetters);
        var project = Assert.Single(service.Current.ProjectWorkspaces);
        Assert.False(string.IsNullOrWhiteSpace(project.Id));
        Assert.Equal("Media Project", project.Name);
        var path = Assert.Single(project.Paths);
        Assert.Equal(@"c:\work\assets", path.Path);
        Assert.Equal("Assets Again", path.Label);
    }

    [Fact]
    public void SaveTrimsRecentPathsToConfiguredLimitByLastUsed()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();
        service.Load();

        service.Current.RememberRecentPathsCount = 2;
        service.Current.RecentPaths =
        [
            new RecentPathInfo { Path = @"C:\old", LastUsedDateTime = DateTimeOffset.Now.AddDays(-3) },
            new RecentPathInfo { Path = @"C:\newest", LastUsedDateTime = DateTimeOffset.Now },
            new RecentPathInfo { Path = @"C:\middle", LastUsedDateTime = DateTimeOffset.Now.AddDays(-1) }
        ];

        service.Save();

        Assert.Equal([@"C:\newest", @"C:\middle"], service.Current.RecentPaths.Select(path => path.Path));
    }

    [Fact]
    public void LoadBacksUpCorruptSettingsAndRestoresDefaults()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();
        Directory.CreateDirectory(service.SettingsDirectory);
        File.WriteAllText(service.SettingsPath, "{ this is not valid json");

        var settings = service.Load();

        Assert.True(settings.EnablePathSync);
        Assert.True(File.Exists(service.SettingsPath));
        Assert.Single(Directory.GetFiles(service.SettingsDirectory, "settings.bad-*.json"));
    }

    [Fact]
    public void LoadNormalizesNullNestedSettingsWithoutResettingEverything()
    {
        using var workspace = new TestWorkspace();
        var service = workspace.CreateSettingsService();
        Directory.CreateDirectory(service.SettingsDirectory);
        File.WriteAllText(
            service.SettingsPath,
            """
            {
              "enable_path_sync": false,
              "code_command": null,
              "recent_paths": [
                null,
                { "path": null, "source": null },
                { "path": "\"C:\\Work\"", "source": null }
              ],
              "favorite_paths": [
                null,
                { "path": "\"C:\\Fav\"", "display_name": null }
              ],
              "favorite_drives": [
                {
                  "drive_letter": null,
                  "root_path": null,
                  "volume_label": null,
                  "model": "  Camera SSD  ",
                  "display_name": null,
                  "alias": null
                }
              ],
              "included_fixed_drive_letters": [ null, "C:", " E:\\ ", "o" ],
              "unmounted_drives": [
                {
                  "volume_name": "  \\\\?\\Volume{abc}\\  ",
                  "preferred_drive_letter": null,
                  "volume_label": null,
                  "file_system": null,
                  "model": null,
                  "display_name": null
                }
              ],
              "project_workspaces": [
                null,
                {
                  "id": null,
                  "name": "  Media Project  ",
                  "paths": [
                    null,
                    { "label": null, "path": "\"C:\\Project\"" }
                  ]
                }
              ]
            }
            """);

        var settings = service.Load();

        Assert.False(settings.EnablePathSync);
        Assert.Equal("code", settings.CodeCommand);
        Assert.Empty(Directory.GetFiles(service.SettingsDirectory, "settings.bad-*.json"));
        Assert.Equal(@"C:\Work", Assert.Single(settings.RecentPaths).Path);
        Assert.Equal(RecentPathSources.Manual, settings.RecentPaths.Single().Source);
        Assert.Equal(@"C:\Fav", Assert.Single(settings.FavoritePaths).Path);
        Assert.Equal("Camera SSD", Assert.Single(settings.FavoriteDrives).Model);
        Assert.Equal(["E:", "O:"], settings.IncludedFixedDriveLetters);
        Assert.Equal(@"\\?\Volume{abc}\", Assert.Single(settings.UnmountedDrives).VolumeName);
        var project = Assert.Single(settings.ProjectWorkspaces);
        Assert.False(string.IsNullOrWhiteSpace(project.Id));
        Assert.Equal("Media Project", project.Name);
        var projectPath = Assert.Single(project.Paths);
        Assert.Equal(@"C:\Project", projectPath.Path);
        Assert.Equal("Project", projectPath.Label);
    }
}
