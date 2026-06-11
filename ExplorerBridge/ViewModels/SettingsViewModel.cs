using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly RecentPathService _recentPathService;
    private readonly FavoriteService _favoriteService;
    private readonly DriveActionService _driveActionService;
    private readonly ProjectWorkspaceService _projectWorkspaceService;
    private readonly StartupService _startupService;
    private string _networkFavoritePath = string.Empty;
    private string _fixedDriveLetter = string.Empty;
    private string _statusMessage = string.Empty;

    public SettingsViewModel(
        SettingsService settingsService,
        RecentPathService recentPathService,
        FavoriteService favoriteService,
        DriveActionService driveActionService,
        ProjectWorkspaceService projectWorkspaceService,
        StartupService startupService)
    {
        _settingsService = settingsService;
        _recentPathService = recentPathService;
        _favoriteService = favoriteService;
        _driveActionService = driveActionService;
        _projectWorkspaceService = projectWorkspaceService;
        _startupService = startupService;
        _settingsService.Current.StartWithWindows = _startupService.IsStartWithWindowsEnabled();

        LoadHotkeyEditors();
        RefreshStoredPathLists();

        SaveCommand = new RelayCommand(Save);
        ClearRecentPathsCommand = new RelayCommand(ClearRecentPaths);
        ClearFavoritePathsCommand = new RelayCommand(ClearFavoritePaths);
        ClearFavoriteDrivesCommand = new RelayCommand(ClearFavoriteDrives);
        ClearUnmountedDrivesCommand = new RelayCommand(ClearUnmountedDrives);
        RemoveRecentPathCommand = new RelayCommand(parameter => RemoveRecentPath(GetStoredPath(parameter)));
        RemoveFavoritePathCommand = new RelayCommand(parameter => RemoveFavoritePath(GetStoredPath(parameter)));
        PinRecentPathCommand = new RelayCommand(parameter => PinRecentPath(GetStoredPath(parameter)));
        CleanMissingPathsCommand = new RelayCommand(CleanMissingPaths);
        AddNetworkFavoriteCommand = new RelayCommand(AddNetworkFavorite);
        AddIncludedFixedDriveCommand = new RelayCommand(AddIncludedFixedDrive);
        RemoveIncludedFixedDriveCommand = new RelayCommand(parameter => RemoveIncludedFixedDrive(parameter as string));
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        OpenProjectsCommand = new RelayCommand(() => ProjectsRequested?.Invoke(this, EventArgs.Empty));
        OpenDiagnosticsCommand = new RelayCommand(() => DiagnosticsRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? SettingsSaved;

    public event EventHandler? ProjectsRequested;

    public event EventHandler? DiagnosticsRequested;

    public ObservableCollection<HotkeyEditorViewModel> Hotkeys { get; } = [];

    public ObservableCollection<StoredPathViewModel> RecentPaths { get; } = [];

    public ObservableCollection<StoredPathViewModel> FavoritePaths { get; } = [];

    public ObservableCollection<string> IncludedFixedDriveLetters { get; } = [];

    public ICommand SaveCommand { get; }

    public ICommand ClearRecentPathsCommand { get; }

    public ICommand ClearFavoritePathsCommand { get; }

    public ICommand ClearFavoriteDrivesCommand { get; }

    public ICommand ClearUnmountedDrivesCommand { get; }

    public ICommand RemoveRecentPathCommand { get; }

    public ICommand RemoveFavoritePathCommand { get; }

    public ICommand PinRecentPathCommand { get; }

    public ICommand CleanMissingPathsCommand { get; }

    public ICommand AddNetworkFavoriteCommand { get; }

    public ICommand AddIncludedFixedDriveCommand { get; }

    public ICommand RemoveIncludedFixedDriveCommand { get; }

    public ICommand OpenDataFolderCommand { get; }

    public ICommand OpenProjectsCommand { get; }

    public ICommand OpenDiagnosticsCommand { get; }

    public string ShowDrivesHotkey => _settingsService.Current.HotkeyShowDrives.DisplayText;

    public string QuickPaletteHotkey => _settingsService.Current.HotkeyQuickPalette.DisplayText;

    public string CapturePathHotkey => _settingsService.Current.HotkeyCapturePath.DisplayText;

    public string OpenPathHotkey => _settingsService.Current.HotkeyOpenPath.DisplayText;

    public string QuickJumpHotkey => _settingsService.Current.HotkeyQuickJump.DisplayText;

    public string LastCapturedPathDisplay =>
        string.IsNullOrWhiteSpace(_settingsService.Current.LastCapturedPath)
            ? "None"
            : _settingsService.Current.LastCapturedPath;

    public string RecentPathCountDisplay =>
        $"{_settingsService.Current.RecentPaths.Count} of {_settingsService.Current.RememberRecentPathsCount}";

    public string FavoritePathCountDisplay =>
        $"{_settingsService.Current.FavoritePaths.Count}";

    public string FavoriteDriveCountDisplay =>
        $"{_settingsService.Current.FavoriteDrives.Count}";

    public string UnmountedDriveCountDisplay =>
        $"{_settingsService.Current.UnmountedDrives.Count}";

    public string ProjectWorkspaceCountDisplay =>
        $"{_projectWorkspaceService.GetWorkspaces().Count}";

    public string IncludedFixedDriveCountDisplay =>
        $"{_settingsService.Current.IncludedFixedDriveLetters.Count}";

    public bool EnableDriveLauncher
    {
        get => _settingsService.Current.EnableDriveLauncher;
        set
        {
            if (_settingsService.Current.EnableDriveLauncher != value)
            {
                _settingsService.Current.EnableDriveLauncher = value;
                OnPropertyChanged();
            }
        }
    }

    public bool EnablePathSync
    {
        get => _settingsService.Current.EnablePathSync;
        set
        {
            if (_settingsService.Current.EnablePathSync != value)
            {
                _settingsService.Current.EnablePathSync = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ShowToastNotifications
    {
        get => _settingsService.Current.ShowToastNotifications;
        set
        {
            if (_settingsService.Current.ShowToastNotifications != value)
            {
                _settingsService.Current.ShowToastNotifications = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ShowNetworkPaths
    {
        get => _settingsService.Current.ShowNetworkPaths;
        set
        {
            if (_settingsService.Current.ShowNetworkPaths != value)
            {
                _settingsService.Current.ShowNetworkPaths = value;
                OnPropertyChanged();
                RefreshStoredPathLists();
            }
        }
    }

    public bool EnableDialogPathSupport
    {
        get => _settingsService.Current.EnableDialogPathSupport;
        set
        {
            if (_settingsService.Current.EnableDialogPathSupport != value)
            {
                _settingsService.Current.EnableDialogPathSupport = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ShowDriveEventNotifications
    {
        get => _settingsService.Current.ShowDriveEventNotifications;
        set
        {
            if (_settingsService.Current.ShowDriveEventNotifications != value)
            {
                _settingsService.Current.ShowDriveEventNotifications = value;
                OnPropertyChanged();
            }
        }
    }

    public bool EnableForceDriveActions
    {
        get => _settingsService.Current.EnableForceDriveActions;
        set
        {
            if (_settingsService.Current.EnableForceDriveActions != value)
            {
                _settingsService.Current.EnableForceDriveActions = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ForceDriveActionsStatusText));
            }
        }
    }

    public string ForceDriveActionsStatusText =>
        _driveActionService.IsRunningAsAdministrator
            ? "Force mode uses Windows force dismount before eject or unmount."
            : "Force mode uses a Windows administrator approval prompt before eject or unmount.";

    public bool EnableOpenTerminalAction
    {
        get => _settingsService.Current.EnableOpenTerminalAction;
        set
        {
            if (_settingsService.Current.EnableOpenTerminalAction != value)
            {
                _settingsService.Current.EnableOpenTerminalAction = value;
                OnPropertyChanged();
            }
        }
    }

    public bool EnableOpenCodeAction
    {
        get => _settingsService.Current.EnableOpenCodeAction;
        set
        {
            if (_settingsService.Current.EnableOpenCodeAction != value)
            {
                _settingsService.Current.EnableOpenCodeAction = value;
                OnPropertyChanged();
            }
        }
    }

    public string CodeCommand
    {
        get => _settingsService.Current.CodeCommand;
        set
        {
            if (_settingsService.Current.CodeCommand != value)
            {
                _settingsService.Current.CodeCommand = value;
                OnPropertyChanged();
            }
        }
    }

    public int LowSpaceWarningPercent
    {
        get => _settingsService.Current.LowSpaceWarningPercent;
        set
        {
            if (_settingsService.Current.LowSpaceWarningPercent != value)
            {
                _settingsService.Current.LowSpaceWarningPercent = value;
                OnPropertyChanged();
            }
        }
    }

    public int RememberRecentPathsCount
    {
        get => _settingsService.Current.RememberRecentPathsCount;
        set
        {
            if (_settingsService.Current.RememberRecentPathsCount != value)
            {
                _settingsService.Current.RememberRecentPathsCount = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(RecentPathCountDisplay));
            }
        }
    }

    public bool OpenInNewWindowDefault
    {
        get => _settingsService.Current.OpenInNewWindowDefault;
        set
        {
            if (_settingsService.Current.OpenInNewWindowDefault != value)
            {
                _settingsService.Current.OpenInNewWindowDefault = value;
                OnPropertyChanged();
            }
        }
    }

    public bool StartWithWindows
    {
        get => _settingsService.Current.StartWithWindows;
        set
        {
            if (_settingsService.Current.StartWithWindows != value)
            {
                _settingsService.Current.StartWithWindows = value;
                OnPropertyChanged();
            }
        }
    }

    public string NetworkFavoritePath
    {
        get => _networkFavoritePath;
        set => SetProperty(ref _networkFavoritePath, value);
    }

    public string FixedDriveLetter
    {
        get => _fixedDriveLetter;
        set => SetProperty(ref _fixedDriveLetter, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    private void Save()
    {
        if (!TryApplyHotkeys())
        {
            return;
        }

        var startupUpdated = _startupService.TrySetStartWithWindows(StartWithWindows, out var startupError);
        if (!startupUpdated)
        {
            _settingsService.Current.StartWithWindows = _startupService.IsStartWithWindowsEnabled();
            OnPropertyChanged(nameof(StartWithWindows));
        }

        _settingsService.Save();
        StatusMessage = startupUpdated
            ? "Settings saved"
            : $"Settings saved, but startup could not be changed: {startupError}";
        RefreshStoredPathLists();
        RefreshCounts();
        SettingsSaved?.Invoke(this, EventArgs.Empty);
    }

    private void ClearRecentPaths()
    {
        _recentPathService.Clear();
        StatusMessage = "Recent paths cleared";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void ClearFavoritePaths()
    {
        _favoriteService.ClearFavoritePaths();
        StatusMessage = "Favorite paths cleared";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void ClearFavoriteDrives()
    {
        _favoriteService.ClearFavoriteDrives();
        StatusMessage = "Favorite drives cleared";
        RefreshCounts();
    }

    private void ClearUnmountedDrives()
    {
        _driveActionService.ClearUnmountedDrives();
        StatusMessage = "Unmounted drive records cleared";
        RefreshCounts();
    }

    private void RemoveRecentPath(StoredPathViewModel? path)
    {
        if (path is null)
        {
            return;
        }

        _recentPathService.Remove(path.Path);
        StatusMessage = "Recent path removed";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void RemoveFavoritePath(StoredPathViewModel? path)
    {
        if (path is null)
        {
            return;
        }

        _favoriteService.RemovePath(path.Path);
        StatusMessage = "Favorite path removed";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void PinRecentPath(StoredPathViewModel? path)
    {
        if (path is null)
        {
            return;
        }

        _favoriteService.AddPath(path.Path);
        StatusMessage = "Pinned recent path";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void CleanMissingPaths()
    {
        var recentRemoved = _recentPathService.RemoveMissing();
        var favoriteRemoved = _favoriteService.RemoveMissingFavoritePaths();
        var total = recentRemoved + favoriteRemoved;
        StatusMessage = $"Removed {total} missing path record{(total == 1 ? string.Empty : "s")}";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void AddNetworkFavorite()
    {
        var path = NetworkFavoritePath.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusMessage = "Enter a network path first";
            return;
        }

        if (!PathUtility.IsNetworkPath(path))
        {
            StatusMessage = @"Network favorites must start with \\";
            return;
        }

        _favoriteService.AddPath(path);
        NetworkFavoritePath = string.Empty;
        StatusMessage = "Network favorite added";
        RefreshStoredPathLists();
        RefreshCounts();
    }

    private void AddIncludedFixedDrive()
    {
        var driveLetter = SettingsService.NormalizeIncludedFixedDriveLetter(FixedDriveLetter);
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            StatusMessage = "Enter a fixed drive letter from D: through Z:";
            return;
        }

        if (!_settingsService.Current.IncludedFixedDriveLetters.Contains(driveLetter, StringComparer.OrdinalIgnoreCase))
        {
            _settingsService.Current.IncludedFixedDriveLetters.Add(driveLetter);
            _settingsService.Save();
        }

        FixedDriveLetter = string.Empty;
        StatusMessage = $"Included fixed drive: {driveLetter}";
        RefreshIncludedFixedDrives();
        RefreshCounts();
    }

    private void RemoveIncludedFixedDrive(string? driveLetter)
    {
        if (string.IsNullOrWhiteSpace(driveLetter))
        {
            return;
        }

        var removed = _settingsService.Current.IncludedFixedDriveLetters.RemoveAll(letter =>
            string.Equals(letter, driveLetter, StringComparison.OrdinalIgnoreCase)) > 0;
        if (!removed)
        {
            return;
        }

        _settingsService.Save();
        StatusMessage = $"Removed fixed drive include: {driveLetter}";
        RefreshIncludedFixedDrives();
        RefreshCounts();
    }

    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(_settingsService.SettingsDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _settingsService.SettingsDirectory,
                UseShellExecute = true
            });
            StatusMessage = "Data folder opened";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open data folder: {ex.Message}";
        }
    }

    private void LoadHotkeyEditors()
    {
        Hotkeys.Clear();
        Hotkeys.Add(new HotkeyEditorViewModel("Show external drives", _settingsService.Current.HotkeyShowDrives));
        Hotkeys.Add(new HotkeyEditorViewModel("Quick palette", _settingsService.Current.HotkeyQuickPalette));
        Hotkeys.Add(new HotkeyEditorViewModel("Capture Explorer path", _settingsService.Current.HotkeyCapturePath));
        Hotkeys.Add(new HotkeyEditorViewModel("Open captured path", _settingsService.Current.HotkeyOpenPath));
        Hotkeys.Add(new HotkeyEditorViewModel("Quick jump", _settingsService.Current.HotkeyQuickJump));
    }

    private bool TryApplyHotkeys()
    {
        var enabledHotkeys = Hotkeys.Where(hotkey => hotkey.Enabled).ToList();
        var emptyKey = enabledHotkeys.FirstOrDefault(hotkey => string.IsNullOrWhiteSpace(hotkey.Key));
        if (emptyKey is not null)
        {
            StatusMessage = $"Shortcut key is missing: {emptyKey.Label}";
            return false;
        }

        var missingModifier = enabledHotkeys.FirstOrDefault(hotkey =>
            !hotkey.Ctrl && !hotkey.Alt && !hotkey.Shift && !hotkey.Win);
        if (missingModifier is not null)
        {
            StatusMessage = $"Shortcut needs a modifier: {missingModifier.Label}";
            return false;
        }

        var duplicate = enabledHotkeys
            .GroupBy(hotkey => hotkey.Signature, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            StatusMessage = $"Duplicate shortcut: {duplicate.First().DisplayText}";
            return false;
        }

        foreach (var hotkey in Hotkeys)
        {
            var definition = hotkey.ToDefinition();
            switch (definition.Action)
            {
                case HotkeyActions.ShowDrives:
                    _settingsService.Current.HotkeyShowDrives = definition;
                    break;
                case HotkeyActions.QuickPalette:
                    _settingsService.Current.HotkeyQuickPalette = definition;
                    break;
                case HotkeyActions.CapturePath:
                    _settingsService.Current.HotkeyCapturePath = definition;
                    break;
                case HotkeyActions.OpenPath:
                    _settingsService.Current.HotkeyOpenPath = definition;
                    break;
                case HotkeyActions.QuickJump:
                    _settingsService.Current.HotkeyQuickJump = definition;
                    break;
            }
        }

        return true;
    }

    private void RefreshStoredPathLists()
    {
        RecentPaths.Clear();
        foreach (var recentPath in _recentPathService.GetRecentPaths())
        {
            RecentPaths.Add(new StoredPathViewModel
            {
                Path = recentPath.Path,
                DisplayName = recentPath.Path,
                Source = recentPath.Source,
                Exists = recentPath.Exists,
                LastUsedDateTime = recentPath.LastUsedDateTime
            });
        }

        FavoritePaths.Clear();
        foreach (var favoritePath in _favoriteService.GetFavoritePaths())
        {
            FavoritePaths.Add(new StoredPathViewModel
            {
                Path = favoritePath.Path,
                DisplayName = favoritePath.MenuLabel,
                Source = PathUtility.IsNetworkPath(favoritePath.Path) ? "Network favorite" : "Favorite",
                Exists = favoritePath.Exists,
                LastUsedDateTime = favoritePath.LastUsedDateTime
            });
        }

        RefreshIncludedFixedDrives();
    }

    private void RefreshIncludedFixedDrives()
    {
        IncludedFixedDriveLetters.Clear();
        foreach (var driveLetter in _settingsService.Current.IncludedFixedDriveLetters)
        {
            IncludedFixedDriveLetters.Add(driveLetter);
        }
    }

    private void RefreshCounts()
    {
        OnPropertyChanged(nameof(LastCapturedPathDisplay));
        OnPropertyChanged(nameof(RecentPathCountDisplay));
        OnPropertyChanged(nameof(FavoritePathCountDisplay));
        OnPropertyChanged(nameof(FavoriteDriveCountDisplay));
        OnPropertyChanged(nameof(UnmountedDriveCountDisplay));
        OnPropertyChanged(nameof(ProjectWorkspaceCountDisplay));
        OnPropertyChanged(nameof(IncludedFixedDriveCountDisplay));
        OnPropertyChanged(nameof(ShowDrivesHotkey));
        OnPropertyChanged(nameof(QuickPaletteHotkey));
        OnPropertyChanged(nameof(CapturePathHotkey));
        OnPropertyChanged(nameof(OpenPathHotkey));
        OnPropertyChanged(nameof(QuickJumpHotkey));
    }

    private static StoredPathViewModel? GetStoredPath(object? parameter) => parameter as StoredPathViewModel;
}
