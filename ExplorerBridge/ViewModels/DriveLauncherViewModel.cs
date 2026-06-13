using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Data;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class DriveLauncherViewModel : ObservableObject
{
    private readonly ExternalDriveService _externalDriveService;
    private readonly SettingsService _settingsService;
    private readonly FavoriteService _favoriteService;
    private readonly DriveActionService _driveActionService;
    private readonly DriveUsageService _driveUsageService;
    private readonly PathActionService _pathActionService;
    private readonly NotificationService _notificationService;
    private readonly LogService _logService;
    private readonly List<ExternalDriveInfo> _allDrives = [];

    private string _searchText = string.Empty;
    private ExternalDriveInfo? _selectedDrive;
    private string _statusText = "Scanning drives...";
    private bool _isRefreshing;

    public DriveLauncherViewModel(
        ExternalDriveService externalDriveService,
        SettingsService settingsService,
        FavoriteService favoriteService,
        DriveActionService driveActionService,
        DriveUsageService driveUsageService,
        PathActionService pathActionService,
        NotificationService notificationService,
        LogService logService)
    {
        _externalDriveService = externalDriveService;
        _settingsService = settingsService;
        _favoriteService = favoriteService;
        _driveActionService = driveActionService;
        _driveUsageService = driveUsageService;
        _pathActionService = pathActionService;
        _notificationService = notificationService;
        _logService = logService;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        OpenCommand = new RelayCommand(parameter => OpenDrive(GetDrive(parameter), openInNewWindow: false));
        OpenNewCommand = new RelayCommand(parameter => OpenDrive(GetDrive(parameter), openInNewWindow: true));
        CopyPathCommand = new RelayCommand(parameter => CopyDrivePath(GetDrive(parameter)));
        ToggleFavoriteCommand = new RelayCommand(parameter => ToggleFavorite(GetDrive(parameter)));
        RenameDriveCommand = new RelayCommand(parameter => RenameDrive(GetDrive(parameter)));
        OpenTerminalCommand = new RelayCommand(parameter => OpenTerminal(GetDrive(parameter)));
        OpenCodeCommand = new RelayCommand(parameter => OpenCode(GetDrive(parameter)));
        UnmountCommand = new RelayCommand(parameter => _ = UnmountDriveAsync(GetDrive(parameter)));
        EjectCommand = new RelayCommand(parameter => _ = EjectDriveAsync(GetDrive(parameter)));
        MountCommand = new RelayCommand(parameter => _ = MountDriveAsync(GetUnmountedDrive(parameter)));

        DrivesView = CollectionViewSource.GetDefaultView(Drives);
        DrivesView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ExternalDriveInfo.DeviceCategory)));
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<ExternalDriveInfo> Drives { get; } = [];

    public ObservableCollection<UnmountedDriveInfo> UnmountedDrives { get; } = [];

    public ICollectionView DrivesView { get; }

    public ICommand RefreshCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand OpenNewCommand { get; }

    public ICommand CopyPathCommand { get; }

    public ICommand ToggleFavoriteCommand { get; }

    public ICommand RenameDriveCommand { get; }

    public ICommand OpenTerminalCommand { get; }

    public ICommand OpenCodeCommand { get; }

    public ICommand UnmountCommand { get; }

    public ICommand EjectCommand { get; }

    public ICommand MountCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    public ExternalDriveInfo? SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set => SetProperty(ref _isRefreshing, value);
    }

    public bool HasDrives => Drives.Count > 0;

    public bool HasUnmountedDrives => UnmountedDrives.Count > 0;

    public bool ForceDriveActions
    {
        get => _settingsService.Current.EnableForceDriveActions;
        set
        {
            if (_settingsService.Current.EnableForceDriveActions != value)
            {
                _settingsService.Current.EnableForceDriveActions = value;
                _settingsService.Save();
                OnPropertyChanged();
                OnPropertyChanged(nameof(ForceModeStatusText));
                OnPropertyChanged(nameof(UnmountButtonText));
                OnPropertyChanged(nameof(EjectButtonText));
            }
        }
    }

    public string ForceModeStatusText =>
        !ForceDriveActions
            ? "Safe mode: Windows decides when a drive can be removed"
            : _driveActionService.IsRunningAsAdministrator
                ? "Force mode on: Windows will be asked to force dismount before eject/unmount"
                : "Force mode on: ExplorerBridge will ask for administrator approval before forcing eject/unmount";

    public string UnmountButtonText => ForceDriveActions ? "Force Unmount" : "Unmount";

    public string EjectButtonText => ForceDriveActions ? "Force Eject" : "Eject";

    public async Task RefreshAsync()
    {
        IsRefreshing = true;
        StatusText = "Scanning drives...";

        try
        {
            var drives = await Task.Run(_externalDriveService.GetExternalDrives);
            _driveActionService.PruneMountedRecords(drives);
            _favoriteService.ApplyFavoriteFlags(drives);
            _allDrives.Clear();
            _allDrives.AddRange(drives);
            ApplyFilter();
            RefreshUnmountedDrives();

            if (_allDrives.Count == 0)
            {
                StatusText = HasUnmountedDrives ? "No mounted external drives found" : "No external drives found";
                _notificationService.Show(StatusText);
            }
            else
            {
                var unmountedText = HasUnmountedDrives
                    ? $", {UnmountedDrives.Count} unmounted"
                    : string.Empty;
                StatusText = $"{_allDrives.Count} mounted external drive{(_allDrives.Count == 1 ? string.Empty : "s")}{unmountedText}";
            }
        }
        catch (Exception ex)
        {
            _logService.Error("Drive refresh failed", ex);
            StatusText = "Drive scan failed";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    public void MoveSelection(int delta)
    {
        if (Drives.Count == 0)
        {
            return;
        }

        var currentIndex = SelectedDrive is null ? -1 : Drives.IndexOf(SelectedDrive);
        var nextIndex = currentIndex < 0 ? 0 : Math.Clamp(currentIndex + delta, 0, Drives.Count - 1);
        SelectedDrive = Drives[nextIndex];
    }

    public void OpenSelected(bool openInNewWindow) => OpenDrive(SelectedDrive, openInNewWindow);

    public void CopySelectedPath() => CopyDrivePath(SelectedDrive);

    private void ApplyFilter()
    {
        var previousSelection = SelectedDrive;
        Drives.Clear();

        var filtered = _allDrives
            .Where(MatchesSearch)
            .OrderBy(drive => drive.DeviceCategorySortOrder)
            .ThenByDescending(drive => drive.IsFavorite)
            .ThenBy(drive => drive.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var drive in filtered)
        {
            Drives.Add(drive);
        }

        SelectedDrive = Drives.FirstOrDefault(drive => ReferenceEquals(drive, previousSelection)) ?? Drives.FirstOrDefault();
        OnPropertyChanged(nameof(HasDrives));
    }

    private void RefreshUnmountedDrives()
    {
        UnmountedDrives.Clear();
        foreach (var drive in _driveActionService.GetUnmountedDrives())
        {
            UnmountedDrives.Add(drive);
        }

        OnPropertyChanged(nameof(HasUnmountedDrives));
    }

    private bool MatchesSearch(ExternalDriveInfo drive)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var favoriteText = drive.IsFavorite ? "favorite pinned" : string.Empty;
        var text = $"{drive.DriveLetter} {drive.VolumeLabel} {drive.Alias} {drive.DetectedType} {drive.FileSystem} {drive.Model} {favoriteText}";
        return text.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void OpenDrive(ExternalDriveInfo? drive, bool openInNewWindow)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        if (!Directory.Exists(drive.RootPath))
        {
            _notificationService.Show($"Drive is no longer available: {drive.RootPath}");
            return;
        }

        try
        {
            if (openInNewWindow)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/n,\"{drive.RootPath}\"",
                    UseShellExecute = true
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = drive.RootPath,
                    UseShellExecute = true
                });
            }

            _notificationService.Show($"Opened: {drive.RootPath}");
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _logService.Error("Opening external drive failed", ex);
            _notificationService.Show("Could not open folder");
        }
    }

    private void CopyDrivePath(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(drive.RootPath);
            _notificationService.Show($"Copied: {drive.RootPath}");
        }
        catch (Exception ex)
        {
            _logService.Error("Copying drive path failed", ex);
            _notificationService.Show("Could not copy path");
        }
    }

    private void ToggleFavorite(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var isFavorite = _favoriteService.ToggleDrive(drive);
        _notificationService.Show(isFavorite
            ? $"Pinned drive: {drive.DisplayName}"
            : $"Unpinned drive: {drive.DisplayName}");
        ApplyFilter();
    }

    private void RenameDrive(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var owner = System.Windows.Application.Current.Windows
            .OfType<System.Windows.Window>()
            .FirstOrDefault(window => window.IsActive);
        if (owner is null)
        {
            _notificationService.Show("Could not show alias dialog.");
            return;
        }

        var alias = ExplorerBridge.Views.TextInputWindow.Prompt(
            owner,
            "Drive alias",
            $"Alias for {drive.SecondaryDisplayName}",
            drive.Alias);
        if (alias is null)
        {
            return;
        }

        _favoriteService.RenameDrive(drive, alias);
        _notificationService.Show(string.IsNullOrWhiteSpace(alias)
            ? $"Cleared alias: {drive.SecondaryDisplayName}"
            : $"Renamed drive: {alias.Trim()}");
        ApplyFilter();
    }

    private void OpenTerminal(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        _pathActionService.OpenTerminal(drive.RootPath, out var message);
        _notificationService.Show(message);
    }

    private void OpenCode(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        _pathActionService.OpenCode(drive.RootPath, out var message);
        _notificationService.Show(message);
    }

    private async Task UnmountDriveAsync(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var force = ForceDriveActions;
        var confirmation = System.Windows.MessageBox.Show(
            force
                ? $"FORCE unmount {drive.DisplayName}?\n\nThis can corrupt files if anything is still writing to {drive.DriveLetter}. ExplorerBridge will ask Windows to force dismount the volume, then remove the drive letter until you mount it again.\n\nForce actions may require administrator rights."
                : $"Unmount {drive.DisplayName}?\n\nThis removes the {drive.DriveLetter} drive letter until you mount it again.",
            "ExplorerBridge",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (confirmation != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        var actionText = force ? "force unmount" : "unmount";
        var result = await RunDriveActionWithUsageFlowAsync(
            drive,
            actionText,
            () => _driveActionService.Unmount(drive, force));
        _notificationService.Show(result.Message);
        await RefreshAsync();
    }

    private async Task MountDriveAsync(UnmountedDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select an unmounted drive first.");
            return;
        }

        var result = await Task.Run(() => _driveActionService.Mount(drive));
        _notificationService.Show(result.Message);
        await RefreshAsync();
    }

    private async Task EjectDriveAsync(ExternalDriveInfo? drive)
    {
        if (drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var force = ForceDriveActions;
        var confirmation = System.Windows.MessageBox.Show(
            force
                ? $"FORCE eject {drive.DisplayName}?\n\nThis can corrupt files if anything is still writing to {drive.DriveLetter}. ExplorerBridge will ask Windows to force dismount the volume, then request eject.\n\nForce actions may require administrator rights."
                : $"Eject {drive.DisplayName}?\n\nMake sure file copies are finished before continuing.",
            "ExplorerBridge",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (confirmation != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        var actionText = force ? "force eject" : "eject";
        var result = await RunDriveActionWithUsageFlowAsync(
            drive,
            actionText,
            () => _driveActionService.Eject(drive, force));
        _notificationService.Show(result.Message);
        await RefreshAsync();
    }

    private async Task<DriveActionResult> RunDriveActionWithUsageFlowAsync(
        ExternalDriveInfo drive,
        string actionText,
        Func<DriveActionResult> action)
    {
        if (!await TryResolveDriveUsageAsync(drive, actionText))
        {
            return DriveActionResult.Fail($"{ToSentenceCase(actionText)} canceled.");
        }

        var result = await Task.Run(action);
        if (result.Success)
        {
            return result;
        }

        if (!await TryResolveDriveUsageAsync(drive, actionText))
        {
            return result;
        }

        return await Task.Run(action);
    }

    private async Task<bool> TryResolveDriveUsageAsync(ExternalDriveInfo drive, string actionText)
    {
        var report = await Task.Run(() => _driveUsageService.Scan(drive));
        if (!report.HasBlockers)
        {
            return true;
        }

        var decision = ExplorerBridge.Views.DriveUsageWindow.ShowDialog(GetActiveOwnerWindow(), report, actionText);
        if (decision.Decision == DriveUsageDecision.Cancel)
        {
            return false;
        }

        if (decision.Decision == DriveUsageDecision.CloseSelected)
        {
            var closeResult = await Task.Run(() => _driveUsageService.RequestClose(drive.RootPath, decision.SelectedProcesses));
            ShowCloseResult(closeResult);
            await Task.Delay(1500);
        }

        return true;
    }

    private void ShowCloseResult(DriveUsageCloseResult result)
    {
        if (!result.HasAnyResult)
        {
            return;
        }

        if (result.Closed.Count > 0)
        {
            _notificationService.Show($"Close requested for {result.Closed.Count} app(s).");
            return;
        }

        if (result.Failed.Count > 0)
        {
            _notificationService.Show(result.Failed[0]);
            return;
        }

        if (result.Skipped.Count > 0)
        {
            _notificationService.Show(result.Skipped[0]);
        }
    }

    private static Window? GetActiveOwnerWindow() =>
        System.Windows.Application.Current.Windows
            .OfType<Window>()
            .FirstOrDefault(window => window.IsActive) ??
        System.Windows.Application.Current.Windows
            .OfType<Window>()
            .FirstOrDefault(window => window.IsVisible);

    private static string ToSentenceCase(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? value
            : char.ToUpperInvariant(value[0]) + value[1..];

    private ExternalDriveInfo? GetDrive(object? parameter) => parameter as ExternalDriveInfo ?? SelectedDrive;

    private static UnmountedDriveInfo? GetUnmountedDrive(object? parameter) => parameter as UnmountedDriveInfo;
}
