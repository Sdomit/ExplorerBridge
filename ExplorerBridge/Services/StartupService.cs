using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace ExplorerBridge.Services;

public sealed class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ExplorerBridge";

    private readonly LogService _logService;

    public StartupService(LogService logService)
    {
        _logService = logService;
    }

    public bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var configuredCommand = Convert.ToString(key?.GetValue(ValueName));
            var currentCommand = TryGetStartupCommand();

            return !string.IsNullOrWhiteSpace(configuredCommand) &&
                   !string.IsNullOrWhiteSpace(currentCommand) &&
                   string.Equals(configuredCommand.Trim(), currentCommand, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            _logService.Error("Reading Windows startup registration failed", ex);
            return false;
        }
    }

    public bool TrySetStartWithWindows(bool enabled, out string? errorMessage)
    {
        errorMessage = null;

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                errorMessage = "Could not open the Windows startup registry key.";
                return false;
            }

            if (!enabled)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                return true;
            }

            var startupCommand = TryGetStartupCommand();
            if (string.IsNullOrWhiteSpace(startupCommand))
            {
                errorMessage = "Could not resolve the ExplorerBridge executable path.";
                return false;
            }

            key.SetValue(ValueName, startupCommand, RegistryValueKind.String);
            return true;
        }
        catch (Exception ex)
        {
            _logService.Error("Updating Windows startup registration failed", ex);
            errorMessage = ex.Message;
            return false;
        }
    }

    private static string? TryGetStartupCommand()
    {
        var processPath = Environment.ProcessPath;
        if (IsExplorerBridgeExecutable(processPath))
        {
            return Quote(processPath!);
        }

        var assemblyPath = Assembly.GetEntryAssembly()?.Location;
        if (string.IsNullOrWhiteSpace(assemblyPath))
        {
            return null;
        }

        var appHostPath = Path.ChangeExtension(assemblyPath, ".exe");
        return IsExplorerBridgeExecutable(appHostPath) ? Quote(appHostPath) : null;
    }

    private static bool IsExplorerBridgeExecutable(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        File.Exists(path) &&
        string.Equals(Path.GetFileName(path), "ExplorerBridge.exe", StringComparison.OrdinalIgnoreCase);

    private static string Quote(string path) => $"\"{path}\"";
}
