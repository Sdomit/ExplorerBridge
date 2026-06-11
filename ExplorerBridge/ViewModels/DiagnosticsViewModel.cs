using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class DiagnosticsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly LogService _logService;
    private readonly HotkeyService _hotkeyService;
    private readonly ExternalDriveService _externalDriveService;
    private string _statusText = string.Empty;

    public DiagnosticsViewModel(
        SettingsService settingsService,
        LogService logService,
        HotkeyService hotkeyService,
        ExternalDriveService externalDriveService)
    {
        _settingsService = settingsService;
        _logService = logService;
        _hotkeyService = hotkeyService;
        _externalDriveService = externalDriveService;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        OpenLogsCommand = new RelayCommand(OpenLogs);
        CopySummaryCommand = new RelayCommand(CopySummary);
    }

    public ObservableCollection<DiagnosticLineViewModel> Lines { get; } = [];

    public ICommand RefreshCommand { get; }

    public ICommand OpenLogsCommand { get; }

    public ICommand CopySummaryCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public async Task RefreshAsync()
    {
        Lines.Clear();
        Add("Storage", "Settings file", _settingsService.SettingsPath);
        Add("Storage", "Log folder", _logService.LogDirectory);
        Add("Settings", "Drive launcher", _settingsService.Current.EnableDriveLauncher ? "Enabled" : "Disabled");
        Add("Settings", "Path sync", _settingsService.Current.EnablePathSync ? "Enabled" : "Disabled");
        Add("Settings", "Dialog support", _settingsService.Current.EnableDialogPathSupport ? "Enabled" : "Disabled");
        Add("Settings", "Network paths", _settingsService.Current.ShowNetworkPaths ? "Shown" : "Hidden");
        Add("Settings", "Project workspaces", _settingsService.Current.ProjectWorkspaces.Count.ToString());

        foreach (var hotkey in _hotkeyService.LastRegistrationResults)
        {
            Add("Hotkeys", hotkey.DisplayText, $"{hotkey.Message} ({hotkey.Action})");
        }

        try
        {
            var drives = await Task.Run(_externalDriveService.GetExternalDrives);
            if (drives.Count == 0)
            {
                Add("Drives", "External drives", "None detected");
            }

            foreach (var drive in drives)
            {
                Add("Drives", drive.DisplayName, $"{drive.RootPath} - {drive.DetectedType} - {drive.FileSystem} - {drive.FreeSpaceText} free");
            }
        }
        catch (Exception ex)
        {
            Add("Drives", "Scan", $"Failed: {ex.Message}");
        }

        StatusText = $"Diagnostics refreshed at {DateTimeOffset.Now:g}";
    }

    private void OpenLogs()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _logService.LogDirectory,
                UseShellExecute = true
            });
            StatusText = "Log folder opened";
        }
        catch (Exception ex)
        {
            StatusText = $"Could not open log folder: {ex.Message}";
        }
    }

    private void CopySummary()
    {
        var text = string.Join(
            Environment.NewLine,
            Lines.Select(line => $"{line.Category}: {line.Name} = {line.Value}"));

        System.Windows.Clipboard.SetText(text);
        StatusText = "Diagnostics copied";
    }

    private void Add(string category, string name, string value)
    {
        Lines.Add(new DiagnosticLineViewModel
        {
            Category = category,
            Name = name,
            Value = value
        });
    }
}
