using System.Text.Json.Serialization;

namespace ExplorerBridge.Models;

public sealed class HotkeyDefinition
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("ctrl")]
    public bool Ctrl { get; set; }

    [JsonPropertyName("alt")]
    public bool Alt { get; set; }

    [JsonPropertyName("shift")]
    public bool Shift { get; set; }

    [JsonPropertyName("win")]
    public bool Win { get; set; }

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonIgnore]
    public bool HasModifier => Ctrl || Alt || Shift || Win;

    [JsonIgnore]
    public string DisplayText
    {
        get
        {
            var parts = new List<string>();
            if (Ctrl)
            {
                parts.Add("Ctrl");
            }

            if (Alt)
            {
                parts.Add("Alt");
            }

            if (Shift)
            {
                parts.Add("Shift");
            }

            if (Win)
            {
                parts.Add("Win");
            }

            parts.Add(Key.ToUpperInvariant());
            return string.Join(" + ", parts);
        }
    }

    public static HotkeyDefinition Create(
        string action,
        string key,
        bool ctrl = false,
        bool alt = false,
        bool shift = false,
        bool win = false) =>
        new()
        {
            Action = action,
            Key = key,
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift,
            Win = win
        };
}
