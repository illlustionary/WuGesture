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
    private static void ExecuteWindowControl(
        WindowControlAction action,
        IntPtr targetWindow,
        bool useCurrentWindowWhenTargetMissing)
    {
        if (targetWindow == IntPtr.Zero && useCurrentWindowWhenTargetMissing)
        {
            targetWindow = NativeMethods.GetForegroundWindow();
        }

        if (targetWindow == IntPtr.Zero || !NativeMethods.IsWindow(targetWindow))
        {
            return;
        }

        if (!WindowControlTargetPolicy.IsWindowControlTarget(targetWindow))
        {
            return;
        }

        switch (action.Operation)
        {
            case WindowControlOperation.ToggleTopMost:
                ToggleTopMost(targetWindow);
                break;
            case WindowControlOperation.ToggleMaximize:
                NativeMethods.ShowWindow(targetWindow, NativeMethods.IsZoomed(targetWindow) ? SwRestore : SwMaximize);
                break;
            case WindowControlOperation.Minimize:
                NativeMethods.ShowWindow(targetWindow, SwMinimize);
                break;
            case WindowControlOperation.Close:
                // 与点击标题栏关闭按钮、Alt+F4 一致地发送系统关闭命令，让 Flutter/Electron
                // 等应用走正常关闭请求流程；直接 PostMessage(WM_CLOSE) 可能被应用当作强制
                // 关闭而绕过其清理逻辑，进而触发插件退出时的快速失败异常。
                PostMessage(targetWindow, WmSysCommand, new IntPtr(ScClose), IntPtr.Zero);
                break;
        }
    }

    private static void ToggleTopMost(IntPtr targetWindow)
    {
        var style = GetWindowLong(targetWindow, GwlExStyle);
        var isTopMost = (style & WsExTopMost) != 0;
        NativeMethods.SetWindowPos(
            targetWindow,
            isTopMost ? HwndNoTopMost : HwndTopMost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }
}
