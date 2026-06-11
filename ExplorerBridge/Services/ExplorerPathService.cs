using System.Diagnostics;
using System.IO;
using ExplorerBridge.Infrastructure;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class ExplorerPathService
{
    private readonly LogService _logService;

    public ExplorerPathService(LogService logService)
    {
        _logService = logService;
    }

    public ExplorerPathResult TryGetActiveExplorerPath()
    {
        var shellWindow = TryGetActiveShellWindow();
        if (shellWindow is null)
        {
            return ExplorerPathResult.NotFound("No active File Explorer folder found.");
        }

        var path = TryGetFolderPath(shellWindow);
        if (string.IsNullOrWhiteSpace(path))
        {
            return ExplorerPathResult.NotFound("Only real folder paths can be captured.");
        }

        if (Directory.Exists(path))
        {
            return ExplorerPathResult.Found(path);
        }

        _logService.Info("Invalid path returned by Explorer path capture");
        return ExplorerPathResult.NotFound("Folder path no longer exists.");
    }

    public bool OpenOrNavigateToPath(string path, bool openInNewWindow, out string? message)
    {
        message = null;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            _logService.Info("Invalid path");
            message = "Folder path not found.";
            return false;
        }

        if (!openInNewWindow)
        {
            var shellWindow = TryGetActiveShellWindow();
            if (shellWindow is not null)
            {
                try
                {
                    shellWindow.Navigate2(path);
                    return true;
                }
                catch (Exception ex)
                {
                    _logService.Error("Explorer navigation failed; falling back to new Explorer window", ex);
                }
            }
        }

        return OpenNewExplorerWindow(path, out message);
    }

    public bool OpenNewExplorerWindow(string path, out string? message)
    {
        message = null;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            message = "Folder path not found.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            _logService.Error("Opening Explorer window failed", ex);
            message = "Could not open folder";
            return false;
        }
    }

    private dynamic? TryGetActiveShellWindow()
    {
        var foregroundWindow = NativeMethods.GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero)
        {
            return null;
        }

        var rootWindow = NativeMethods.GetAncestor(foregroundWindow, NativeMethods.GaRoot);
        if (rootWindow != IntPtr.Zero)
        {
            foregroundWindow = rootWindow;
        }

        dynamic? shell = ShellComInterop.CreateShellApplication();
        if (shell is null)
        {
            return null;
        }

        try
        {
            foreach (object windowObject in shell.Windows())
            {
                dynamic window = windowObject;
                var windowHandle = new IntPtr(Convert.ToInt64(window.HWND));
                if (windowHandle == foregroundWindow)
                {
                    return window;
                }
            }
        }
        catch (Exception ex)
        {
            _logService.Error("Active Explorer window detection failed", ex);
        }

        return null;
    }

    private string? TryGetFolderPath(dynamic shellWindow)
    {
        try
        {
            var path = Convert.ToString(shellWindow.Document.Folder.Self.Path);
            if (IsUsableFolderPath(path))
            {
                return path;
            }
        }
        catch
        {
            // Non-filesystem shell locations often fail here; LocationURL is the fallback.
        }

        try
        {
            var locationUrl = Convert.ToString(shellWindow.LocationURL);
            var path = TryConvertLocationUrlToPath(locationUrl);
            if (IsUsableFolderPath(path))
            {
                return path;
            }
        }
        catch
        {
            // Shell namespaces such as This PC and Control Panel are intentionally rejected.
        }

        return null;
    }

    private static string? TryConvertLocationUrlToPath(string? locationUrl)
    {
        if (string.IsNullOrWhiteSpace(locationUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(locationUrl, UriKind.Absolute, out var uri) || !uri.IsFile)
        {
            return null;
        }

        return uri.LocalPath;
    }

    private static bool IsUsableFolderPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        if (path.StartsWith("::", StringComparison.Ordinal) ||
            path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Directory.Exists(path);
    }
}
