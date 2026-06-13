namespace ExplorerBridge.Models;

public sealed class DriveUsageProcess
{
    public int ProcessId { get; init; }

    public string ProcessName { get; init; } = string.Empty;

    public string WindowTitle { get; init; } = string.Empty;

    public string ExecutablePath { get; init; } = string.Empty;

    public bool CanRequestClose { get; init; }

    public bool IsExplorer { get; init; }

    public IReadOnlyList<string> SamplePaths { get; init; } = [];

    public int HandleCount { get; init; }

    public string DisplayName =>
        string.IsNullOrWhiteSpace(WindowTitle)
            ? $"{ProcessName} ({ProcessId})"
            : $"{ProcessName} - {WindowTitle} ({ProcessId})";

    public string SamplePathsDisplay =>
        SamplePaths.Count == 0
            ? "No file path sample available"
            : string.Join(Environment.NewLine, SamplePaths);
}
