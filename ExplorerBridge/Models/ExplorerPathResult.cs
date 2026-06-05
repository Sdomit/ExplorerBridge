namespace ExplorerBridge.Models;

public sealed record ExplorerPathResult(bool Success, string? Path, string? Message)
{
    public static ExplorerPathResult Found(string path) => new(true, path, null);

    public static ExplorerPathResult NotFound(string message) => new(false, null, message);
}
