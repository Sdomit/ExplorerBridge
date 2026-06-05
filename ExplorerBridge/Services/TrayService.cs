using ExplorerBridge.Models;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ExplorerBridge.Services;

public sealed class TrayService : IDisposable
{
    private readonly RecentPathService _recentPathService;
    private readonly Action<RecentPathInfo> _openRecentPath;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _contextMenu;
    private readonly Forms.ToolStripMenuItem _recentPathsMenu;

    public TrayService(
        RecentPathService recentPathService,
        Action showExternalDrives,
        Action captureCurrentExplorerPath,
        Action openLastCapturedPath,
        Action showSettings,
        Action exit,
        Action<RecentPathInfo> openRecentPath)
    {
        _recentPathService = recentPathService;
        _openRecentPath = openRecentPath;

        _contextMenu = new Forms.ContextMenuStrip();
        _recentPathsMenu = new Forms.ToolStripMenuItem("Recent Paths");

        _contextMenu.Items.Add(CreateItem("Show External Drives", showExternalDrives));
        _contextMenu.Items.Add(CreateItem("Capture Current Explorer Path", captureCurrentExplorerPath));
        _contextMenu.Items.Add(CreateItem("Open Last Captured Path", openLastCapturedPath));
        _contextMenu.Items.Add(_recentPathsMenu);
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add(CreateItem("Settings", showSettings));
        _contextMenu.Items.Add(CreateItem("Exit", exit));
        _contextMenu.Opening += (_, _) => RebuildRecentPathsMenu();

        _notifyIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Icon = Drawing.SystemIcons.Application,
            Text = "ExplorerBridge",
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => showExternalDrives();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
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
