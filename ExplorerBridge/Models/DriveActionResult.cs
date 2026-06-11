namespace ExplorerBridge.Models;

public sealed record DriveActionResult(bool Success, string Message)
{
    public static DriveActionResult Ok(string message) => new(true, message);

    public static DriveActionResult Fail(string message) => new(false, message);
}
