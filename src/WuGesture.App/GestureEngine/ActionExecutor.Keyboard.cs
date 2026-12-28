using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.GestureEngine;

internal sealed partial class ActionExecutor
{
    private static Input CreateKeyboardInput(Keys key, bool keyUp, IntPtr keyboardLayout)
    {
        var scanCode = ResolveScanCode(key, keyboardLayout);
        var flags = scanCode.IsExtended ? KeyEventFExtendedKey : 0;
        if (keyUp)
        {
            flags |= KeyEventFKeyUp;
        }

        return new Input
        {
            Type = InputKeyboard,
            Union = new InputUnion
            {
                KeyboardInput = new KeyboardInput
                {
                    VirtualKey = (ushort)key,
                    ScanCode = scanCode.Code,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    internal static IntPtr ResolveKeyboardLayout(IntPtr targetWindow)
    {
        if (targetWindow != IntPtr.Zero)
        {
            var threadId = NativeMethods.GetWindowThreadProcessId(targetWindow, out _);
            if (threadId != 0)
            {
                var layout = NativeMethods.GetKeyboardLayout(threadId);
                if (layout != IntPtr.Zero)
                {
                    return layout;
                }
            }
        }

        return NativeMethods.GetKeyboardLayout(0);
    }

    internal static (ushort Code, bool IsExtended) ResolveScanCode(Keys key, IntPtr keyboardLayout)
    {
        var extended = NativeMethods.MapVirtualKeyEx((uint)key, MapVkToVscEx, keyboardLayout);
        if (extended != 0)
        {
            return InterpretScanCode(extended, IsExtendedKey(key));
        }

        // Some virtual keys (notably ones without a left/right distinction) only translate with
        // the plain VK-to-VSC mode; keep the known extended-key table as the fallback signal.
        var basic = NativeMethods.MapVirtualKeyEx((uint)key, MapVkToVsc, keyboardLayout);
        return InterpretScanCode(basic, IsExtendedKey(key));
    }

    internal static (ushort Code, bool IsExtended) InterpretScanCode(uint mapResult, bool knownExtended)
    {
        // MAPVK_VK_TO_VSC_EX prefixes extended scan codes with 0xE0 or 0xE1 in the high byte.
        var isExtended = (mapResult & 0xFF00) != 0 || knownExtended;
        return ((ushort)(mapResult & 0xFF), isExtended);
    }

    private static bool IsExtendedKey(Keys key)
    {
        return key is
            Keys.Insert or
            Keys.Delete or
            Keys.Home or
            Keys.End or
            Keys.PageUp or
            Keys.PageDown or
            Keys.Up or
            Keys.Down or
            Keys.Left or
            Keys.Right or
            Keys.LWin or
            Keys.RWin or
            Keys.Apps or
            Keys.NumLock or
            Keys.PrintScreen or
            Keys.RMenu or
            Keys.RControlKey;
    }
}
