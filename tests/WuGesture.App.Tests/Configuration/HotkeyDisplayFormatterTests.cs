using WuGesture.App.Configuration;

namespace WuGesture.App.Tests;

public sealed class HotkeyDisplayFormatterTests
{
    [Theory]
    [InlineData("Control", "Ctrl")]
    [InlineData("Ctrl", "Ctrl")]
    [InlineData("ControlKey", "Ctrl")]
    [InlineData("LControlKey", "Ctrl")]
    [InlineData("RControlKey", "Ctrl")]
    [InlineData("Win", "Win")]
    [InlineData("Windows", "Win")]
    [InlineData("LWin", "Win")]
    [InlineData("RWin", "Win")]
    [InlineData("Alt", "Alt")]
    [InlineData("Menu", "Alt")]
    [InlineData("LMenu", "Alt")]
    [InlineData("RMenu", "Alt")]
    [InlineData("Shift", "Shift")]
    [InlineData("ShiftKey", "Shift")]
    [InlineData("LShiftKey", "Shift")]
    [InlineData("RShiftKey", "Shift")]
    public void GetDisplayName_MapsModifierAliases(string keyName, string expected)
    {
        Assert.Equal(expected, HotkeyDisplayFormatter.GetDisplayName(keyName));
    }

    [Theory]
    [InlineData("D0", "0")]
    [InlineData("D9", "9")]
    public void GetDisplayName_MapsDigitKeys(string keyName, string expected)
    {
        Assert.Equal(expected, HotkeyDisplayFormatter.GetDisplayName(keyName));
    }

    [Theory]
    [InlineData("NumPad3", "小键盘 3")]
    [InlineData("Add", "小键盘 +")]
    [InlineData("Subtract", "小键盘 -")]
    [InlineData("Multiply", "小键盘 *")]
    [InlineData("Divide", "小键盘 /")]
    [InlineData("Decimal", "小键盘 .")]
    public void GetDisplayName_MapsNumpadKeys(string keyName, string expected)
    {
        Assert.Equal(expected, HotkeyDisplayFormatter.GetDisplayName(keyName));
    }

    [Theory]
    [InlineData("Return", "Enter")]
    [InlineData("Escape", "Esc")]
    [InlineData("Capital", "Caps Lock")]
    [InlineData("Next", "Page Down")]
    [InlineData("Prior", "Page Up")]
    [InlineData("Back", "Backspace")]
    [InlineData("Delete", "Del")]
    [InlineData("Left", "←")]
    [InlineData("Right", "→")]
    [InlineData("Up", "↑")]
    [InlineData("Down", "↓")]
    public void GetDisplayName_MapsSpecialKeys(string keyName, string expected)
    {
        Assert.Equal(expected, HotkeyDisplayFormatter.GetDisplayName(keyName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetDisplayName_ReturnsEmptyForBlankInput(string keyName)
    {
        Assert.Equal("", HotkeyDisplayFormatter.GetDisplayName(keyName));
    }

    [Fact]
    public void GetDisplayName_KeepsUnknownKeyName()
    {
        Assert.Equal("NotAKey", HotkeyDisplayFormatter.GetDisplayName("NotAKey"));
    }

    [Fact]
    public void GetDisplayName_ResolvesOemKeyThroughLayoutOrFallback()
    {
        var displayName = HotkeyDisplayFormatter.GetDisplayName("Oem6");

        Assert.False(string.IsNullOrWhiteSpace(displayName));
        Assert.NotEqual("Oem6", displayName);
    }

    [Fact]
    public void Format_JoinsDisplayNames()
    {
        Assert.Equal(
            "Ctrl + Shift + 1",
            HotkeyDisplayFormatter.Format(["Control", "Shift", "D1"]));
    }

    [Fact]
    public void Format_SkipsBlankEntries()
    {
        Assert.Equal(
            "Ctrl + Shift",
            HotkeyDisplayFormatter.Format(["Control", "", "   ", "Shift"]));
    }

    [Fact]
    public void Format_ReturnsEmptyForEmptyOrNullKeys()
    {
        Assert.Equal("", HotkeyDisplayFormatter.Format([]));
        Assert.Equal("", HotkeyDisplayFormatter.Format(null));
    }

    [Fact]
    public void CreateDisplayNameMap_ContainsDifferencesOnly()
    {
        var map = HotkeyDisplayFormatter.CreateDisplayNameMap();

        Assert.Equal("Ctrl", map["Control"]);
        Assert.Equal("1", map["D1"]);
        Assert.Equal("Win", map["Win"]);
        Assert.Equal("小键盘 3", map["NumPad3"]);
        Assert.False(map.ContainsKey("F1"));
    }
}
