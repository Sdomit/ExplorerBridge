using System.IO;
using System.Windows;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.ViewModels;
using ExplorerBridge.Views;

namespace ExplorerBridge;

public partial class App : System.Windows.Application
{
    private LogService? _logService;
    private SettingsService? _settingsService;
    private RecentPathService? _recentPathService;
    private ExternalDriveService? _externalDriveService;
    private ExplorerPathService? _explorerPathService;
    private ClipboardPathService? _clipboardPathService;
    private NotificationService? _notificationService;
    private TrayService? _trayService;
    private HotkeyService? _hotkeyService;
    private DeviceChangeWatcher? _deviceChangeWatcher;

    private DriveLauncherWindow? _driveLauncherWindow;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        _logService = new LogService();
        _logService.Info("App started");

        _settingsService = new SettingsService(_logService);
        _settingsService.Load();

        _recentPathService = new RecentPathService(_settingsService, _logService);
        _externalDriveService = new ExternalDriveService(_logService);
        _explorerPathService = new ExplorerPathService(_logService);
        _clipboardPathService = new ClipboardPathService(_logService);
        _notificationService = new NotificationService(_settingsService);

        _trayService = new TrayService(
            _recentPathService,
            ShowExternalDrives,
            CaptureCurrentExplorerPath,
            OpenBestKnownPath,
            ShowSettings,
            ExitApplication,
            OpenRecentPath);

        _hotkeyService = new HotkeyService(_logService);
        RegisterConfiguredHotkeys();

        _deviceChangeWatcher = new DeviceChangeWatcher(_logService);
        _deviceChangeWatcher.DeviceChanged += OnDeviceChanged;
        _deviceChangeWatcher.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _deviceChangeWatcher?.Dispose();
        _hotkeyService?.Dispose();
        _trayService?.Dispose();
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
            _notificationService is null ||
            _logService is null)
        {
            _notificationService?.Show("Drive launcher is disabled");
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_driveLauncherWindow?.IsVisible == true)
            {
                _driveLauncherWindow.Activate();
                _ = _driveLauncherWindow.ViewModel.RefreshAsync();
                return;
            }

            var viewModel = new DriveLauncherViewModel(_externalDriveService, _notificationService, _logService);
            var window = new DriveLauncherWindow(viewModel);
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

        if (!string.IsNullOrWhiteSpace(settings.LastCapturedPath))
        {
            if (Directory.Exists(settings.LastCapturedPath))
            {
                return new PathCandidate(settings.LastCapturedPath, RecentPathSources.Explorer);
            }

            _notificationService.Show("Path not found");
            return null;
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

        _notificationService.Show("No valid folder path found");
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

        if (_explorerPathService.OpenOrNavigateToPath(recentPath.Path, _settingsService.Current.OpenInNewWindowDefault, out var message))
        {
            _recentPathService.AddOrUpdate(recentPath.Path, RecentPathSources.Manual);
            _notificationService.Show($"Opened: {recentPath.Path}");
            return;
        }

        _notificationService.Show(message ?? "Path not found");
    }

    private void ShowSettings()
    {
        if (_settingsService is null || _recentPathService is null)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (_settingsWindow?.IsVisible == true)
            {
                _settingsWindow.Activate();
                return;
            }

            var viewModel = new SettingsViewModel(_settingsService, _recentPathService);
            viewModel.SettingsSaved += (_, _) => RegisterConfiguredHotkeys();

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

        Dispatcher.Invoke(() =>
        {
            if (_driveLauncherWindow?.IsVisible == true)
            {
                _ = _driveLauncherWindow.ViewModel.RefreshAsync();
            }
        });
    }

    private void ExitApplication()
    {
        Shutdown();
    }

    private sealed record PathCandidate(string Path, string Source);
}
