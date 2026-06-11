using ExplorerBridge.Models;
using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class FavoriteServiceTests
{
    [Fact]
    public void AddPathTrimsQuotesAndReplacesExistingFavorite()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateFavoriteService(workspace, settingsService);

        service.AddPath("\"C:\\Work\\Renders\"");
        service.AddPath(@"c:\work\renders");

        var favorite = Assert.Single(settingsService.Current.FavoritePaths);
        Assert.Equal(@"c:\work\renders", favorite.Path);
        Assert.Equal("renders", favorite.DisplayName, ignoreCase: true);
    }

    [Fact]
    public void ToggleDrivePinsAndUnpinsDrive()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateFavoriteService(workspace, settingsService);
        var drive = CreateDrive();

        var pinned = service.ToggleDrive(drive);
        var unpinned = service.ToggleDrive(drive);

        Assert.True(pinned);
        Assert.False(unpinned);
        Assert.Empty(settingsService.Current.FavoriteDrives);
        Assert.False(drive.IsFavorite);
    }

    [Fact]
    public void FavoriteDriveMatchesStableModelAndVolumeWhenLetterChanges()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateFavoriteService(workspace, settingsService);

        service.AddOrUpdateDrive(CreateDrive(driveLetter: "E:", rootPath: @"E:\"));
        var sameDriveAtNewLetter = CreateDrive(driveLetter: "F:", rootPath: @"F:\");

        service.ApplyFavoriteFlags([sameDriveAtNewLetter]);

        Assert.True(sameDriveAtNewLetter.IsFavorite);
    }

    [Fact]
    public void RenameDrivePersistsAliasAndAppliesItOnRefresh()
    {
        using var workspace = new TestWorkspace();
        var settingsService = workspace.CreateSettingsService();
        settingsService.Load();
        var service = CreateFavoriteService(workspace, settingsService);
        var drive = CreateDrive(driveLetter: "E:", rootPath: @"E:\");

        service.RenameDrive(drive, "Camera Card");
        var sameDriveAtNewLetter = CreateDrive(driveLetter: "F:", rootPath: @"F:\");
        service.ApplyFavoriteFlags([sameDriveAtNewLetter]);

        Assert.True(sameDriveAtNewLetter.IsFavorite);
        Assert.Equal("Camera Card", sameDriveAtNewLetter.Alias);
        Assert.Equal("Camera Card", sameDriveAtNewLetter.DisplayName);
    }

    private static FavoriteService CreateFavoriteService(TestWorkspace workspace, SettingsService settingsService)
    {
        var logService = new LogService(Path.Combine(workspace.Root, "favorite-logs"));
        return new FavoriteService(settingsService, logService);
    }

    private static ExternalDriveInfo CreateDrive(
        string driveLetter = "E:",
        string rootPath = @"E:\",
        string volumeLabel = "MEDIA",
        string model = "Samsung Portable SSD")
    {
        return new ExternalDriveInfo
        {
            DriveLetter = driveLetter,
            RootPath = rootPath,
            VolumeLabel = volumeLabel,
            Model = model,
            DetectedType = "External SSD",
            FileSystem = "exFAT"
        };
    }
}
