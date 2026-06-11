using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class StoredPathViewModel
{
    public string Path { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public bool Exists { get; init; }

    public DateTimeOffset? LastUsedDateTime { get; init; }

    public string StatusText => Exists ? "Available" : "Missing";

    public string LastUsedText =>
        LastUsedDateTime is null ? "Never" : LastUsedDateTime.Value.ToString("g");

    public bool IsNetworkPath => PathUtility.IsNetworkPath(Path);
}
