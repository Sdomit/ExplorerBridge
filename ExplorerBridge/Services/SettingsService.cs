using System.IO;
using System.Text.Json;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly LogService _logService;

    public SettingsService(LogService logService)
    {
        _logService = logService;

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        SettingsDirectory = Path.Combine(appData, "ExplorerBridge");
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
        settings.HotkeyCapturePath ??= HotkeyDefinition.Create(HotkeyActions.CapturePath, "C", ctrl: true, alt: true);
        settings.HotkeyOpenPath ??= HotkeyDefinition.Create(HotkeyActions.OpenPath, "V", ctrl: true, alt: true);
        settings.HotkeyQuickJump ??= HotkeyDefinition.Create(HotkeyActions.QuickJump, "G", ctrl: true);

        settings.HotkeyShowDrives.Action = HotkeyActions.ShowDrives;
        settings.HotkeyCapturePath.Action = HotkeyActions.CapturePath;
        settings.HotkeyOpenPath.Action = HotkeyActions.OpenPath;
        settings.HotkeyQuickJump.Action = HotkeyActions.QuickJump;

        if (settings.RememberRecentPathsCount < 1)
        {
            settings.RememberRecentPathsCount = 10;
        }
        else if (settings.RememberRecentPathsCount > 50)
        {
            settings.RememberRecentPathsCount = 50;
        }

        settings.RecentPaths ??= [];
        if (settings.RecentPaths.Count > settings.RememberRecentPathsCount)
        {
            settings.RecentPaths = settings.RecentPaths
                .OrderByDescending(path => path.LastUsedDateTime)
                .Take(settings.RememberRecentPathsCount)
                .ToList();
        }
    }
}
