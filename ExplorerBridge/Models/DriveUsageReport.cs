namespace ExplorerBridge.Models;

public sealed class DriveUsageReport
{
    public string DriveLetter { get; init; } = string.Empty;

    public string RootPath { get; init; } = string.Empty;

    public DateTimeOffset ScannedDateTime { get; init; } = DateTimeOffset.Now;

    public IReadOnlyList<DriveUsageProcess> Blockers { get; init; } = [];

    public string Warning { get; init; } = string.Empty;

    public bool HasBlockers => Blockers.Count > 0;

    public bool HasWarning => !string.IsNullOrWhiteSpace(Warning);
}
