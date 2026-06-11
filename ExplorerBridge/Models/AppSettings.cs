using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class AppSettings
{
    [JsonPropertyName("hotkey_show_drives")]
    public HotkeyDefinition HotkeyShowDrives { get; set; } =
        HotkeyDefinition.Create(HotkeyActions.ShowDrives, "D", ctrl: true, alt: true);

    [JsonPropertyName("hotkey_quick_palette")]
    public HotkeyDefinition HotkeyQuickPalette { get; set; } =
        HotkeyDefinition.Create(HotkeyActions.QuickPalette, "Space", ctrl: true, alt: true);

    [JsonPropertyName("hotkey_capture_path")]
    public HotkeyDefinition HotkeyCapturePath { get; set; } =
        HotkeyDefinition.Create(HotkeyActions.CapturePath, "C", ctrl: true, alt: true);

    [JsonPropertyName("hotkey_open_path")]
    public HotkeyDefinition HotkeyOpenPath { get; set; } =
        HotkeyDefinition.Create(HotkeyActions.OpenPath, "V", ctrl: true, alt: true);

    [JsonPropertyName("hotkey_quick_jump")]
    public HotkeyDefinition HotkeyQuickJump { get; set; } =
        HotkeyDefinition.Create(HotkeyActions.QuickJump, "G", ctrl: true);

    [JsonPropertyName("open_in_new_window_default")]
    public bool OpenInNewWindowDefault { get; set; }

    [JsonPropertyName("show_toast_notifications")]
    public bool ShowToastNotifications { get; set; } = true;

    [JsonPropertyName("enable_path_sync")]
    public bool EnablePathSync { get; set; } = true;

    [JsonPropertyName("enable_drive_launcher")]
    public bool EnableDriveLauncher { get; set; } = true;

    [JsonPropertyName("show_network_paths")]
    public bool ShowNetworkPaths { get; set; }

    [JsonPropertyName("enable_dialog_path_support")]
    public bool EnableDialogPathSupport { get; set; }

    [JsonPropertyName("show_drive_event_notifications")]
    public bool ShowDriveEventNotifications { get; set; } = true;

    [JsonPropertyName("enable_force_drive_actions")]
    public bool EnableForceDriveActions { get; set; }

    [JsonPropertyName("low_space_warning_percent")]
    public int LowSpaceWarningPercent { get; set; } = 10;

    [JsonPropertyName("enable_open_terminal_action")]
    public bool EnableOpenTerminalAction { get; set; } = true;

    [JsonPropertyName("enable_open_code_action")]
    public bool EnableOpenCodeAction { get; set; } = true;

    [JsonPropertyName("code_command")]
    public string CodeCommand { get; set; } = "code";

    [JsonPropertyName("remember_recent_paths_count")]
    public int RememberRecentPathsCount { get; set; } = 10;

    [JsonPropertyName("start_with_windows")]
    public bool StartWithWindows { get; set; }

    [JsonPropertyName("last_captured_path")]
    public string? LastCapturedPath { get; set; }

    [JsonPropertyName("recent_paths")]
    public List<RecentPathInfo> RecentPaths { get; set; } = [];

    [JsonPropertyName("favorite_paths")]
    public List<FavoritePathInfo> FavoritePaths { get; set; } = [];

    [JsonPropertyName("favorite_drives")]
    public List<FavoriteDriveInfo> FavoriteDrives { get; set; } = [];

    [JsonPropertyName("included_fixed_drive_letters")]
    public List<string> IncludedFixedDriveLetters { get; set; } = [];

    [JsonPropertyName("unmounted_drives")]
    public List<UnmountedDriveInfo> UnmountedDrives { get; set; } = [];

    [JsonPropertyName("project_workspaces")]
    public List<ProjectWorkspace> ProjectWorkspaces { get; set; } = [];

    public IEnumerable<HotkeyDefinition> GetHotkeys()
    {
        yield return HotkeyShowDrives;
        yield return HotkeyQuickPalette;
        yield return HotkeyCapturePath;
        yield return HotkeyOpenPath;
        yield return HotkeyQuickJump;
    }

    public static AppSettings CreateDefault() => new();
}
