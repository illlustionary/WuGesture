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
    private static void ExecuteHotkey(HotkeyAction action, IntPtr targetWindow)
    {
        if (action.Keys.Count == 0)
        {
            return;
        }

        // Flutter builds its physical-key identity from the scan code. Leaving ScanCode at 0 makes
        // every injected letter share one physical key, so the framework drops the key-down and
        // shortcuts such as Ctrl+C/V do nothing. Translate with the target thread's keyboard
        // layout so keyboard-layout remapping and extended keys are preserved.
        var keyboardLayout = ResolveKeyboardLayout(targetWindow);
        var keyDowns = new Input[action.Keys.Count];
        for (var i = 0; i < action.Keys.Count; i++)
        {
            keyDowns[i] = CreateKeyboardInput(action.Keys[i], keyUp: false, keyboardLayout);
        }

        var keyUps = new Input[action.Keys.Count];
        for (var i = 0; i < action.Keys.Count; i++)
        {
            keyUps[i] = CreateKeyboardInput(action.Keys[action.Keys.Count - 1 - i], keyUp: true, keyboardLayout);
        }

        var batch = new Input[keyDowns.Length + keyUps.Length];
        keyDowns.CopyTo(batch, 0);
        keyUps.CopyTo(batch, keyDowns.Length);

        var keyNames = string.Join("+", action.Keys);
        var sent = 0;
        var lastError = 0;

        // SendInput drops the whole batch or part of it when the input desktop is switching (Task View,
        // secure desktop, lock screen) or when the target window is at a higher integrity level. A short
        // retry covers the transient case; the last error is preserved for the persistent one.
        for (var attempt = 1; attempt <= MaxHotkeySendAttempts; attempt++)
        {
            sent = (int)SendInput((uint)batch.Length, batch, Marshal.SizeOf<Input>());
            if (sent == batch.Length)
            {
                return;
            }

            lastError = Marshal.GetLastWin32Error();

            // A partial insert may have left modifiers logically pressed. Releasing every key again is
            // harmless for keys that never went down and prevents a stuck Win/Alt/Ctrl key.
            _ = SendInput((uint)keyUps.Length, keyUps, Marshal.SizeOf<Input>());

            if (attempt < MaxHotkeySendAttempts)
            {
                AppLogger.Warning(
                    "ActionExecutor",
                    "hotkey-retry",
                    $"SendInput inserted {sent}/{batch.Length} events for {keyNames} (Win32 error {lastError}: {DescribeError(lastError)}); retrying.");
                Thread.Sleep(HotkeyRetryDelay);
            }
        }

        throw new Win32Exception(
            lastError,
            $"Failed to send keyboard input for {keyNames} ({sent}/{batch.Length} events inserted, Win32 error {lastError}: {DescribeError(lastError)}).");
    }

    /// <summary>
    /// 前台激活失败时的降级投递：把单个无修饰键的按键直接投递给目标窗口，不依赖前台状态。
    /// 仅用于 Escape、Enter、方向键这类单键；组合键仍由调用方跳过，避免按键落入错误窗口。
    /// </summary>
    internal static bool TryPostHotkeyToTarget(HotkeyAction action, IntPtr targetWindow)
    {
        if (!HotkeyDeliveryPolicy.CanPostToTarget(action) ||
            targetWindow == IntPtr.Zero ||
            !NativeMethods.IsWindow(targetWindow))
        {
            return false;
        }

        var key = action.Keys[0];
        var scanCode = ResolveScanCode(key, ResolveKeyboardLayout(targetWindow));
        var messageWindow = ResolveKeyMessageWindow(targetWindow);
        var virtualKey = (IntPtr)(int)key;
        var keyDown = new IntPtr(HotkeyDeliveryPolicy.BuildKeyMessageLParam(
            scanCode.Code,
            scanCode.IsExtended,
            keyUp: false));
        if (!PostMessage(messageWindow, WmKeyDown, virtualKey, keyDown))
        {
            return false;
        }

        // The key-down already reached the target; a failed key-up must not turn the whole
        // delivery into "skipped", otherwise diagnostics would hide the partial delivery.
        var keyUp = new IntPtr(HotkeyDeliveryPolicy.BuildKeyMessageLParam(
            scanCode.Code,
            scanCode.IsExtended,
            keyUp: true));
        _ = PostMessage(messageWindow, WmKeyUp, virtualKey, keyUp);
        return true;
    }

    /// <summary>
    /// 键盘消息应投递给目标窗口线程的焦点窗口（例如 Win32 应用的输入框），只有焦点窗口
    /// 属于目标顶层窗口时才使用它，避免把按键投到同进程的其他窗口。
    /// </summary>
    private static IntPtr ResolveKeyMessageWindow(IntPtr targetWindow)
    {
        var threadId = NativeMethods.GetWindowThreadProcessId(targetWindow, out _);
        if (threadId == 0)
        {
            return targetWindow;
        }

        var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
        if (!GetGUIThreadInfo(threadId, ref info) || info.FocusWindow == IntPtr.Zero)
        {
            return targetWindow;
        }

        return NativeMethods.GetAncestor(info.FocusWindow, NativeMethods.GetAncestorRoot) == targetWindow
            ? info.FocusWindow
            : targetWindow;
    }

    private static string DescribeError(int errorCode)
    {
        return errorCode == 0
            ? "no error reported"
            : new Win32Exception(errorCode).Message;
    }
}
