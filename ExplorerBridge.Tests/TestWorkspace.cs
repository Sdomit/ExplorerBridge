using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

internal sealed class TestWorkspace : IDisposable
{
    public TestWorkspace()
    {
        Root = Path.Combine(
            Path.GetTempPath(),
            "ExplorerBridge.Tests",
            Guid.NewGuid().ToString("N"));
    }

    public string Root { get; }

    public string SettingsDirectory => Path.Combine(Root, "settings");

    public string LogDirectory => Path.Combine(Root, "logs");

    public SettingsService CreateSettingsService()
    {
        var logService = new LogService(LogDirectory);
        return new SettingsService(logService, SettingsDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
