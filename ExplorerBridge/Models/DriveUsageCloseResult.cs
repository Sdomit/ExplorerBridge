namespace ExplorerBridge.Models;

public sealed class DriveUsageCloseResult
{
    public List<string> Closed { get; } = [];

    public List<string> Skipped { get; } = [];

    public List<string> Failed { get; } = [];

    public bool HasAnyResult => Closed.Count > 0 || Skipped.Count > 0 || Failed.Count > 0;
}
