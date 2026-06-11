using System.IO;
using ExplorerBridge.Models;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.Services;

public sealed class FavoriteService
{
    private readonly SettingsService _settingsService;
    private readonly LogService _logService;

    public FavoriteService(SettingsService settingsService, LogService logService)
    {
        _settingsService = settingsService;
        _logService = logService;
    }

    public IReadOnlyList<FavoritePathInfo> GetFavoritePaths() =>
        _settingsService.Current.FavoritePaths
            .Where(path => _settingsService.Current.ShowNetworkPaths || !PathUtility.IsNetworkPath(path.Path))
            .OrderBy(path => path.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(path => new FavoritePathInfo
            {
                Path = path.Path,
                DisplayName = path.DisplayName,
                AddedDateTime = path.AddedDateTime,
                LastUsedDateTime = path.LastUsedDateTime
            })
            .ToList();

    public IReadOnlyList<FavoriteDriveInfo> GetFavoriteDrives() =>
        _settingsService.Current.FavoriteDrives
            .OrderBy(drive => drive.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(drive => new FavoriteDriveInfo
            {
                DriveLetter = drive.DriveLetter,
                RootPath = drive.RootPath,
                VolumeLabel = drive.VolumeLabel,
                Model = drive.Model,
                DisplayName = drive.DisplayName,
                Alias = drive.Alias,
                AddedDateTime = drive.AddedDateTime,
                LastSeenDateTime = drive.LastSeenDateTime
            })
            .ToList();

    public bool AddPath(string path)
    {
        var normalizedPath = PathUtility.Normalize(path);
        if (string.IsNullOrWhiteSpace(normalizedPath))
        {
            return false;
        }

        _settingsService.Current.FavoritePaths.RemoveAll(existing =>
            string.Equals(existing.Path, normalizedPath, StringComparison.OrdinalIgnoreCase));

        _settingsService.Current.FavoritePaths.Add(new FavoritePathInfo
        {
            Path = normalizedPath,
            DisplayName = PathUtility.GetDisplayName(normalizedPath),
            AddedDateTime = DateTimeOffset.Now
        });

        _settingsService.Save();
        _logService.Info($"Favorite path added: {normalizedPath}");
        return true;
    }

    public void MarkPathUsed(string path)
    {
        var favoritePath = _settingsService.Current.FavoritePaths.FirstOrDefault(existing =>
            string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
        if (favoritePath is null)
        {
            return;
        }

        favoritePath.LastUsedDateTime = DateTimeOffset.Now;
        _settingsService.Save();
    }

    public bool RemovePath(string path)
    {
        var removed = _settingsService.Current.FavoritePaths.RemoveAll(existing =>
            string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase)) > 0;

        if (removed)
        {
            _settingsService.Save();
            _logService.Info($"Favorite path removed: {path}");
        }

        return removed;
    }

    public int RemoveMissingFavoritePaths()
    {
        var removed = _settingsService.Current.FavoritePaths.RemoveAll(existing => !Directory.Exists(existing.Path));
        if (removed > 0)
        {
            _settingsService.Save();
            _logService.Info($"Missing favorite paths removed: {removed}");
        }

        return removed;
    }

    public void ClearFavoritePaths()
    {
        _settingsService.Current.FavoritePaths.Clear();
        _settingsService.Save();
        _logService.Info("Favorite paths cleared");
    }

    public void ClearFavoriteDrives()
    {
        _settingsService.Current.FavoriteDrives.Clear();
        _settingsService.Save();
        _logService.Info("Favorite drives cleared");
    }

    public void ApplyFavoriteFlags(IEnumerable<ExternalDriveInfo> drives)
    {
        foreach (var drive in drives)
        {
            var favorite = FindFavoriteDrive(drive);
            drive.IsFavorite = favorite is not null;
            drive.Alias = favorite?.Alias ?? string.Empty;
        }
    }

    public bool IsFavoriteDrive(ExternalDriveInfo drive) =>
        FindFavoriteDrive(drive) is not null;

    public bool ToggleDrive(ExternalDriveInfo drive)
    {
        if (IsFavoriteDrive(drive))
        {
            RemoveDrive(drive);
            drive.IsFavorite = false;
            return false;
        }

        AddOrUpdateDrive(drive);
        drive.IsFavorite = true;
        return true;
    }

    public void AddOrUpdateDrive(ExternalDriveInfo drive)
    {
        var existing = FindFavoriteDrive(drive);
        _settingsService.Current.FavoriteDrives.RemoveAll(favorite => MatchesDrive(favorite, drive));
        _settingsService.Current.FavoriteDrives.Add(new FavoriteDriveInfo
        {
            DriveLetter = drive.DriveLetter,
            RootPath = drive.RootPath,
            VolumeLabel = drive.VolumeLabel,
            Model = drive.Model,
            DisplayName = drive.SecondaryDisplayName,
            Alias = existing?.Alias ?? drive.Alias,
            AddedDateTime = existing?.AddedDateTime ?? DateTimeOffset.Now,
            LastSeenDateTime = DateTimeOffset.Now
        });

        _settingsService.Save();
        _logService.Info($"Favorite drive added: {drive.DisplayName}");
    }

    public bool RemoveDrive(ExternalDriveInfo drive)
    {
        var removed = _settingsService.Current.FavoriteDrives.RemoveAll(favorite => MatchesDrive(favorite, drive)) > 0;
        if (removed)
        {
            _settingsService.Save();
            _logService.Info($"Favorite drive removed: {drive.DisplayName}");
        }

        return removed;
    }

    public bool RenameDrive(ExternalDriveInfo drive, string alias)
    {
        var favorite = FindFavoriteDrive(drive);
        if (favorite is null)
        {
            AddOrUpdateDrive(drive);
            favorite = FindFavoriteDrive(drive);
        }

        if (favorite is null)
        {
            return false;
        }

        favorite.Alias = alias.Trim();
        drive.Alias = favorite.Alias;
        drive.IsFavorite = true;
        _settingsService.Save();
        _logService.Info($"Favorite drive alias updated: {drive.SecondaryDisplayName}");
        return true;
    }

    private FavoriteDriveInfo? FindFavoriteDrive(ExternalDriveInfo drive) =>
        _settingsService.Current.FavoriteDrives.FirstOrDefault(favorite => MatchesDrive(favorite, drive));

    private static bool MatchesDrive(FavoriteDriveInfo favorite, ExternalDriveInfo drive)
    {
        if (!string.IsNullOrWhiteSpace(favorite.Model) &&
            !string.IsNullOrWhiteSpace(drive.Model) &&
            string.Equals(favorite.Model, drive.Model, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(favorite.VolumeLabel) ||
                string.IsNullOrWhiteSpace(drive.VolumeLabel) ||
                string.Equals(favorite.VolumeLabel, drive.VolumeLabel, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(favorite.RootPath) &&
            string.Equals(favorite.RootPath, drive.RootPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(favorite.DriveLetter) &&
               string.Equals(favorite.DriveLetter, drive.DriveLetter, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(favorite.VolumeLabel, drive.VolumeLabel, StringComparison.OrdinalIgnoreCase);
    }

}
