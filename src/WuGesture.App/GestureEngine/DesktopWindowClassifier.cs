using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

internal static class DesktopWindowClassifier
{
    public static bool IsDesktopSurface(IntPtr window)
    {
        return DesktopSurfaceWalker.IsDesktopSurface(
            window,
            NativeMethods.GetWindowClassName,
            GetParent,
            hwnd => GetWindow(hwnd, NativeMethods.GetWindowOwner),
            hwnd => NativeMethods.GetAncestor(hwnd, NativeMethods.GetAncestorRoot),
            hwnd => NativeMethods.GetAncestor(hwnd, NativeMethods.GetAncestorRootOwner));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
}
