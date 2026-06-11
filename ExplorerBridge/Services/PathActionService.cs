using System.Diagnostics;
using System.IO;

namespace ExplorerBridge.Services;

public sealed class PathActionService
{
    private readonly SettingsService _settingsService;
    private readonly LogService _logService;
    private readonly Func<ProcessStartInfo, bool> _processStarter;

    public PathActionService(
        SettingsService settingsService,
        LogService logService,
        Func<ProcessStartInfo, bool>? processStarter = null)
    {
        _settingsService = settingsService;
        _logService = logService;
        _processStarter = processStarter ?? StartProcess;
    }

    public bool OpenTerminal(string path, out string message)
    {
        message = string.Empty;
        if (!Directory.Exists(path))
        {
            message = "Folder path not found.";
            return false;
        }

        if (!_settingsService.Current.EnableOpenTerminalAction)
        {
            message = "Terminal action is disabled.";
            return false;
        }

        if (TryStart("wt.exe", ["-d", path]))
        {
            message = "Opened terminal.";
            return true;
        }

        if (TryStart("powershell.exe", ["-NoExit"], workingDirectory: path))
        {
            message = "Opened PowerShell.";
            return true;
        }

        message = "Could not open terminal.";
        return false;
    }

    public bool OpenCode(string path, out string message)
    {
        message = string.Empty;
        if (!Directory.Exists(path))
        {
            message = "Folder path not found.";
            return false;
        }

        if (!_settingsService.Current.EnableOpenCodeAction)
        {
            message = "Code action is disabled.";
            return false;
        }

        var command = _settingsService.Current.CodeCommand;
        if (TryStart(command, [path], useShellExecute: true))
        {
            message = "Opened in code editor.";
            return true;
        }

        message = $"Could not run {command}.";
        return false;
    }

    private bool TryStart(
        string fileName,
        IEnumerable<string> arguments,
        string? workingDirectory = null,
        bool useShellExecute = false)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = useShellExecute
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            if (!string.IsNullOrWhiteSpace(workingDirectory))
            {
                startInfo.WorkingDirectory = workingDirectory;
            }

            return _processStarter(startInfo);
        }
        catch (Exception ex)
        {
            _logService.Error($"Path action failed: {fileName}", ex);
            return false;
        }
    }

    private static bool StartProcess(ProcessStartInfo startInfo) => Process.Start(startInfo) is not null;
}
