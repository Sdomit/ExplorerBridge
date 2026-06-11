using ExplorerBridge.Models;
using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class RecentPathServiceTests
{
    [Fact]
    public void AddOrUpdateTrimsQuotesAndReplacesCaseInsensitiveMatch()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateRecentPathService(settingsService);

        service.AddOrUpdate("\"C:\\Temp\"", RecentPathSources.Explorer);
        service.AddOrUpdate(@"c:\temp", RecentPathSources.Clipboard);

        var recentPath = Assert.Single(settingsService.Current.RecentPaths);
        Assert.Equal(@"c:\temp", recentPath.Path);
        Assert.Equal(RecentPathSources.Clipboard, recentPath.Source);
    }

    [Fact]
    public void AddOrUpdateKeepsMostRecentPathsWithinConfiguredLimit()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        settingsService.Current.RememberRecentPathsCount = 2;
        settingsService.Save();
        var service = CreateRecentPathService(settingsService);

        service.AddOrUpdate(@"C:\one", RecentPathSources.Manual);
        service.AddOrUpdate(@"C:\two", RecentPathSources.Manual);
        service.AddOrUpdate(@"C:\three", RecentPathSources.Manual);

        Assert.Equal([@"C:\three", @"C:\two"], settingsService.Current.RecentPaths.Select(path => path.Path));
    }

    [Fact]
    public void RemoveAndClearPersistChanges()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateRecentPathService(settingsService);

        service.AddOrUpdate(@"C:\one", RecentPathSources.Manual);
        service.AddOrUpdate(@"C:\two", RecentPathSources.Manual);
        service.Remove(@"c:\one");
        service.Clear();

        Assert.Empty(settingsService.Current.RecentPaths);
    }

    [Fact]
    public void GetRecentPathsHidesNetworkPathsUntilEnabled()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateRecentPathService(settingsService);

        service.AddOrUpdate(@"\\server\share", RecentPathSources.Manual);
        service.AddOrUpdate(@"C:\local", RecentPathSources.Manual);

        Assert.Equal([@"C:\local"], service.GetRecentPaths().Select(path => path.Path));

        settingsService.Current.ShowNetworkPaths = true;
        settingsService.Save();

        Assert.Contains(service.GetRecentPaths(), path => path.Path == @"\\server\share");
    }

    private static RecentPathService CreateRecentPathService(SettingsService settingsService)
    {
        var logService = new LogService(Path.Combine(
            Path.GetDirectoryName(settingsService.SettingsDirectory)!,
            "recent-path-logs"));
        return new RecentPathService(settingsService, logService);
    }
}
