using System.IO;
using Drawing = System.Drawing;

namespace ExplorerBridge.Utilities;

public static class AppIconFactory
{
    public static Drawing.Icon CreateTrayIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "pendrive.ico");
        if (!File.Exists(iconPath))
        {
            throw new FileNotFoundException("ExplorerBridge tray icon asset was not found.", iconPath);
        }

        using var icon = new Drawing.Icon(iconPath);
        return (Drawing.Icon)icon.Clone();
    }
}
