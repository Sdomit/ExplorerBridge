using System.IO;
using System.Text.Json;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class SettingsService
{
    private const int MaxFavoritesCount = 50;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly LogService _logService;

    public SettingsService(LogService logService, string? settingsDirectory = null)
    {
        _logService = logService;

        SettingsDirectory = settingsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ExplorerBridge");
        SettingsPath = Path.Combine(SettingsDirectory, "settings.json");
        Current = AppSettings.CreateDefault();
    }

    public string SettingsDirectory { get; }

    public string SettingsPath { get; }

    public AppSettings Current { get; private set; }

    public AppSettings Load()
    {
        Directory.CreateDirectory(SettingsDirectory);

        if (!File.Exists(SettingsPath))
        {
            Current = AppSettings.CreateDefault();
            Save();
            return Current;
        }

        try
        {
            var json = File.ReadAllText(SettingsPath);
            Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.CreateDefault();
            Normalize(Current);
            Save();
            return Current;
        }
        catch (Exception ex)
        {
            _logService.Error("Settings file could not be read; backing up corrupt settings", ex);
            BackupCorruptSettings();
            Current = AppSettings.CreateDefault();
            Save();
            return Current;
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        Normalize(Current);
        var json = JsonSerializer.Serialize(Current, JsonOptions);
        File.WriteAllText(SettingsPath, json);
    }

    private void BackupCorruptSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }

            var backupPath = Path.Combine(
                SettingsDirectory,
                $"settings.bad-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");
            File.Copy(SettingsPath, backupPath, overwrite: false);
        }
        catch (Exception ex)
        {
            _logService.Error("Could not back up corrupt settings file", ex);
        }
    }

    private static void Normalize(AppSettings settings)
    {
        settings.HotkeyShowDrives ??= HotkeyDefinition.Create(HotkeyActions.ShowDrives, "D", ctrl: true, alt: true);
        settings.HotkeyQuickPalette ??= HotkeyDefinition.Create(HotkeyActions.QuickPalette, "Space", ctrl: true, alt: true);
        settings.HotkeyCapturePath ??= HotkeyDefinition.Create(HotkeyActions.CapturePath, "C", ctrl: true, alt: true);
        settings.HotkeyOpenPath ??= HotkeyDefinition.Create(HotkeyActions.OpenPath, "V", ctrl: true, alt: true);
        settings.HotkeyQuickJump ??= HotkeyDefinition.Create(HotkeyActions.QuickJump, "G", ctrl: true);

        settings.HotkeyShowDrives.Action = HotkeyActions.ShowDrives;
        settings.HotkeyQuickPalette.Action = HotkeyActions.QuickPalette;
        settings.HotkeyCapturePath.Action = HotkeyActions.CapturePath;
        settings.HotkeyOpenPath.Action = HotkeyActions.OpenPath;
        settings.HotkeyQuickJump.Action = HotkeyActions.QuickJump;

        settings.CodeCommand = string.IsNullOrWhiteSpace(settings.CodeCommand)
            ? "code"
            : settings.CodeCommand.Trim();

        if (settings.LowSpaceWarningPercent < 1)
        {
            settings.LowSpaceWarningPercent = 1;
        }
        else if (settings.LowSpaceWarningPercent > 90)
        {
            settings.LowSpaceWarningPercent = 90;
        }

        if (settings.RememberRecentPathsCount < 1)
        {
            settings.RememberRecentPathsCount = 10;
        }
        else if (settings.RememberRecentPathsCount > 50)
        {
            settings.RememberRecentPathsCount = 50;
        }

        settings.RecentPaths = NormalizeRecentPaths(settings.RecentPaths, settings.RememberRecentPathsCount);
        settings.FavoritePaths = NormalizeFavoritePaths(settings.FavoritePaths);
        settings.FavoriteDrives = NormalizeFavoriteDrives(settings.FavoriteDrives);
        settings.IncludedFixedDriveLetters = NormalizeIncludedFixedDriveLetters(settings.IncludedFixedDriveLetters);
        settings.UnmountedDrives = NormalizeUnmountedDrives(settings.UnmountedDrives);
        settings.ProjectWorkspaces = NormalizeProjectWorkspaces(settings.ProjectWorkspaces);
    }

    private static List<RecentPathInfo> NormalizeRecentPaths(List<RecentPathInfo>? recentPaths, int maxCount)
    {
        if (recentPaths is null)
        {
            return [];
        }

        return recentPaths
            .OfType<RecentPathInfo>()
            .Select(path =>
            {
                path.Path = NormalizeStoredPath(path.Path);
                path.Source = string.IsNullOrWhiteSpace(path.Source)
                    ? RecentPathSources.Manual
                    : CleanString(path.Source);
                return path;
            })
            .Where(path => !string.IsNullOrWhiteSpace(path.Path))
            .GroupBy(path => path.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(path => path.LastUsedDateTime).First())
            .OrderByDescending(path => path.LastUsedDateTime)
            .Take(maxCount)
            .ToList();
    }

    private static List<FavoritePathInfo> NormalizeFavoritePaths(List<FavoritePathInfo>? favoritePaths)
    {
        if (favoritePaths is null)
        {
            return [];
        }

        return favoritePaths
            .OfType<FavoritePathInfo>()
            .Select(path =>
            {
                path.Path = NormalizeStoredPath(path.Path);
                path.DisplayName = CleanString(path.DisplayName);
                if (string.IsNullOrWhiteSpace(path.DisplayName))
                {
                    path.DisplayName = GetPathDisplayName(path.Path);
                }

                return path;
            })
            .Where(path => !string.IsNullOrWhiteSpace(path.Path))
            .GroupBy(path => path.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(path => path.LastUsedDateTime ?? path.AddedDateTime).First())
            .OrderBy(path => path.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    private static List<FavoriteDriveInfo> NormalizeFavoriteDrives(List<FavoriteDriveInfo>? favoriteDrives)
    {
        if (favoriteDrives is null)
        {
            return [];
        }

        return favoriteDrives
            .OfType<FavoriteDriveInfo>()
            .Select(drive =>
            {
                drive.DriveLetter = CleanString(drive.DriveLetter);
                drive.RootPath = CleanString(drive.RootPath);
                drive.VolumeLabel = CleanString(drive.VolumeLabel);
                drive.Model = CleanString(drive.Model);
                drive.Alias = CleanString(drive.Alias);
                drive.DisplayName = CleanString(drive.DisplayName);
                if (string.IsNullOrWhiteSpace(drive.DisplayName))
                {
                    drive.DisplayName = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                        ? drive.RootPath
                        : $"{drive.DriveLetter} {drive.VolumeLabel}".Trim();
                }

                return drive;
            })
            .Where(drive =>
                !string.IsNullOrWhiteSpace(drive.RootPath) ||
                !string.IsNullOrWhiteSpace(drive.DriveLetter) ||
                !string.IsNullOrWhiteSpace(drive.VolumeLabel) ||
                !string.IsNullOrWhiteSpace(drive.Model))
            .GroupBy(CreateDriveFavoriteKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(drive => drive.LastSeenDateTime).First())
            .OrderBy(drive => drive.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    private static string GetPathDisplayName(string path)
    {
        try
        {
            var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var name = Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(name) ? path : name;
        }
        catch
        {
            return path;
        }
    }

    private static string CreateDriveFavoriteKey(FavoriteDriveInfo drive)
    {
        if (!string.IsNullOrWhiteSpace(drive.Model) && !string.IsNullOrWhiteSpace(drive.VolumeLabel))
        {
            return $"{drive.Model}|{drive.VolumeLabel}";
        }

        if (!string.IsNullOrWhiteSpace(drive.RootPath))
        {
            return drive.RootPath;
        }

        return drive.DriveLetter;
    }

    private static List<ProjectWorkspace> NormalizeProjectWorkspaces(List<ProjectWorkspace>? projectWorkspaces)
    {
        if (projectWorkspaces is null)
        {
            return [];
        }

        return projectWorkspaces
            .OfType<ProjectWorkspace>()
            .Where(project => !string.IsNullOrWhiteSpace(project.Name) || (project.Paths?.Count ?? 0) > 0)
            .Select(project =>
            {
                project.Id = string.IsNullOrWhiteSpace(project.Id)
                    ? Guid.NewGuid().ToString("N")
                    : CleanString(project.Id);
                project.Name = string.IsNullOrWhiteSpace(project.Name)
                    ? "Untitled Project"
                    : CleanString(project.Name);
                project.Paths = NormalizeProjectPaths(project.Paths);
                return project;
            })
            .GroupBy(project => project.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(project => project.LastUsedDateTime ?? project.CreatedDateTime).First())
            .OrderBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    private static List<ProjectPathEntry> NormalizeProjectPaths(List<ProjectPathEntry>? paths)
    {
        if (paths is null)
        {
            return [];
        }

        return paths
            .OfType<ProjectPathEntry>()
            .Select(path =>
            {
                path.Path = NormalizeStoredPath(path.Path);
                path.Label = string.IsNullOrWhiteSpace(path.Label)
                    ? GetPathDisplayName(path.Path)
                    : CleanString(path.Label);
                return path;
            })
            .Where(path => !string.IsNullOrWhiteSpace(path.Path))
            .GroupBy(path => path.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(path => path.AddedDateTime).First())
            .OrderBy(path => path.Label, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    private static List<UnmountedDriveInfo> NormalizeUnmountedDrives(List<UnmountedDriveInfo>? unmountedDrives)
    {
        if (unmountedDrives is null)
        {
            return [];
        }

        return unmountedDrives
            .OfType<UnmountedDriveInfo>()
            .Select(drive =>
            {
                drive.VolumeName = CleanString(drive.VolumeName);
                drive.PreferredDriveLetter = NormalizeDriveLetter(drive.PreferredDriveLetter);
                drive.VolumeLabel = CleanString(drive.VolumeLabel);
                drive.FileSystem = CleanString(drive.FileSystem);
                drive.Model = CleanString(drive.Model);
                drive.DisplayName = CleanString(drive.DisplayName);
                if (string.IsNullOrWhiteSpace(drive.DisplayName))
                {
                    drive.DisplayName = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                        ? drive.VolumeName
                        : $"{drive.PreferredDriveLetter} {drive.VolumeLabel}".Trim();
                }

                return drive;
            })
            .Where(drive => !string.IsNullOrWhiteSpace(drive.VolumeName))
            .GroupBy(drive => drive.VolumeName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(drive => drive.UnmountedDateTime).First())
            .OrderByDescending(drive => drive.UnmountedDateTime)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    private static string CleanString(string? value) => value?.Trim() ?? string.Empty;

    private static string NormalizeStoredPath(string? path) => CleanString(path).Trim('"');

    internal static List<string> NormalizeIncludedFixedDriveLetters(List<string>? driveLetters)
    {
        if (driveLetters is null)
        {
            return [];
        }

        return driveLetters
            .OfType<string>()
            .Select(NormalizeIncludedFixedDriveLetter)
            .Where(letter => !string.IsNullOrWhiteSpace(letter))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(letter => letter, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFavoritesCount)
            .ToList();
    }

    internal static string NormalizeIncludedFixedDriveLetter(string? driveLetter)
    {
        var normalized = NormalizeDriveLetter(driveLetter);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        var letter = normalized[0];
        return letter is >= 'D' and <= 'Z' ? normalized : string.Empty;
    }

    private static string NormalizeDriveLetter(string? driveLetter)
    {
        var trimmed = CleanString(driveLetter).TrimEnd('\\');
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
}
