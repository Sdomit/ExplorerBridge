using System.IO;
using ExplorerBridge.Models;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.Services;

public sealed class ProjectWorkspaceService
{
    private readonly SettingsService _settingsService;
    private readonly LogService _logService;

    public ProjectWorkspaceService(SettingsService settingsService, LogService logService)
    {
        _settingsService = settingsService;
        _logService = logService;
    }

    public IReadOnlyList<ProjectWorkspace> GetWorkspaces() =>
        _settingsService.Current.ProjectWorkspaces
            .OrderBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
            .Select(CloneWorkspace)
            .ToList();

    public ProjectWorkspace AddWorkspace(string name)
    {
        var project = new ProjectWorkspace
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(name) ? "Untitled Project" : name.Trim(),
            CreatedDateTime = DateTimeOffset.Now
        };

        _settingsService.Current.ProjectWorkspaces.Add(project);
        _settingsService.Save();
        _logService.Info($"Project workspace added: {project.Name}");
        return CloneWorkspace(project);
    }

    public bool RemoveWorkspace(string id)
    {
        var removed = _settingsService.Current.ProjectWorkspaces.RemoveAll(project =>
            string.Equals(project.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;

        if (removed)
        {
            _settingsService.Save();
            _logService.Info($"Project workspace removed: {id}");
        }

        return removed;
    }

    public bool AddPath(string workspaceId, string label, string path)
    {
        var workspace = FindWorkspace(workspaceId);
        var normalizedPath = PathUtility.Normalize(path);
        if (workspace is null || string.IsNullOrWhiteSpace(normalizedPath))
        {
            return false;
        }

        workspace.Paths.RemoveAll(existing =>
            string.Equals(existing.Path, normalizedPath, StringComparison.OrdinalIgnoreCase));
        workspace.Paths.Add(new ProjectPathEntry
        {
            Label = string.IsNullOrWhiteSpace(label) ? PathUtility.GetDisplayName(normalizedPath) : label.Trim(),
            Path = normalizedPath,
            AddedDateTime = DateTimeOffset.Now
        });

        _settingsService.Save();
        _logService.Info($"Project path added: {workspace.Name} -> {normalizedPath}");
        return true;
    }

    public bool RemovePath(string workspaceId, string path)
    {
        var workspace = FindWorkspace(workspaceId);
        if (workspace is null)
        {
            return false;
        }

        var removed = workspace.Paths.RemoveAll(existing =>
            string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed)
        {
            _settingsService.Save();
            _logService.Info($"Project path removed: {workspace.Name} -> {path}");
        }

        return removed;
    }

    public bool MarkUsed(string workspaceId)
    {
        var workspace = FindWorkspace(workspaceId);
        if (workspace is null)
        {
            return false;
        }

        workspace.LastUsedDateTime = DateTimeOffset.Now;
        _settingsService.Save();
        return true;
    }

    public int RemoveMissingPaths(string workspaceId)
    {
        var workspace = FindWorkspace(workspaceId);
        if (workspace is null)
        {
            return 0;
        }

        var removed = workspace.Paths.RemoveAll(path => !Directory.Exists(path.Path));
        if (removed > 0)
        {
            _settingsService.Save();
            _logService.Info($"Missing project paths removed: {workspace.Name} -> {removed}");
        }

        return removed;
    }

    private ProjectWorkspace? FindWorkspace(string id) =>
        _settingsService.Current.ProjectWorkspaces.FirstOrDefault(project =>
            string.Equals(project.Id, id, StringComparison.OrdinalIgnoreCase));

    private static ProjectWorkspace CloneWorkspace(ProjectWorkspace workspace) => new()
    {
        Id = workspace.Id,
        Name = workspace.Name,
        CreatedDateTime = workspace.CreatedDateTime,
        LastUsedDateTime = workspace.LastUsedDateTime,
        Paths = workspace.Paths
            .Select(path => new ProjectPathEntry
            {
                Label = path.Label,
                Path = path.Path,
                AddedDateTime = path.AddedDateTime
            })
            .ToList()
    };
}
