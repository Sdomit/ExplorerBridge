namespace ExplorerBridge.Models;

public sealed record HotkeyRegistrationInfo(
    string Action,
    string DisplayText,
    bool Enabled,
    bool Registered,
    string Message);
