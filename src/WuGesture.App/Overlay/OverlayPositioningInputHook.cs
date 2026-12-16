using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WuGesture.App;

/// <summary>
/// 全屏拖拽定位期间临时安装的输入钩子：
/// - 低级键盘钩子只拦截 Esc（取消定位）；
/// - 低级鼠标钩子只拦截“预览卡片之外”的左键按下（点击关闭定位），其余鼠标输入原样放行。
/// 定位结束或覆盖层释放时立即卸载，避免平时让全系统输入流经本进程。
/// </summary>
internal sealed class OverlayPositioningInputHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmLeftButtonDown = 0x0201;
    private const int VkEscape = 0x1B;
    private const uint LlkInjected = 0x00000010;

    private readonly LowLevelKeyboardProc keyboardCallback;
    private readonly LowLevelMouseProc mouseCallback;
    private IntPtr keyboardHookId;
    private IntPtr mouseHookId;
    private Action? onEscape;
    private Func<Point, bool>? isInsideOverlay;
    private Action? onOutsideClick;
    private bool active;
    private bool disposed;

    public OverlayPositioningInputHook()
    {
        keyboardCallback = OnKeyboardMessage;
        mouseCallback = OnMouseMessage;
    }

    public void Start(Action onEscapeKey, Func<Point, bool> containsOverlayPoint, Action onOutsideLeftButtonDown)
    {
        if (disposed)
        {
            return;
        }

        onEscape = onEscapeKey;
        isInsideOverlay = containsOverlayPoint;
        onOutsideClick = onOutsideLeftButtonDown;
        active = true;
        if (keyboardHookId != IntPtr.Zero || mouseHookId != IntPtr.Zero)
        {
            return;
        }

        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        var moduleHandle = GetModuleHandle(currentModule?.ModuleName);
        keyboardHookId = SetWindowsHookEx(WhKeyboardLl, keyboardCallback, moduleHandle, 0);
        if (keyboardHookId == IntPtr.Zero)
        {
            active = false;
            ClearHandlers();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install the overlay positioning keyboard hook.");
        }

        mouseHookId = SetWindowsHookEx(WhMouseLl, mouseCallback, moduleHandle, 0);
        if (mouseHookId == IntPtr.Zero)
        {
            var errorCode = Marshal.GetLastWin32Error();
            UnhookWindowsHookEx(keyboardHookId);
            keyboardHookId = IntPtr.Zero;
            active = false;
            ClearHandlers();
            throw new Win32Exception(errorCode, "Failed to install the overlay positioning mouse hook.");
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        active = false;
        ClearHandlers();
        if (keyboardHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(keyboardHookId);
            keyboardHookId = IntPtr.Zero;
        }

        if (mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(mouseHookId);
            mouseHookId = IntPtr.Zero;
        }

        GC.SuppressFinalize(this);
    }

    private void ClearHandlers()
    {
        onEscape = null;
        isInsideOverlay = null;
        onOutsideClick = null;
    }

    private IntPtr OnKeyboardMessage(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && active && wParam.ToInt32() is WmKeyDown or WmSysKeyDown)
        {
            var hookStruct = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
            if (hookStruct.VirtualKeyCode == VkEscape && (hookStruct.Flags & LlkInjected) == 0)
            {
                var handler = onEscape;
                if (handler is not null)
                {
                    // 钩子回调里只投递通知；结束定位会卸载钩子和释放捕获，放到消息队列里执行更安全。
                    handler();
                    return new IntPtr(1);
                }
            }
        }

        return CallNextHookEx(keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr OnMouseMessage(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && active && wParam.ToInt32() == WmLeftButtonDown)
        {
            var hookStruct = Marshal.PtrToStructure<MouseHookStruct>(lParam);
            var point = new Point(hookStruct.Point.X, hookStruct.Point.Y);
            var contains = isInsideOverlay;
            var handler = onOutsideClick;
            if (contains is not null && handler is not null && !contains(point))
            {
                // 点击预览之外：吞掉这次按下并关闭定位，避免同时触发下方窗口的点击。
                handler();
                return new IntPtr(1);
            }
        }

        return CallNextHookEx(mouseHookId, nCode, wParam, lParam);
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct KeyboardHookStruct
    {
        public readonly uint VirtualKeyCode;
        public readonly uint ScanCode;
        public readonly uint Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct MouseHookStruct
    {
        public readonly NativePoint Point;
        public readonly uint MouseData;
        public readonly uint Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativePoint
    {
        public readonly int X;
        public readonly int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
