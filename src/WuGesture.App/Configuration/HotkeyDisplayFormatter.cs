using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace WuGesture.App.Configuration;

/// <summary>
/// Turns the Windows virtual-key names stored in the config into the labels shown in the UI and
/// press-time hints. Keys not covered by a fixed mapping keep their original name.
/// </summary>
public static class HotkeyDisplayFormatter
{
    private const uint MapVkToVscEx = 4;
    private const int KeyNameBufferLength = 32;

    private static readonly Dictionary<string, string> DisplayNames = BuildDisplayNames();

    // US layout fallback for when the active layout cannot name an OEM key.
    private static readonly Dictionary<string, string> OemFallbackNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OemSemicolon"] = ";",
        ["OemPlus"] = "=",
        ["OemComma"] = ",",
        ["OemMinus"] = "-",
        ["OemPeriod"] = ".",
        ["OemQuestion"] = "/",
        ["OemTilde"] = "`",
        ["OemOpenBrackets"] = "[",
        ["OemPipe"] = "\\",
        ["OemCloseBrackets"] = "]",
        ["OemQuotes"] = "'",
        ["Oem8"] = "\\",
        ["OemBackslash"] = "\\",
        ["Oem1"] = ";",
        ["Oem2"] = "/",
        ["Oem3"] = "`",
        ["Oem4"] = "[",
        ["Oem5"] = "\\",
        ["Oem6"] = "]",
        ["Oem7"] = "'",
        ["Oem102"] = "\\"
    };

    public static IReadOnlyDictionary<string, string> CreateDisplayNameMap()
    {
        var map = new Dictionary<string, string>(DisplayNames, StringComparer.OrdinalIgnoreCase);
        foreach (var keyName in Enum.GetNames<Keys>())
        {
            if (!keyName.StartsWith("Oem", StringComparison.Ordinal))
            {
                continue;
            }

            var displayName = GetDisplayName(keyName);
            if (!string.Equals(displayName, keyName, StringComparison.Ordinal))
            {
                map[keyName] = displayName;
            }
        }

        return map;
    }

    public static string GetDisplayName(string keyName)
    {
        if (string.IsNullOrWhiteSpace(keyName))
        {
            return "";
        }

        var name = keyName.Trim();

        // OEM keys depend on the active layout ("OemSemicolon" is ";" on US but "Ö" elsewhere).
        if (name.StartsWith("Oem", StringComparison.OrdinalIgnoreCase))
        {
            if (TryGetLayoutKeyName(name, out var layoutName))
            {
                return layoutName;
            }

            return OemFallbackNames.TryGetValue(name, out var fallbackName) ? fallbackName : name;
        }

        return DisplayNames.TryGetValue(name, out var displayName) ? displayName : name;
    }

    public static string Format(IEnumerable<string>? keys)
    {
        if (keys is null)
        {
            return "";
        }

        return string.Join(
            " + ",
            keys.Where(static key => !string.IsNullOrWhiteSpace(key)).Select(GetDisplayName));
    }

    private static bool TryGetLayoutKeyName(string keyName, out string displayName)
    {
        displayName = "";
        if (!Enum.TryParse<Keys>(keyName, ignoreCase: true, out var key) || key == Keys.None)
        {
            return false;
        }

        var virtualScanCode = MapVirtualKeyEx((uint)key, MapVkToVscEx, GetKeyboardLayout(0));
        if (virtualScanCode == 0)
        {
            return false;
        }

        var scanCode = (int)(virtualScanCode & 0xFF);
        var keyNameParameter = scanCode << 16;
        if ((virtualScanCode & 0xE000) != 0)
        {
            keyNameParameter |= 0x01000000;
        }

        var buffer = new StringBuilder(KeyNameBufferLength);
        if (GetKeyNameText(keyNameParameter, buffer, buffer.Capacity) <= 0)
        {
            return false;
        }

        var name = buffer.ToString().Trim();
        if (name.Length == 0 || string.Equals(name, keyName, StringComparison.Ordinal))
        {
            return false;
        }

        displayName = name;
        return true;
    }

    private static Dictionary<string, string> BuildDisplayNames()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        AddNames(map, "Ctrl", "Control", "ControlKey", "LControlKey", "RControlKey", "Ctrl");
        AddNames(map, "Alt", "Menu", "LMenu", "RMenu", "Alt");
        AddNames(map, "Shift", "ShiftKey", "LShiftKey", "RShiftKey", "Shift");
        AddNames(map, "Win", "LWin", "RWin", "Win", "Windows");

        map["Return"] = "Enter";
        map["Escape"] = "Esc";
        map["Capital"] = "Caps Lock";
        map["Next"] = "Page Down";
        map["Prior"] = "Page Up";
        map["Back"] = "Backspace";
        map["Delete"] = "Del";

        for (var digit = 0; digit <= 9; digit++)
        {
            map[$"D{digit}"] = ((char)('0' + digit)).ToString();
            map[$"NumPad{digit}"] = $"小键盘 {digit}";
        }

        map["Add"] = "小键盘 +";
        map["Subtract"] = "小键盘 -";
        map["Multiply"] = "小键盘 *";
        map["Divide"] = "小键盘 /";
        map["Decimal"] = "小键盘 .";

        map["Left"] = "←";
        map["Right"] = "→";
        map["Up"] = "↑";
        map["Down"] = "↓";

        return map;
    }

    private static void AddNames(Dictionary<string, string> map, string displayName, params string[] keyNames)
    {
        foreach (var keyName in keyNames)
        {
            map[keyName] = displayName;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetKeyNameText(int lParam, StringBuilder lpString, int nSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyEx(uint uCode, uint uMapType, IntPtr dwhkl);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);
}
