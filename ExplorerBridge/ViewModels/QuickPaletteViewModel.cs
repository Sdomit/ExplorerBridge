using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class QuickPaletteViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly ExternalDriveService _externalDriveService;
    private readonly FavoriteService _favoriteService;
    private readonly RecentPathService _recentPathService;
    private readonly ProjectWorkspaceService _projectWorkspaceService;
    private readonly ExplorerPathService _explorerPathService;
    private readonly ClipboardPathService _clipboardPathService;
    private readonly DialogPathService _dialogPathService;
    private readonly PathActionService _pathActionService;
    private readonly DriveActionService _driveActionService;
    private readonly DriveUsageService _driveUsageService;
    private readonly NotificationService _notificationService;
    private readonly LogService _logService;
    private readonly List<QuickPaletteItemViewModel> _allItems = [];
    private string _searchText = string.Empty;
    private QuickPaletteItemViewModel? _selectedItem;
    private string _statusText = "Building palette...";
    private bool _isRefreshing;

    public QuickPaletteViewModel(
        SettingsService settingsService,
        ExternalDriveService externalDriveService,
        FavoriteService favoriteService,
        RecentPathService recentPathService,
        ProjectWorkspaceService projectWorkspaceService,
        ExplorerPathService explorerPathService,
        ClipboardPathService clipboardPathService,
        DialogPathService dialogPathService,
        PathActionService pathActionService,
        DriveActionService driveActionService,
        DriveUsageService driveUsageService,
        NotificationService notificationService,
        LogService logService)
    {
        _settingsService = settingsService;
        _externalDriveService = externalDriveService;
        _favoriteService = favoriteService;
        _recentPathService = recentPathService;
        _projectWorkspaceService = projectWorkspaceService;
        _explorerPathService = explorerPathService;
        _clipboardPathService = clipboardPathService;
        _dialogPathService = dialogPathService;
        _pathActionService = pathActionService;
        _driveActionService = driveActionService;
        _driveUsageService = driveUsageService;
        _notificationService = notificationService;
        _logService = logService;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        OpenCommand = new RelayCommand(parameter => OpenItem(GetItem(parameter), openInNewWindow: false));
        OpenNewCommand = new RelayCommand(parameter => OpenItem(GetItem(parameter), openInNewWindow: true));
        CopyPathCommand = new RelayCommand(parameter => CopyPath(GetItem(parameter)));
        OpenTerminalCommand = new RelayCommand(parameter => OpenTerminal(GetItem(parameter)));
        OpenCodeCommand = new RelayCommand(parameter => OpenCode(GetItem(parameter)));
        ToggleFavoriteCommand = new RelayCommand(parameter => _ = ToggleFavoriteAsync(GetItem(parameter)));
        RenameDriveCommand = new RelayCommand(parameter => _ = RenameDriveAsync(GetItem(parameter)));
        EjectCommand = new RelayCommand(parameter => _ = EjectItemAsync(GetItem(parameter), force: false));
        ForceEjectCommand = new RelayCommand(parameter => _ = EjectItemAsync(GetItem(parameter), force: true));
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<QuickPaletteItemViewModel> Items { get; } = [];

    public ICommand RefreshCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand OpenNewCommand { get; }

    public ICommand CopyPathCommand { get; }

    public ICommand OpenTerminalCommand { get; }

    public ICommand OpenCodeCommand { get; }

    public ICommand ToggleFavoriteCommand { get; }

    public ICommand RenameDriveCommand { get; }

    public ICommand EjectCommand { get; }

    public ICommand ForceEjectCommand { get; }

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

    public QuickPaletteItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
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

    public bool HasItems => Items.Count > 0;

    public async Task RefreshAsync()
    {
        IsRefreshing = true;
        StatusText = "Building palette...";

        try
        {
            var items = new List<QuickPaletteItemViewModel>();
            AddContextItems(items);
            AddFavoriteItems(items);
            AddRecentItems(items);
            AddProjectItems(items);

            var drives = await Task.Run(_externalDriveService.GetExternalDrives);
            _favoriteService.ApplyFavoriteFlags(drives);
            AddDriveItems(items, drives);

            _allItems.Clear();
            _allItems.AddRange(items
                .Where(item => Directory.Exists(item.Path))
                .GroupBy(item => $"{item.Kind}|{item.Path}|{item.Title}", StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First()));

            ApplyFilter();
            StatusText = $"{_allItems.Count} item{(_allItems.Count == 1 ? string.Empty : "s")}";
        }
        catch (Exception ex)
        {
            _logService.Error("Quick palette refresh failed", ex);
            StatusText = "Palette refresh failed";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    public void MoveSelection(int delta)
    {
        if (Items.Count == 0)
        {
            return;
        }

        var currentIndex = SelectedItem is null ? -1 : Items.IndexOf(SelectedItem);
        var nextIndex = currentIndex < 0 ? 0 : Math.Clamp(currentIndex + delta, 0, Items.Count - 1);
        SelectedItem = Items[nextIndex];
    }

    public void OpenSelected(bool openInNewWindow) => OpenItem(SelectedItem, openInNewWindow);

    public void CopySelectedPath() => CopyPath(SelectedItem);

    public Task EjectSelectedAsync(bool force) => EjectItemAsync(SelectedItem, force);

    private void AddContextItems(List<QuickPaletteItemViewModel> items)
    {
        var lastCapturedPath = _settingsService.Current.LastCapturedPath;
        if (!string.IsNullOrWhiteSpace(lastCapturedPath))
        {
            items.Add(new QuickPaletteItemViewModel
            {
                Kind = "Captured",
                Title = PathUtility.GetDisplayName(lastCapturedPath),
                Subtitle = lastCapturedPath,
                Path = lastCapturedPath,
                Source = RecentPathSources.Explorer
            });
        }

        var clipboardPath = _clipboardPathService.TryGetFolderPath();
        if (!string.IsNullOrWhiteSpace(clipboardPath))
        {
            items.Add(new QuickPaletteItemViewModel
            {
                Kind = "Clipboard",
                Title = PathUtility.GetDisplayName(clipboardPath),
                Subtitle = clipboardPath,
                Path = clipboardPath,
                Source = RecentPathSources.Clipboard
            });
        }
    }

    private void AddFavoriteItems(List<QuickPaletteItemViewModel> items)
    {
        foreach (var favoritePath in _favoriteService.GetFavoritePaths())
        {
            items.Add(new QuickPaletteItemViewModel
            {
                Kind = "Favorite",
                Title = favoritePath.MenuLabel,
                Subtitle = favoritePath.Path,
                Path = favoritePath.Path,
                Source = RecentPathSources.Favorite,
                IsFavoritePath = true
            });
        }
    }

    private void AddRecentItems(List<QuickPaletteItemViewModel> items)
    {
        foreach (var recentPath in _recentPathService.GetRecentPaths())
        {
            items.Add(new QuickPaletteItemViewModel
            {
                Kind = "Recent",
                Title = PathUtility.GetDisplayName(recentPath.Path),
                Subtitle = recentPath.Path,
                Path = recentPath.Path,
                Source = recentPath.Source
            });
        }
    }

    private void AddProjectItems(List<QuickPaletteItemViewModel> items)
    {
        foreach (var project in _projectWorkspaceService.GetWorkspaces())
        {
            foreach (var path in project.Paths)
            {
                items.Add(new QuickPaletteItemViewModel
                {
                    Kind = "Project",
                    Title = $"{project.Name}: {path.DisplayLabel}",
                    Subtitle = path.Path,
                    Path = path.Path,
                    Source = RecentPathSources.Manual,
                    ProjectId = project.Id
                });
            }
        }
    }

    private static void AddDriveItems(List<QuickPaletteItemViewModel> items, IReadOnlyList<ExternalDriveInfo> drives)
    {
        foreach (var drive in drives)
        {
            items.Add(new QuickPaletteItemViewModel
            {
                Kind = drive.IsFavorite ? "Pinned Drive" : "Drive",
                Title = drive.DisplayName,
                Subtitle = $"{drive.DriveLetter} • {drive.DetectedType} • {drive.CapacitySummary}",
                Path = drive.RootPath,
                Source = RecentPathSources.Manual,
                Drive = drive
            });
        }
    }

    private void ApplyFilter()
    {
        var previousSelection = SelectedItem;
        Items.Clear();

        var query = SearchText.Trim();
        var filtered = _allItems
            .Where(item => string.IsNullOrWhiteSpace(query) ||
                           item.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => GetKindOrder(item.Kind))
            .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var item in filtered)
        {
            Items.Add(item);
        }

        SelectedItem = Items.FirstOrDefault(item => ReferenceEquals(item, previousSelection)) ?? Items.FirstOrDefault();
        OnPropertyChanged(nameof(HasItems));
    }

    private void OpenItem(QuickPaletteItemViewModel? item, bool openInNewWindow)
    {
        if (item is null)
        {
            _notificationService.Show("Select an item first.");
            return;
        }

        if (!Directory.Exists(item.Path))
        {
            _notificationService.Show("Folder path not found.");
            return;
        }

        if (_settingsService.Current.EnableDialogPathSupport &&
            _dialogPathService.HasActiveFileDialog() &&
            _dialogPathService.TryNavigateActiveFileDialog(item.Path, out var dialogMessage))
        {
            _recentPathService.AddOrUpdate(item.Path, item.Source);
            MarkProjectUsed(item);
            _notificationService.Show(dialogMessage);
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!_explorerPathService.OpenOrNavigateToPath(item.Path, openInNewWindow, out var message))
        {
            _notificationService.Show(message ?? "Path not found");
            return;
        }

        _recentPathService.AddOrUpdate(item.Path, item.Source);
        MarkProjectUsed(item);
        _notificationService.Show($"Opened: {item.Path}");
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void CopyPath(QuickPaletteItemViewModel? item)
    {
        if (item is null)
        {
            _notificationService.Show("Select an item first.");
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(item.Path);
            _notificationService.Show($"Copied: {item.Path}");
        }
        catch (Exception ex)
        {
            _logService.Error("Quick palette copy failed", ex);
            _notificationService.Show("Could not copy path");
        }
    }

    private void OpenTerminal(QuickPaletteItemViewModel? item)
    {
        if (item is null)
        {
            _notificationService.Show("Select an item first.");
            return;
        }

        _pathActionService.OpenTerminal(item.Path, out var message);
        _notificationService.Show(message);
    }

    private void OpenCode(QuickPaletteItemViewModel? item)
    {
        if (item is null)
        {
            _notificationService.Show("Select an item first.");
            return;
        }

        _pathActionService.OpenCode(item.Path, out var message);
        _notificationService.Show(message);
    }

    private async Task ToggleFavoriteAsync(QuickPaletteItemViewModel? item)
    {
        if (item?.Drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var isFavorite = _favoriteService.ToggleDrive(item.Drive);
        _notificationService.Show(isFavorite
            ? $"Pinned drive: {item.Drive.DisplayName}"
            : $"Unpinned drive: {item.Drive.DisplayName}");
        await RefreshAsync();
    }

    private async Task RenameDriveAsync(QuickPaletteItemViewModel? item)
    {
        if (item?.Drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var owner = GetActiveOwnerWindow();
        if (owner is null)
        {
            _notificationService.Show("Could not show alias dialog.");
            return;
        }

        var drive = item.Drive;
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
        await RefreshAsync();
    }

    private async Task EjectItemAsync(QuickPaletteItemViewModel? item, bool force)
    {
        if (item?.Drive is null)
        {
            _notificationService.Show("Select a drive first.");
            return;
        }

        var drive = item.Drive;
        var confirmation = System.Windows.MessageBox.Show(
            force
                ? _driveActionService.IsRunningAsAdministrator
                    ? $"FORCE eject {drive.DisplayName}?\n\nExplorerBridge will force dismount the volume before requesting eject."
                    : $"FORCE eject {drive.DisplayName}?\n\nExplorerBridge will ask for administrator approval, force dismount the volume, then request eject."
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

        if (result.Success)
        {
            await RefreshAsync();
        }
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

    private void MarkProjectUsed(QuickPaletteItemViewModel item)
    {
        if (!string.IsNullOrWhiteSpace(item.ProjectId))
        {
            _projectWorkspaceService.MarkUsed(item.ProjectId);
        }
    }

    private static int GetKindOrder(string kind) => kind switch
    {
        "Captured" => 0,
        "Clipboard" => 1,
        "Favorite" => 2,
        "Pinned Drive" => 3,
        "Drive" => 4,
        "Project" => 5,
        "Recent" => 6,
        _ => 10
    };

    private QuickPaletteItemViewModel? GetItem(object? parameter) => parameter as QuickPaletteItemViewModel ?? SelectedItem;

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
}
