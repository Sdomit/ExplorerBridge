using ExplorerBridge.Models;
using ExplorerBridge.Utilities;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ExplorerBridge.Services;

public sealed class TrayService : IDisposable
{
    private readonly RecentPathService _recentPathService;
    private readonly FavoriteService _favoriteService;
    private readonly Action<FavoritePathInfo> _openFavoritePath;
    private readonly Action<RecentPathInfo> _openRecentPath;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _contextMenu;
    private readonly Forms.ToolStripMenuItem _favoritePathsMenu;
    private readonly Forms.ToolStripMenuItem _recentPathsMenu;
    private readonly Drawing.Icon _appIcon;

    public TrayService(
        RecentPathService recentPathService,
        FavoriteService favoriteService,
        Action showExternalDrives,
        Action showQuickPalette,
        Action captureCurrentExplorerPath,
        Action openLastCapturedPath,
        Action addActiveExplorerPathToFavorites,
        Action showProjects,
        Action showDiagnostics,
        Action showSettings,
        Action exit,
        Action<FavoritePathInfo> openFavoritePath,
        Action<RecentPathInfo> openRecentPath)
    {
        _recentPathService = recentPathService;
        _favoriteService = favoriteService;
        _openFavoritePath = openFavoritePath;
        _openRecentPath = openRecentPath;

        _contextMenu = new Forms.ContextMenuStrip();
        _favoritePathsMenu = new Forms.ToolStripMenuItem("Favorite Paths");
        _recentPathsMenu = new Forms.ToolStripMenuItem("Recent Paths");

        _contextMenu.Items.Add(CreateItem("Show External Drives", showExternalDrives));
        _contextMenu.Items.Add(CreateItem("Quick Palette", showQuickPalette));
        _contextMenu.Items.Add(CreateItem("Capture Current Explorer Path", captureCurrentExplorerPath));
        _contextMenu.Items.Add(CreateItem("Open Last Captured Path", openLastCapturedPath));
        _contextMenu.Items.Add(CreateItem("Add Active Folder to Favorites", addActiveExplorerPathToFavorites));
        _contextMenu.Items.Add(_favoritePathsMenu);
        _contextMenu.Items.Add(_recentPathsMenu);
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add(CreateItem("Project Workspaces", showProjects));
        _contextMenu.Items.Add(CreateItem("Diagnostics", showDiagnostics));
        _contextMenu.Items.Add(CreateItem("Settings", showSettings));
        _contextMenu.Items.Add(CreateItem("Exit", exit));
        _contextMenu.Opening += (_, _) =>
        {
            RebuildFavoritePathsMenu();
            RebuildRecentPathsMenu();
        };

        _appIcon = LoadAppIcon();

        _notifyIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Icon = _appIcon,
            Text = "ExplorerBridge",
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => showExternalDrives();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _appIcon.Dispose();
        _contextMenu.Dispose();
    }

    private static Drawing.Icon LoadAppIcon()
    {
        try
        {
            return AppIconFactory.CreateTrayIcon();
        }
        catch
        {
            return (Drawing.Icon)Drawing.SystemIcons.Application.Clone();
        }
    }

    private void RebuildFavoritePathsMenu()
    {
        _favoritePathsMenu.DropDownItems.Clear();
        var favoritePaths = _favoriteService.GetFavoritePaths();

        if (favoritePaths.Count == 0)
        {
            _favoritePathsMenu.DropDownItems.Add(new Forms.ToolStripMenuItem("No favorite paths") { Enabled = false });
            return;
        }

        foreach (var favoritePath in favoritePaths)
        {
            var label = favoritePath.Exists
                ? EscapeMenuText(favoritePath.MenuLabel)
                : $"{EscapeMenuText(favoritePath.MenuLabel)} (missing)";

            var item = new Forms.ToolStripMenuItem(label)
            {
                Tag = favoritePath,
                ToolTipText = favoritePath.Path
            };
            item.Click += (_, _) =>
            {
                if (item.Tag is FavoritePathInfo pathInfo)
                {
                    _openFavoritePath(pathInfo);
                }
            };
            _favoritePathsMenu.DropDownItems.Add(item);
        }
    }

    private void RebuildRecentPathsMenu()
    {
        _recentPathsMenu.DropDownItems.Clear();
        var recentPaths = _recentPathService.GetRecentPaths();

        if (recentPaths.Count == 0)
        {
            _recentPathsMenu.DropDownItems.Add(new Forms.ToolStripMenuItem("No recent paths") { Enabled = false });
            return;
        }

        foreach (var recentPath in recentPaths)
        {
            var label = recentPath.Exists
                ? EscapeMenuText(recentPath.Path)
                : $"{EscapeMenuText(recentPath.Path)} (missing)";

            var item = new Forms.ToolStripMenuItem(label) { Tag = recentPath };
            item.Click += (_, _) =>
            {
                if (item.Tag is RecentPathInfo pathInfo)
                {
                    _openRecentPath(pathInfo);
                }
            };
            _recentPathsMenu.DropDownItems.Add(item);
        }
    }

    private static Forms.ToolStripMenuItem CreateItem(string text, Action action)
    {
        var item = new Forms.ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private static string EscapeMenuText(string text) => text.Replace("&", "&&", StringComparison.Ordinal);
}
