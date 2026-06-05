using System.Windows.Interop;
using ExplorerBridge.Infrastructure;

namespace ExplorerBridge.Services;

public sealed class DeviceChangeWatcher : IDisposable
{
    private readonly LogService _logService;
    private HwndSource? _source;

    public DeviceChangeWatcher(LogService logService)
    {
        _logService = logService;
    }

    public event EventHandler? DeviceChanged;

    public void Start()
    {
        if (_source is not null)
        {
            return;
        }

        var parameters = new HwndSourceParameters("ExplorerBridgeDeviceChangeSink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };

        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public void Dispose()
    {
        if (_source is null)
        {
            return;
        }

        _source.RemoveHook(WndProc);
        _source.Dispose();
        _source = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WmDeviceChange)
        {
            _logService.Info("Device change detected");
            DeviceChanged?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }
}
