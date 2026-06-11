using ExplorerBridge.Models;

namespace ExplorerBridge.Tests;

public sealed class HotkeyDefinitionTests
{
    [Fact]
    public void DisplayTextListsEnabledModifiersBeforeUppercaseKey()
    {
        var hotkey = HotkeyDefinition.Create(
            HotkeyActions.QuickJump,
            "g",
            ctrl: true,
            alt: true,
            shift: true,
            win: true);

        Assert.Equal("Ctrl + Alt + Shift + Win + G", hotkey.DisplayText);
    }

    [Fact]
    public void HasModifierOnlyReportsTrueWhenAtLeastOneModifierIsEnabled()
    {
        Assert.False(HotkeyDefinition.Create(HotkeyActions.QuickJump, "G").HasModifier);
        Assert.True(HotkeyDefinition.Create(HotkeyActions.QuickJump, "G", ctrl: true).HasModifier);
    }
}
