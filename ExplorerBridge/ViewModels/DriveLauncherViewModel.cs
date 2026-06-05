using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class DriveLauncherViewModel : ObservableObject
{
    private readonly ExternalDriveService _externalDriveService;
    private readonly NotificationService _notificationService;
    private readonly LogService _logService;
    private readonly List<ExternalDriveInfo> _allDrives = [];

    private string _searchText = string.Empty;
    private ExternalDriveInfo? _selectedDrive;
    private string _statusText = "Scanning drives...";
    private bool _isRefreshing;

    public DriveLauncherViewModel(
        ExternalDriveService externalDriveService,
        NotificationService notificationService,
        LogService logService)
    {
        _externalDriveService = externalDriveService;
        _notificationService = notificationService;
        _logService = logService;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        OpenCommand = new RelayCommand(parameter => OpenDrive(GetDrive(parameter), openInNewWindow: false));
        OpenNewCommand = new RelayCommand(parameter => OpenDrive(GetDrive(parameter), openInNewWindow: true));
        CopyPathCommand = new RelayCommand(parameter => CopyDrivePath(GetDrive(parameter)));
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<ExternalDriveInfo> Drives { get; } = [];

    public ICommand RefreshCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand OpenNewCommand { get; }

    public ICommand CopyPathCommand { get; }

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

    public async Task RefreshAsync()
    {
        IsRefreshing = true;
        StatusText = "Scanning drives...";

        try
        {
            var drives = await Task.Run(_externalDriveService.GetExternalDrives);
            _allDrives.Clear();
            _allDrives.AddRange(drives);
            ApplyFilter();

            if (_allDrives.Count == 0)
            {
                StatusText = "No external drives found";
                _notificationService.Show("No external drives found");
            }
            else
            {
                StatusText = $"{_allDrives.Count} external drive{(_allDrives.Count == 1 ? string.Empty : "s")}";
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
            .OrderBy(drive => drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var drive in filtered)
        {
            Drives.Add(drive);
        }

        SelectedDrive = Drives.FirstOrDefault(drive => ReferenceEquals(drive, previousSelection)) ?? Drives.FirstOrDefault();
        OnPropertyChanged(nameof(HasDrives));
    }

    private bool MatchesSearch(ExternalDriveInfo drive)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var text = $"{drive.DriveLetter} {drive.VolumeLabel} {drive.DetectedType} {drive.FileSystem} {drive.Model}";
        return text.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void OpenDrive(ExternalDriveInfo? drive, bool openInNewWindow)
    {
        if (drive is null)
        {
            return;
        }

        if (!Directory.Exists(drive.RootPath))
        {
            _notificationService.Show("Path not found");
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

    private ExternalDriveInfo? GetDrive(object? parameter) => parameter as ExternalDriveInfo ?? SelectedDrive;
}
