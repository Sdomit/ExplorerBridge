using System.IO;

namespace ExplorerBridge.Utilities;

public static class PathUtility
{
    public static string Normalize(string path) => path.Trim().Trim('"');

    public static bool IsNetworkPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return path.Trim().StartsWith(@"\\", StringComparison.Ordinal);
    }

    public static string GetDisplayName(string path)
    {
        try
        {
            var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var name = Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(name) ? path : name;
        }
        catch
        {
            return path;
        }
    }
}
