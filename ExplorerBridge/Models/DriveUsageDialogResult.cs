namespace ExplorerBridge.Models;

public sealed record DriveUsageDialogResult(
    DriveUsageDecision Decision,
    IReadOnlyList<DriveUsageProcess> SelectedProcesses);
