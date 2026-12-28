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
    private const uint InputKeyboard = 1;
    private const uint KeyEventFExtendedKey = 0x0001;
    private const uint KeyEventFKeyUp = 0x0002;
    private const uint MapVkToVsc = 0;
    private const uint MapVkToVscEx = 4;
    private const int SwMinimize = 6;
    private const int SwMaximize = 3;
    private const int SwRestore = 9;
    private const int MaxHotkeySendAttempts = 3;
    private static readonly TimeSpan HotkeyRetryDelay = TimeSpan.FromMilliseconds(30);
    private const int GwlExStyle = -20;
    private const int WsExTopMost = 0x00000008;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const int WmSysCommand = 0x0112;
    private const int ScClose = 0xF060;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;

    private static readonly IntPtr HwndTopMost = new(-1);
    private static readonly IntPtr HwndNoTopMost = new(-2);
    private static readonly AudioController audioController = new();

    public void Execute(
        GestureRule rule,
        IntPtr targetWindow,
        bool useCurrentWindowWhenTargetMissing = false,
        Point? location = null)
    {
        if (targetWindow == IntPtr.Zero && useCurrentWindowWhenTargetMissing)
        {
            targetWindow = NativeMethods.GetForegroundWindow();
        }

        switch (rule.Action)
        {
            case HotkeyAction hotkey:
                ExecuteHotkey(hotkey, targetWindow);
                break;
            case WindowControlAction window:
                ExecuteWindowControl(window, targetWindow, useCurrentWindowWhenTargetMissing);
                break;
            case VolumeControlAction volume:
                ExecuteVolumeControl(volume);
                break;
            case BrightnessControlAction brightness:
                ExecuteBrightnessControl(brightness, location);
                break;
            case ProgramAction program:
                ExecuteProgram(program);
                break;
            case ExtensionAction extension:
                ExecuteExtension(extension, targetWindow, location);
                break;
        }
    }

    private static void ExecuteExtension(ExtensionAction action, IntPtr targetWindow, Point? location)
    {
        // 与亮度动作一致：在动作发生瞬间确定光标坐标，供扩展感知手势起点/边缘位置。
        var cursor = location ?? CaptureCursorPosition();
        var context = new ExtensionActionContext
        {
            TargetWindow = targetWindow,
            CursorX = cursor.X,
            CursorY = cursor.Y
        };

        if (ExtensionRuntime.TryExecute(action.ExtensionId, action.ActionId, context, out var error))
        {
            return;
        }

        // 与既有动作失败保持一致：这里只记日志并抛异常，由动作派发链统一上报 GestureActionFailed / EdgeActionFailed。
        var message = string.IsNullOrWhiteSpace(error) ? "扩展动作执行失败" : error;
        AppLogger.Warning(
            "ActionExecutor",
            "extension-action-failed",
            $"Extension action '{action.ExtensionId}/{action.ActionId}' failed: {message}");
        throw new InvalidOperationException(message);
    }

    private static Point CaptureCursorPosition()
    {
        return NativeMethods.GetCursorPos(out var point)
            ? new Point(point.X, point.Y)
            : Cursor.Position;
    }
}
