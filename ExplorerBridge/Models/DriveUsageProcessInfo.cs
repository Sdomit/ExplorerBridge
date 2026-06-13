namespace ExplorerBridge.Models;

public sealed record DriveUsageProcessInfo(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    string ExecutablePath,
    bool CanRequestClose,
    bool IsExplorer);
