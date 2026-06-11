namespace ExplorerBridge.Models;

public sealed record DriveActionCommandResult(int ExitCode, string Output, string Error)
{
    public bool Success => ExitCode == 0;

    public string Message => string.IsNullOrWhiteSpace(Error) ? Output.Trim() : Error.Trim();
}
