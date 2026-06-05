using System.Windows.Input;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly RecentPathService _recentPathService;
    private string _statusMessage = string.Empty;

    public SettingsViewModel(SettingsService settingsService, RecentPathService recentPathService)
    {
        _settingsService = settingsService;
        _recentPathService = recentPathService;

        SaveCommand = new RelayCommand(Save);
        ClearRecentPathsCommand = new RelayCommand(ClearRecentPaths);
    }

    public event EventHandler? SettingsSaved;

    public ICommand SaveCommand { get; }

    public ICommand ClearRecentPathsCommand { get; }

    public string ShowDrivesHotkey => _settingsService.Current.HotkeyShowDrives.DisplayText;

    public string CapturePathHotkey => _settingsService.Current.HotkeyCapturePath.DisplayText;

    public string OpenPathHotkey => _settingsService.Current.HotkeyOpenPath.DisplayText;

    public string QuickJumpHotkey => _settingsService.Current.HotkeyQuickJump.DisplayText;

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

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    private void Save()
    {
        _settingsService.Save();
        StatusMessage = "Settings saved";
        SettingsSaved?.Invoke(this, EventArgs.Empty);
    }

    private void ClearRecentPaths()
    {
        _recentPathService.Clear();
        StatusMessage = "Recent paths cleared";
    }
}
