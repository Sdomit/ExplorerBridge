using ExplorerBridge.Models;
using ExplorerBridge.Utilities;

namespace ExplorerBridge.ViewModels;

public sealed class HotkeyEditorViewModel : ObservableObject
{
    private bool _enabled;
    private bool _ctrl;
    private bool _alt;
    private bool _shift;
    private bool _win;
    private string _key = string.Empty;

    public HotkeyEditorViewModel(string label, HotkeyDefinition definition)
    {
        Label = label;
        Action = definition.Action;
        _enabled = definition.Enabled;
        _ctrl = definition.Ctrl;
        _alt = definition.Alt;
        _shift = definition.Shift;
        _win = definition.Win;
        _key = definition.Key;
    }

    public string Label { get; }

    public string Action { get; }

    public bool Enabled
    {
        get => _enabled;
        set => SetHotkeyProperty(ref _enabled, value);
    }

    public bool Ctrl
    {
        get => _ctrl;
        set => SetHotkeyProperty(ref _ctrl, value);
    }

    public bool Alt
    {
        get => _alt;
        set => SetHotkeyProperty(ref _alt, value);
    }

    public bool Shift
    {
        get => _shift;
        set => SetHotkeyProperty(ref _shift, value);
    }

    public bool Win
    {
        get => _win;
        set => SetHotkeyProperty(ref _win, value);
    }

    public string Key
    {
        get => _key;
        set => SetHotkeyProperty(ref _key, value.Trim());
    }

    public string DisplayText => ToDefinition().DisplayText;

    public string Signature =>
        $"{Ctrl}|{Alt}|{Shift}|{Win}|{Key.Trim().ToUpperInvariant()}";

    public HotkeyDefinition ToDefinition() => new()
    {
        Action = Action,
        Enabled = Enabled,
        Ctrl = Ctrl,
        Alt = Alt,
        Shift = Shift,
        Win = Win,
        Key = Key.Trim()
    };

    private void SetHotkeyProperty<T>(ref T field, T value)
    {
        if (SetProperty(ref field, value))
        {
            OnPropertyChanged(nameof(DisplayText));
            OnPropertyChanged(nameof(Signature));
        }
    }
}
