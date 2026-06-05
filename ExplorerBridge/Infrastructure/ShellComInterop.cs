namespace ExplorerBridge.Infrastructure;

internal static class ShellComInterop
{
    public const string ShellApplicationProgId = "Shell.Application";

    public static dynamic? CreateShellApplication()
    {
        var shellType = Type.GetTypeFromProgID(ShellApplicationProgId);
        return shellType is null ? null : Activator.CreateInstance(shellType);
    }
}
