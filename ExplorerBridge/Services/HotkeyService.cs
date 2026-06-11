using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ExplorerBridge.Infrastructure;
using ExplorerBridge.Models;

namespace ExplorerBridge.Services;

public sealed class HotkeyService : IDisposable
{
    private readonly LogService _logService;
    private readonly Dictionary<int, RegisteredHotkey> _registeredHotkeys = [];
    private readonly List<HotkeyRegistrationInfo> _lastRegistrationResults = [];
    private HwndSource? _source;
    private int _nextId = 100;

    public HotkeyService(LogService logService)
    {
        _logService = logService;
    }

    public IReadOnlyList<HotkeyRegistrationInfo> LastRegistrationResults => _lastRegistrationResults.ToList();

    public IReadOnlyList<string> RegisterConfiguredHotkeys(AppSettings settings, IReadOnlyDictionary<string, Action> actions)
    {
        EnsureMessageSource();
        UnregisterAll();
        _lastRegistrationResults.Clear();

        var failures = new List<string>();
        foreach (var hotkey in settings.GetHotkeys())
        {
            if (!ShouldRegister(hotkey, settings))
            {
                _lastRegistrationResults.Add(new HotkeyRegistrationInfo(
                    hotkey.Action,
                    hotkey.DisplayText,
                    hotkey.Enabled,
                    Registered: false,
                    Message: hotkey.Enabled ? "Disabled by feature setting" : "Disabled"));
                continue;
            }

            if (!actions.TryGetValue(hotkey.Action, out var action))
            {
                _lastRegistrationResults.Add(new HotkeyRegistrationInfo(
                    hotkey.Action,
                    hotkey.DisplayText,
                    hotkey.Enabled,
                    Registered: false,
                    Message: "No action registered"));
                continue;
            }

            if (!TryRegister(hotkey, action))
            {
                failures.Add(hotkey.DisplayText);
                _lastRegistrationResults.Add(new HotkeyRegistrationInfo(
                    hotkey.Action,
                    hotkey.DisplayText,
                    hotkey.Enabled,
                    Registered: false,
                    Message: "Registration failed"));
                continue;
            }

            _lastRegistrationResults.Add(new HotkeyRegistrationInfo(
                hotkey.Action,
                hotkey.DisplayText,
                hotkey.Enabled,
                Registered: true,
                Message: "Registered"));
        }

        return failures;
    }

    public void Dispose()
    {
        UnregisterAll();

        if (_source is null)
        {
            return;
        }

        _source.RemoveHook(WndProc);
        _source.Dispose();
        _source = null;
    }

    private void EnsureMessageSource()
    {
        if (_source is not null)
        {
            return;
        }

        var parameters = new HwndSourceParameters("ExplorerBridgeHotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };

        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    private bool TryRegister(HotkeyDefinition hotkey, Action action)
    {
        if (_source is null || !TryGetVirtualKey(hotkey.Key, out var virtualKey))
        {
            _logService.Error($"Hotkey registration failed: invalid key {hotkey.Key}");
            return false;
        }

        if (!hotkey.HasModifier)
        {
            _logService.Error($"Hotkey registration failed: missing modifier for {hotkey.DisplayText}");
            return false;
        }

        var id = _nextId++;
        var modifiers = GetModifierFlags(hotkey) | NativeMethods.ModNoRepeat;
        var registered = NativeMethods.RegisterHotKey(_source.Handle, id, modifiers, (uint)virtualKey);

        if (!registered)
        {
            var error = Marshal.GetLastWin32Error();
            _logService.Error($"Hotkey registration failed for {hotkey.DisplayText}; Win32 error {error}");
            return false;
        }

        _registeredHotkeys[id] = new RegisteredHotkey(id, hotkey.DisplayText, action);
        _logService.Info($"Hotkey registered: {hotkey.DisplayText}");
        return true;
    }

    private void UnregisterAll()
    {
        if (_source is null)
        {
            _registeredHotkeys.Clear();
            return;
        }

        foreach (var hotkey in _registeredHotkeys.Values)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, hotkey.Id);
        }

        _registeredHotkeys.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != NativeMethods.WmHotkey)
        {
            return IntPtr.Zero;
        }

        var id = wParam.ToInt32();
        if (!_registeredHotkeys.TryGetValue(id, out var hotkey))
        {
            return IntPtr.Zero;
        }

        handled = true;
        System.Windows.Application.Current.Dispatcher.BeginInvoke(hotkey.Action);
        return IntPtr.Zero;
    }

    private static bool ShouldRegister(HotkeyDefinition hotkey, AppSettings settings)
    {
        if (!hotkey.Enabled)
        {
            return false;
        }

        return hotkey.Action switch
        {
            HotkeyActions.ShowDrives => settings.EnableDriveLauncher,
            HotkeyActions.QuickPalette => settings.EnableDriveLauncher || settings.EnablePathSync,
            HotkeyActions.CapturePath or HotkeyActions.OpenPath or HotkeyActions.QuickJump => settings.EnablePathSync,
            _ => false
        };
    }

    private static uint GetModifierFlags(HotkeyDefinition hotkey)
    {
        uint modifiers = 0;

        if (hotkey.Alt)
        {
            modifiers |= NativeMethods.ModAlt;
        }

        if (hotkey.Ctrl)
        {
            modifiers |= NativeMethods.ModControl;
        }

        if (hotkey.Shift)
        {
            modifiers |= NativeMethods.ModShift;
        }

        if (hotkey.Win)
        {
            modifiers |= NativeMethods.ModWin;
        }

        return modifiers;
    }

    private static bool TryGetVirtualKey(string keyText, out int virtualKey)
    {
        virtualKey = 0;
        var normalized = keyText.Trim();
        if (normalized.Length == 1 && char.IsDigit(normalized[0]))
        {
            normalized = $"D{normalized}";
        }

        if (Enum.TryParse<Key>(normalized, ignoreCase: true, out var key) && key != Key.None)
        {
            virtualKey = KeyInterop.VirtualKeyFromKey(key);
            return virtualKey != 0;
        }

        if (keyText.Length == 1)
        {
            virtualKey = char.ToUpperInvariant(keyText[0]);
            return virtualKey != 0;
        }

        return false;
    }

    private sealed record RegisteredHotkey(int Id, string DisplayText, Action Action);
}
