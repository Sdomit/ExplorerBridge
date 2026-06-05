using System.Windows;
using ExplorerBridge.Views;

namespace ExplorerBridge.Services;

public sealed class NotificationService
{
    private readonly SettingsService _settingsService;

    public NotificationService(SettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public void Show(string message)
    {
        if (!_settingsService.Current.ShowToastNotifications)
        {
            return;
        }

        var text = string.IsNullOrWhiteSpace(message) ? "ExplorerBridge" : message.Trim();
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            ShowToast(text);
            return;
        }

        dispatcher.BeginInvoke(() => ShowToast(text));
    }

    private static void ShowToast(string message)
    {
        var toast = new ToastWindow(message);
        toast.Show();
    }
}
