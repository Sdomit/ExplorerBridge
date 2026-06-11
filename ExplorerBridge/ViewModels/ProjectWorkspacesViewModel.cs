using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using ExplorerBridge.Models;
using ExplorerBridge.Services;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class ProjectWorkspacesViewModel : ObservableObject
{
    private readonly ProjectWorkspaceService _projectWorkspaceService;
    private readonly ExplorerPathService _explorerPathService;
    private readonly RecentPathService _recentPathService;
    private readonly NotificationService _notificationService;
    private string _newWorkspaceName = string.Empty;
    private string _newPathLabel = string.Empty;
    private string _newPath = string.Empty;
    private string _statusText = string.Empty;
    private ProjectWorkspace? _selectedWorkspace;

    public ProjectWorkspacesViewModel(
        ProjectWorkspaceService projectWorkspaceService,
        ExplorerPathService explorerPathService,
        RecentPathService recentPathService,
        NotificationService notificationService)
    {
        _projectWorkspaceService = projectWorkspaceService;
        _explorerPathService = explorerPathService;
        _recentPathService = recentPathService;
        _notificationService = notificationService;

        AddWorkspaceCommand = new RelayCommand(AddWorkspace);
        RemoveWorkspaceCommand = new RelayCommand(RemoveWorkspace);
        AddPathCommand = new RelayCommand(AddPath);
        AddActiveExplorerPathCommand = new RelayCommand(AddActiveExplorerPath);
        RemovePathCommand = new RelayCommand(parameter => RemovePath(parameter as ProjectPathEntry));
        CleanMissingPathsCommand = new RelayCommand(CleanMissingPaths);
        OpenPathCommand = new RelayCommand(parameter => OpenPath(parameter as ProjectPathEntry, openInNewWindow: false));
        OpenAllCommand = new RelayCommand(OpenAll);

        Refresh();
    }

    public ObservableCollection<ProjectWorkspace> Workspaces { get; } = [];

    public ObservableCollection<ProjectPathEntry> Paths { get; } = [];

    public ICommand AddWorkspaceCommand { get; }

    public ICommand RemoveWorkspaceCommand { get; }

    public ICommand AddPathCommand { get; }

    public ICommand AddActiveExplorerPathCommand { get; }

    public ICommand RemovePathCommand { get; }

    public ICommand CleanMissingPathsCommand { get; }

    public ICommand OpenPathCommand { get; }

    public ICommand OpenAllCommand { get; }

    public ProjectWorkspace? SelectedWorkspace
    {
        get => _selectedWorkspace;
        set
        {
            if (SetProperty(ref _selectedWorkspace, value))
            {
                RefreshPaths();
            }
        }
    }

    public string NewWorkspaceName
    {
        get => _newWorkspaceName;
        set => SetProperty(ref _newWorkspaceName, value);
    }

    public string NewPathLabel
    {
        get => _newPathLabel;
        set => SetProperty(ref _newPathLabel, value);
    }

    public string NewPath
    {
        get => _newPath;
        set => SetProperty(ref _newPath, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool HasSelectedWorkspace => SelectedWorkspace is not null;

    private void Refresh()
    {
        var previousId = SelectedWorkspace?.Id;
        Workspaces.Clear();
        foreach (var workspace in _projectWorkspaceService.GetWorkspaces())
        {
            Workspaces.Add(workspace);
        }

        SelectedWorkspace = Workspaces.FirstOrDefault(workspace =>
            string.Equals(workspace.Id, previousId, StringComparison.OrdinalIgnoreCase)) ?? Workspaces.FirstOrDefault();
        RefreshPaths();
    }

    private void RefreshPaths()
    {
        Paths.Clear();
        if (SelectedWorkspace is not null)
        {
            foreach (var path in SelectedWorkspace.Paths)
            {
                Paths.Add(path);
            }
        }

        OnPropertyChanged(nameof(HasSelectedWorkspace));
    }

    private void AddWorkspace()
    {
        var workspace = _projectWorkspaceService.AddWorkspace(NewWorkspaceName);
        NewWorkspaceName = string.Empty;
        StatusText = $"Added project: {workspace.Name}";
        Refresh();
        SelectedWorkspace = Workspaces.FirstOrDefault(item => item.Id == workspace.Id);
    }

    private void RemoveWorkspace()
    {
        if (SelectedWorkspace is null)
        {
            StatusText = "Select a project first";
            return;
        }

        var name = SelectedWorkspace.Name;
        _projectWorkspaceService.RemoveWorkspace(SelectedWorkspace.Id);
        StatusText = $"Removed project: {name}";
        Refresh();
    }

    private void AddPath()
    {
        if (SelectedWorkspace is null)
        {
            StatusText = "Select a project first";
            return;
        }

        var path = PathUtility.Normalize(NewPath);
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "Enter a folder path first";
            return;
        }

        _projectWorkspaceService.AddPath(SelectedWorkspace.Id, NewPathLabel, path);
        StatusText = "Project path added";
        NewPath = string.Empty;
        NewPathLabel = string.Empty;
        Refresh();
    }

    private void AddActiveExplorerPath()
    {
        if (SelectedWorkspace is null)
        {
            StatusText = "Select a project first";
            return;
        }

        var result = _explorerPathService.TryGetActiveExplorerPath();
        if (!result.Success || string.IsNullOrWhiteSpace(result.Path))
        {
            StatusText = result.Message ?? "No active File Explorer folder found";
            return;
        }

        _projectWorkspaceService.AddPath(SelectedWorkspace.Id, PathUtility.GetDisplayName(result.Path), result.Path);
        StatusText = "Active Explorer folder added";
        Refresh();
    }

    private void RemovePath(ProjectPathEntry? path)
    {
        if (SelectedWorkspace is null || path is null)
        {
            return;
        }

        _projectWorkspaceService.RemovePath(SelectedWorkspace.Id, path.Path);
        StatusText = "Project path removed";
        Refresh();
    }

    private void CleanMissingPaths()
    {
        if (SelectedWorkspace is null)
        {
            StatusText = "Select a project first";
            return;
        }

        var removed = _projectWorkspaceService.RemoveMissingPaths(SelectedWorkspace.Id);
        StatusText = $"Removed {removed} missing project path{(removed == 1 ? string.Empty : "s")}";
        Refresh();
    }

    private void OpenPath(ProjectPathEntry? path, bool openInNewWindow)
    {
        if (path is null)
        {
            return;
        }

        if (!Directory.Exists(path.Path))
        {
            StatusText = "Project path is missing";
            return;
        }

        if (_explorerPathService.OpenOrNavigateToPath(path.Path, openInNewWindow, out var message))
        {
            _recentPathService.AddOrUpdate(path.Path, RecentPathSources.Manual);
            if (SelectedWorkspace is not null)
            {
                _projectWorkspaceService.MarkUsed(SelectedWorkspace.Id);
            }

            _notificationService.Show($"Opened: {path.Path}");
            return;
        }

        StatusText = message ?? "Could not open project path";
    }

    private void OpenAll()
    {
        if (SelectedWorkspace is null)
        {
            StatusText = "Select a project first";
            return;
        }

        var opened = 0;
        foreach (var path in SelectedWorkspace.Paths.Where(path => Directory.Exists(path.Path)))
        {
            if (_explorerPathService.OpenNewExplorerWindow(path.Path, out _))
            {
                _recentPathService.AddOrUpdate(path.Path, RecentPathSources.Manual);
                opened++;
            }
        }

        if (opened > 0)
        {
            _projectWorkspaceService.MarkUsed(SelectedWorkspace.Id);
        }

        StatusText = $"Opened {opened} project folder{(opened == 1 ? string.Empty : "s")}";
    }
}
