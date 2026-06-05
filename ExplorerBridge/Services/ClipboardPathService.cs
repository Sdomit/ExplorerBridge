using System.IO;
using System.Windows;

namespace ExplorerBridge.Services;

public sealed class ClipboardPathService
{
    private readonly LogService _logService;

    public ClipboardPathService(LogService logService)
    {
        _logService = logService;
    }

    public string? TryGetFolderPath()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsText())
            {
                return null;
            }

            var text = System.Windows.Clipboard.GetText().Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                text = uri.LocalPath;
            }

            return Directory.Exists(text) ? text : null;
        }
        catch (Exception ex)
        {
            _logService.Error("Clipboard path check failed", ex);
            return null;
        }
    }
}
