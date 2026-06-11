using System.IO;
using ExplorerBridge.Models;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.Services;

public sealed class RecentPathService
{
    private readonly SettingsService _settingsService;
    private readonly LogService _logService;

    public RecentPathService(SettingsService settingsService, LogService logService)
    {
        _settingsService = settingsService;
        _logService = logService;
    }

    public IReadOnlyList<RecentPathInfo> GetRecentPaths()
    {
        return _settingsService.Current.RecentPaths
            .Where(path => _settingsService.Current.ShowNetworkPaths || !PathUtility.IsNetworkPath(path.Path))
            .OrderByDescending(path => path.LastUsedDateTime)
            .Select(path => new RecentPathInfo
            {
                Path = path.Path,
                LastUsedDateTime = path.LastUsedDateTime,
                Source = path.Source
            })
            .ToList();
    }

    public void AddOrUpdate(string path, string source)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var normalizedPath = PathUtility.Normalize(path);
        var settings = _settingsService.Current;

        settings.RecentPaths.RemoveAll(existing =>
            string.Equals(existing.Path, normalizedPath, StringComparison.OrdinalIgnoreCase));

        settings.RecentPaths.Insert(0, new RecentPathInfo
        {
            Path = normalizedPath,
            Source = source,
            LastUsedDateTime = DateTimeOffset.Now
        });

        if (settings.RecentPaths.Count > settings.RememberRecentPathsCount)
        {
            settings.RecentPaths = settings.RecentPaths
                .OrderByDescending(item => item.LastUsedDateTime)
                .Take(settings.RememberRecentPathsCount)
                .ToList();
        }

        _settingsService.Save();
    }

    public int RemoveMissing()
    {
        var removed = _settingsService.Current.RecentPaths.RemoveAll(existing => !Directory.Exists(existing.Path));
        if (removed > 0)
        {
            _settingsService.Save();
            _logService.Info($"Missing recent paths removed: {removed}");
        }

        return removed;
    }

    public void Remove(string path)
    {
        _settingsService.Current.RecentPaths.RemoveAll(existing =>
            string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
        _settingsService.Save();
    }

    public void Clear()
    {
        _settingsService.Current.RecentPaths.Clear();
        _settingsService.Save();
        _logService.Info("Recent paths cleared");
    }
}
