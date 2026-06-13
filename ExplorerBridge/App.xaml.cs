using System.IO;
using System.Threading;
using System.Windows;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.ViewModels;
using ExplorerBridge.Views;

namespace ExplorerBridge;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\ExplorerBridge.SingleInstance";
    private const string ActivationEventName = @"Local\ExplorerBridge.Activate";

    private LogService? _logService;
    private SettingsService? _settingsService;
    private RecentPathService? _recentPathService;
    private FavoriteService? _favoriteService;
    private DriveActionService? _driveActionService;
    private DriveUsageService? _driveUsageService;
    private ProjectWorkspaceService? _projectWorkspaceService;
    private ExternalDriveService? _externalDriveService;
    private ExplorerPathService? _explorerPathService;
    private ClipboardPathService? _clipboardPathService;
    private DialogPathService? _dialogPathService;
    private PathActionService? _pathActionService;
    private NotificationService? _notificationService;
    private StartupService? _startupService;
    private TrayService? _trayService;
    private HotkeyService? _hotkeyService;
    private DeviceChangeWatcher? _deviceChangeWatcher;

    private DriveLauncherWindow? _driveLauncherWindow;
    private QuickPaletteWindow? _quickPaletteWindow;
    private ProjectWorkspacesWindow? _projectWorkspacesWindow;
    private DiagnosticsWindow? _diagnosticsWindow;
    private SettingsWindow? _settingsWindow;
    private readonly Dictionary<string, string> _knownDriveLabels = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _lowSpaceWarningKeys = new(StringComparer.OrdinalIgnoreCase);
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private EventWaitHandle? _activationEvent;
    private RegisteredWaitHandle? _activationRegistration;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!TryEnsureSingleInstance())
        {
            Shutdown();
            return;
        }

        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        _logService = new LogService();
        _logService.Info("App started");

        _settingsService = new SettingsService(_logService);
        _settingsService.Load();

        _recentPathService = new RecentPathService(_settingsService, _logService);
        _favoriteService = new FavoriteService(_settingsService, _logService);
        _driveActionService = new DriveActionService(_settingsService, _logService);
        _driveUsageService = new DriveUsageService(_logService);
        _projectWorkspaceService = new ProjectWorkspaceService(_settingsService, _logService);
        _externalDriveService = new ExternalDriveService(_logService, _settingsService);
        _explorerPathService = new ExplorerPathService(_logService);
        _clipboardPathService = new ClipboardPathService(_logService);
        _dialogPathService = new DialogPathService(_logService);
        _pathActionService = new PathActionService(_settingsService, _logService);
        _notificationService = new NotificationService(_settingsService);
        _startupService = new StartupService(_logService);

        _trayService = new TrayService(
            _recentPathService,
            _favoriteService,
            ShowExternalDrives,
            ShowQuickPalette,
            CaptureCurrentExplorerPath,
            OpenBestKnownPath,
            AddActiveExplorerPathToFavorites,
            ShowProjectWorkspaces,
            ShowDiagnostics,
            ShowSettings,
            ExitApplication,
            OpenFavoritePath,
            OpenRecentPath);

        _hotkeyService = new HotkeyService(_logService);
        RegisterConfiguredHotkeys();

        _deviceChangeWatcher = new DeviceChangeWatcher(_logService);
        _deviceChangeWatcher.DeviceChanged += OnDeviceChanged;
        _deviceChangeWatcher.Start();
        _ = RefreshKnownDriveSnapshotAsync(showNotifications: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _deviceChangeWatcher?.Dispose();
        _hotkeyService?.Dispose();
        _trayService?.Dispose();
        ReleaseSingleInstance();
        _logService?.Info("App exited");

        base.OnExit(e);
    }

    private void RegisterConfiguredHotkeys()
    {
        if (_settingsService is null || _hotkeyService is null || _notificationService is null)
        {
            return;
        }

        var actions = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase)
        {
            [HotkeyActions.ShowDrives] = ShowExternalDrives,
            [HotkeyActions.QuickPalette] = ShowQuickPalette,
            [HotkeyActions.CapturePath] = CaptureCurrentExplorerPath,
            [HotkeyActions.OpenPath] = OpenBestKnownPath,
            [HotkeyActions.QuickJump] = OpenBestKnownPath
        };

        var failures = _hotkeyService.RegisterConfiguredHotkeys(_settingsService.Current, actions);
        foreach (var failure in failures)
        {
            _notificationService.Show($"Shortcut already in use: {failure}");
        }
    }

    private void ShowExternalDrives()
    {
        if (_settingsService?.Current.EnableDriveLauncher != true ||
            _externalDriveService is null ||
            _favoriteService is null ||
            _driveActionService is null ||
            _driveUsageService is null ||
            _pathActionService is null ||
            _notificationService is null ||
            _logService is null)
        {
            _notificationService?.Show("Drive launcher is disabled");
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_driveLauncherWindow is not null)
            {
                BringWindowToFront(_driveLauncherWindow);
                _ = _driveLauncherWindow.ViewModel.RefreshAsync();
                return;
            }

            var viewModel = new DriveLauncherViewModel(
                _externalDriveService,
                _settingsService,
                _favoriteService,
                _driveActionService,
                _driveUsageService,
                _pathActionService,
                _notificationService,
                _logService);
            var window = new DriveLauncherWindow(viewModel, ShowSettings);
            viewModel.CloseRequested += (_, _) => window.Close();
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_driveLauncherWindow, window))
                {
                    _driveLauncherWindow = null;
                }
            };

            _driveLauncherWindow = window;
            window.Show();
            _ = viewModel.RefreshAsync();
        });
    }

    private void ShowQuickPalette()
    {
        if (_settingsService is null ||
            _externalDriveService is null ||
            _favoriteService is null ||
            _recentPathService is null ||
            _projectWorkspaceService is null ||
            _explorerPathService is null ||
            _clipboardPathService is null ||
            _dialogPathService is null ||
            _pathActionService is null ||
            _driveActionService is null ||
            _driveUsageService is null ||
            _notificationService is null ||
            _logService is null)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_quickPaletteWindow?.IsVisible == true)
            {
                BringWindowToFront(_quickPaletteWindow);
                _ = _quickPaletteWindow.ViewModel.RefreshAsync();
                return;
            }

            var viewModel = new QuickPaletteViewModel(
                _settingsService,
                _externalDriveService,
                _favoriteService,
                _recentPathService,
                _projectWorkspaceService,
                _explorerPathService,
                _clipboardPathService,
                _dialogPathService,
                _pathActionService,
                _driveActionService,
                _driveUsageService,
                _notificationService,
                _logService);
            var window = new QuickPaletteWindow(viewModel);
            viewModel.CloseRequested += (_, _) => window.Close();
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_quickPaletteWindow, window))
                {
                    _quickPaletteWindow = null;
                }
            };

            _quickPaletteWindow = window;
            window.Show();
            _ = viewModel.RefreshAsync();
        });
    }

    private void CaptureCurrentExplorerPath()
    {
        if (_settingsService?.Current.EnablePathSync != true ||
            _explorerPathService is null ||
            _recentPathService is null ||
            _notificationService is null)
        {
            _notificationService?.Show("Path sync is disabled");
            return;
        }

        var result = _explorerPathService.TryGetActiveExplorerPath();
        if (!result.Success || string.IsNullOrWhiteSpace(result.Path))
        {
            _notificationService.Show(result.Message ?? "This location cannot be captured.");
            return;
        }

        _settingsService.Current.LastCapturedPath = result.Path;
        _recentPathService.AddOrUpdate(result.Path, RecentPathSources.Explorer);
        _settingsService.Save();

        _notificationService.Show($"Captured: {result.Path}");
    }

    private void AddActiveExplorerPathToFavorites()
    {
        if (_explorerPathService is null ||
            _favoriteService is null ||
            _notificationService is null)
        {
            return;
        }

        var result = _explorerPathService.TryGetActiveExplorerPath();
        if (!result.Success || string.IsNullOrWhiteSpace(result.Path))
        {
            _notificationService.Show(result.Message ?? "No active File Explorer folder found.");
            return;
        }

        if (_favoriteService.AddPath(result.Path))
        {
            _notificationService.Show($"Pinned folder: {result.Path}");
        }
    }

    private void OpenBestKnownPath()
    {
        if (_settingsService?.Current.EnablePathSync != true ||
            _explorerPathService is null ||
            _clipboardPathService is null ||
            _recentPathService is null ||
            _notificationService is null)
        {
            _notificationService?.Show("Path sync is disabled");
            return;
        }

        var settings = _settingsService.Current;
        var candidate = ResolvePathCandidate(settings);
        if (candidate is null)
        {
            return;
        }

        if (settings.EnableDialogPathSupport && _dialogPathService?.HasActiveFileDialog() == true)
        {
            if (_dialogPathService.TryNavigateActiveFileDialog(candidate.Path, out var dialogMessage))
            {
                _recentPathService.AddOrUpdate(candidate.Path, candidate.Source);
                _settingsService.Save();
            }

            _notificationService.Show(dialogMessage);
            return;
        }

        if (!_explorerPathService.OpenOrNavigateToPath(candidate.Path, settings.OpenInNewWindowDefault, out var message))
        {
            _notificationService.Show(message ?? "Path not found");
            return;
        }

        _recentPathService.AddOrUpdate(candidate.Path, candidate.Source);
        _settingsService.Save();
        _notificationService.Show($"Opened: {candidate.Path}");
    }

    private PathCandidate? ResolvePathCandidate(AppSettings settings)
    {
        if (_notificationService is null || _clipboardPathService is null || _explorerPathService is null)
        {
            return null;
        }

        string? missingCapturedPath = null;
        if (!string.IsNullOrWhiteSpace(settings.LastCapturedPath))
        {
            if (Directory.Exists(settings.LastCapturedPath))
            {
                return new PathCandidate(settings.LastCapturedPath, RecentPathSources.Explorer);
            }

            missingCapturedPath = settings.LastCapturedPath;
            settings.LastCapturedPath = null;
            _settingsService?.Save();
        }

        var clipboardPath = _clipboardPathService.TryGetFolderPath();
        if (!string.IsNullOrWhiteSpace(clipboardPath))
        {
            return new PathCandidate(clipboardPath, RecentPathSources.Clipboard);
        }

        var activeExplorerPath = _explorerPathService.TryGetActiveExplorerPath();
        if (activeExplorerPath.Success && !string.IsNullOrWhiteSpace(activeExplorerPath.Path))
        {
            return new PathCandidate(activeExplorerPath.Path, RecentPathSources.Explorer);
        }

        _notificationService.Show(missingCapturedPath is null
            ? "No valid folder path found."
            : $"Captured path no longer exists: {missingCapturedPath}");
        return null;
    }

    private void OpenRecentPath(RecentPathInfo recentPath)
    {
        if (_explorerPathService is null ||
            _recentPathService is null ||
            _settingsService is null ||
            _notificationService is null)
        {
            return;
        }

        if (!Directory.Exists(recentPath.Path))
        {
            var result = System.Windows.MessageBox.Show(
                "This recent path no longer exists. Remove it from Recent Paths?",
                "ExplorerBridge",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                _recentPathService.Remove(recentPath.Path);
            }

            _notificationService.Show("Path not found");
            return;
        }

        if (_settingsService.Current.EnableDialogPathSupport && _dialogPathService?.HasActiveFileDialog() == true)
        {
            if (_dialogPathService.TryNavigateActiveFileDialog(recentPath.Path, out var dialogMessage))
            {
                _recentPathService.AddOrUpdate(recentPath.Path, RecentPathSources.Manual);
            }

            _notificationService.Show(dialogMessage);
            return;
        }

        if (_explorerPathService.OpenOrNavigateToPath(recentPath.Path, _settingsService.Current.OpenInNewWindowDefault, out var message))
        {
            _recentPathService.AddOrUpdate(recentPath.Path, RecentPathSources.Manual);
            _notificationService.Show($"Opened: {recentPath.Path}");
            return;
        }

        _notificationService.Show(message ?? "Path not found");
    }

    private void OpenFavoritePath(FavoritePathInfo favoritePath)
    {
        if (_explorerPathService is null ||
            _favoriteService is null ||
            _recentPathService is null ||
            _settingsService is null ||
            _notificationService is null)
        {
            return;
        }

        if (!Directory.Exists(favoritePath.Path))
        {
            var result = System.Windows.MessageBox.Show(
                "This favorite path no longer exists. Remove it from Favorite Paths?",
                "ExplorerBridge",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                _favoriteService.RemovePath(favoritePath.Path);
            }

            _notificationService.Show("Favorite path not found.");
            return;
        }

        if (_settingsService.Current.EnableDialogPathSupport && _dialogPathService?.HasActiveFileDialog() == true)
        {
            if (_dialogPathService.TryNavigateActiveFileDialog(favoritePath.Path, out var dialogMessage))
            {
                _favoriteService.MarkPathUsed(favoritePath.Path);
                _recentPathService.AddOrUpdate(favoritePath.Path, RecentPathSources.Favorite);
            }

            _notificationService.Show(dialogMessage);
            return;
        }

        if (_explorerPathService.OpenOrNavigateToPath(
                favoritePath.Path,
                _settingsService.Current.OpenInNewWindowDefault,
                out var message))
        {
            _favoriteService.MarkPathUsed(favoritePath.Path);
            _recentPathService.AddOrUpdate(favoritePath.Path, RecentPathSources.Favorite);
            _notificationService.Show($"Opened favorite: {favoritePath.Path}");
            return;
        }

        _notificationService.Show(message ?? "Favorite path not found.");
    }

    private void ShowProjectWorkspaces()
    {
        if (_projectWorkspaceService is null ||
            _explorerPathService is null ||
            _recentPathService is null ||
            _notificationService is null)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_projectWorkspacesWindow?.IsVisible == true)
            {
                BringWindowToFront(_projectWorkspacesWindow);
                return;
            }

            var viewModel = new ProjectWorkspacesViewModel(
                _projectWorkspaceService,
                _explorerPathService,
                _recentPathService,
                _notificationService);
            var window = new ProjectWorkspacesWindow(viewModel);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_projectWorkspacesWindow, window))
                {
                    _projectWorkspacesWindow = null;
                }
            };

            _projectWorkspacesWindow = window;
            window.Show();
        });
    }

    private void ShowDiagnostics()
    {
        if (_settingsService is null ||
            _logService is null ||
            _hotkeyService is null ||
            _externalDriveService is null)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_diagnosticsWindow?.IsVisible == true)
            {
                BringWindowToFront(_diagnosticsWindow);
                _ = _diagnosticsWindow.ViewModel.RefreshAsync();
                return;
            }

            var viewModel = new DiagnosticsViewModel(
                _settingsService,
                _logService,
                _hotkeyService,
                _externalDriveService);
            var window = new DiagnosticsWindow(viewModel);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_diagnosticsWindow, window))
                {
                    _diagnosticsWindow = null;
                }
            };

            _diagnosticsWindow = window;
            window.Show();
        });
    }

    private void ShowSettings()
    {
        var settingsService = _settingsService;
        var recentPathService = _recentPathService;
        var favoriteService = _favoriteService;
        var driveActionService = _driveActionService;
        var projectWorkspaceService = _projectWorkspaceService;
        var startupService = _startupService;

        if (settingsService is null ||
            recentPathService is null ||
            favoriteService is null ||
            driveActionService is null ||
            projectWorkspaceService is null ||
            startupService is null)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_settingsWindow?.IsVisible == true)
            {
                BringWindowToFront(_settingsWindow);
                return;
            }

            var viewModel = new SettingsViewModel(
                settingsService,
                recentPathService,
                favoriteService,
                driveActionService,
                projectWorkspaceService,
                startupService);
            viewModel.SettingsSaved += (_, _) => RegisterConfiguredHotkeys();
            viewModel.ProjectsRequested += (_, _) => ShowProjectWorkspaces();
            viewModel.DiagnosticsRequested += (_, _) => ShowDiagnostics();

            var window = new SettingsWindow(viewModel);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_settingsWindow, window))
                {
                    _settingsWindow = null;
                }
            };

            _settingsWindow = window;
            window.Show();
        });
    }

    private void OnDeviceChanged(object? sender, EventArgs e)
    {
        _logService?.Info("Device change detected");
        _ = RefreshKnownDriveSnapshotAsync(showNotifications: true);

        Dispatcher.Invoke(() =>
        {
            if (_driveLauncherWindow?.IsVisible == true)
            {
                _ = _driveLauncherWindow.ViewModel.RefreshAsync();
            }
        });
    }

    private async Task RefreshKnownDriveSnapshotAsync(bool showNotifications)
    {
        if (_externalDriveService is null || _settingsService is null)
        {
            return;
        }

        IReadOnlyList<ExternalDriveInfo> drives;
        try
        {
            drives = await Task.Run(_externalDriveService.GetExternalDrives);
        }
        catch (Exception ex)
        {
            _logService?.Error("Drive notification scan failed", ex);
            return;
        }

        Dispatcher.Invoke(() => UpdateDriveSnapshot(drives, showNotifications));
    }

    private void UpdateDriveSnapshot(IReadOnlyList<ExternalDriveInfo> drives, bool showNotifications)
    {
        var settings = _settingsService?.Current;
        var notificationService = _notificationService;
        if (settings is null)
        {
            return;
        }

        var nextLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var drive in drives)
        {
            nextLabels[CreateDriveKey(drive)] = drive.DisplayName;
        }

        if (showNotifications && settings.ShowDriveEventNotifications && notificationService is not null)
        {
            foreach (var drive in drives)
            {
                var key = CreateDriveKey(drive);
                if (!_knownDriveLabels.ContainsKey(key))
                {
                    notificationService.Show($"External drive connected: {drive.DisplayName}");
                }

                if (drive.TotalSizeBytes > 0 &&
                    drive.FreePercentage <= settings.LowSpaceWarningPercent &&
                    _lowSpaceWarningKeys.Add(key))
                {
                    notificationService.Show($"{drive.DisplayName} is low on space: {drive.FreePercentage}% free");
                }
                else if (drive.FreePercentage > settings.LowSpaceWarningPercent)
                {
                    _lowSpaceWarningKeys.Remove(key);
                }
            }

            foreach (var previous in _knownDriveLabels)
            {
                if (!nextLabels.ContainsKey(previous.Key))
                {
                    notificationService.Show($"External drive removed: {previous.Value}");
                    _lowSpaceWarningKeys.Remove(previous.Key);
                }
            }
        }

        _knownDriveLabels.Clear();
        foreach (var drive in nextLabels)
        {
            _knownDriveLabels[drive.Key] = drive.Value;
        }
    }

    private static string CreateDriveKey(ExternalDriveInfo drive)
    {
        if (!string.IsNullOrWhiteSpace(drive.Model) && !string.IsNullOrWhiteSpace(drive.VolumeLabel))
        {
            return $"{drive.Model}|{drive.VolumeLabel}";
        }

        return string.IsNullOrWhiteSpace(drive.RootPath) ? drive.DriveLetter : drive.RootPath;
    }

    private bool TryEnsureSingleInstance()
    {
        _singleInstanceMutex = new Mutex(false, SingleInstanceMutexName);
        try
        {
            _ownsSingleInstanceMutex = _singleInstanceMutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            _ownsSingleInstanceMutex = true;
        }

        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        if (!_ownsSingleInstanceMutex)
        {
            TrySignalActivationRequest();
            _activationEvent.Dispose();
            _activationEvent = null;
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            return false;
        }

        _activationRegistration = ThreadPool.RegisterWaitForSingleObject(
            _activationEvent,
            static (state, _) => ((App)state!).HandleActivationRequest(),
            this,
            Timeout.Infinite,
            executeOnlyOnce: false);

        return true;
    }

    private void HandleActivationRequest()
    {
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (_quickPaletteWindow?.IsVisible == true)
            {
                BringWindowToFront(_quickPaletteWindow);
                _ = _quickPaletteWindow.ViewModel.RefreshAsync();
                return;
            }

            if (_driveLauncherWindow is not null)
            {
                BringWindowToFront(_driveLauncherWindow);
                _ = _driveLauncherWindow.ViewModel.RefreshAsync();
                return;
            }

            if (_settingsWindow?.IsVisible == true)
            {
                BringWindowToFront(_settingsWindow);
                return;
            }

            if (_settingsService?.Current.EnableDriveLauncher == true)
            {
                ShowExternalDrives();
                return;
            }

            ShowSettings();
        });
    }

    private void TrySignalActivationRequest()
    {
        try
        {
            _activationEvent?.Set();
        }
        catch
        {
            // Best-effort only when another instance is already active.
        }
    }

    private void ReleaseSingleInstance()
    {
        _activationRegistration?.Unregister(null);
        _activationRegistration = null;

        _activationEvent?.Dispose();
        _activationEvent = null;

        if (_ownsSingleInstanceMutex)
        {
            try
            {
                _singleInstanceMutex?.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex may already be released during shutdown.
            }
        }

        _ownsSingleInstanceMutex = false;
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
    }

    private static void BringWindowToFront(Window window)
    {
        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        var wasTopmost = window.Topmost;
        window.Topmost = true;
        window.Activate();
        window.Topmost = wasTopmost;
        window.Focus();
    }

    private void ExitApplication()
    {
        Shutdown();
    }

    private sealed record PathCandidate(string Path, string Source);
}
