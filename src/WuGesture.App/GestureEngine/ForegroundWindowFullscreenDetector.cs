using System.Drawing;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

internal static class ForegroundWindowFullscreenDetector
{
    public static bool IsFullscreenForegroundWindow()
    {
        var foregroundWindow = NativeMethods.GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero ||
            !NativeMethods.IsWindow(foregroundWindow) ||
            !NativeMethods.IsWindowVisible(foregroundWindow) ||
            NativeMethods.IsIconic(foregroundWindow) ||
            IsCurrentProcessWindow(foregroundWindow) ||
            IsShellWindow(foregroundWindow))
        {
            return false;
        }

        var windowInfo = new WindowInfo
        {
            CbSize = (uint)Marshal.SizeOf<WindowInfo>()
        };

        if (!GetWindowInfo(foregroundWindow, ref windowInfo))
        {
            return false;
        }

        var monitor = MonitorFromWindow(foregroundWindow, NativeMethods.MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var monitorInfo = new NativeMethods.MonitorInfoEx
        {
            Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo) ||
            !FullscreenWindowHeuristics.CoversMonitor(
                ToRectangle(windowInfo.WindowRect),
                ToRectangle(monitorInfo.MonitorArea)))
        {
            return false;
        }

        if (FullscreenWindowHeuristics.HasCaption(windowInfo.Style))
        {
            return false;
        }

        return FullscreenWindowHeuristics.IsFullscreenWithoutMaximizeChrome(windowInfo.Style, NativeMethods.IsZoomed(foregroundWindow));
    }

    private static Rectangle ToRectangle(NativeMethods.Rect rect)
    {
        return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    private static bool IsCurrentProcessWindow(IntPtr window)
    {
        return NativeMethods.GetWindowThreadProcessId(window, out var processId) != 0 &&
               processId == (uint)Environment.ProcessId;
    }

    private static bool IsShellWindow(IntPtr window)
    {
        return NativeMethods.GetWindowClassName(window) is
            "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW";
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowInfo(IntPtr hWnd, ref WindowInfo windowInfo);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowInfo
    {
        public uint CbSize;
        public NativeMethods.Rect WindowRect;
        public NativeMethods.Rect ClientRect;
        public uint Style;
        public uint ExStyle;
        public uint WindowStatus;
        public uint WindowBorderWidth;
        public uint WindowBorderHeight;
        public ushort WindowType;
        public ushort CreatorVersion;
    }
}
