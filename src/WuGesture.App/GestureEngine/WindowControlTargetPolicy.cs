using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 决定一个窗口能否接收窗口控制动作（最小化、最大化、置顶、关闭）以及手势动作前的
/// 前台激活。只有真正的应用窗口才允许：
/// <list type="bullet">
/// <item>桌面、任务栏、任务视图、Alt+Tab 切换器、开始菜单、搜索和 Shell 弹层；</item>
/// <item>隐藏窗口、被 DWM 遮蔽的窗口（其他虚拟桌面、挂起的 UWP 应用）；</item>
/// <item>属于 Shell 宿主进程的窗口（explorer 的文件夹窗口除外）。</item>
/// </list>
/// 判定规则在 <see cref="ShellUiWindowHeuristics"/> 中；Win32 查询通过委托注入，便于单元测试。
/// </summary>
internal static class WindowControlTargetPolicy
{
    private const int MaximumRelatedWindows = 32;
    private const int DwmWindowAttributeCloaked = 14;

    public static bool IsWindowControlTarget(IntPtr window)
    {
        return IsWindowControlTarget(
            window,
            NativeMethods.IsWindow,
            hwnd => NativeMethods.GetAncestor(hwnd, NativeMethods.GetAncestorRoot),
            NativeMethods.IsWindowVisible,
            IsCloaked,
            hwnd => GetWindow(hwnd, NativeMethods.GetWindowOwner),
            NativeMethods.GetWindowClassName,
            WindowProcessCache.GetProcessName,
            DesktopWindowClassifier.IsDesktopSurface);
    }

    public static bool IsWindowControlTarget(
        IntPtr window,
        Func<IntPtr, bool> isWindow,
        Func<IntPtr, IntPtr> rootWindow,
        Func<IntPtr, bool> isVisible,
        Func<IntPtr, bool> isCloaked,
        Func<IntPtr, IntPtr> ownerWindow,
        Func<IntPtr, string> windowClassName,
        Func<IntPtr, string> processName,
        Func<IntPtr, bool> isDesktopSurface)
    {
        if (window == IntPtr.Zero || !isWindow(window))
        {
            return false;
        }

        // Work with the top-level window: child controls (for example the CoreWindow inside a
        // UWP ApplicationFrameWindow) must not be mistaken for a Shell surface.
        var root = rootWindow(window);
        if (root == IntPtr.Zero)
        {
            return false;
        }

        if (!ShellUiWindowHeuristics.IsInteractableWindow(isVisible(root), isCloaked(root)))
        {
            return false;
        }

        var visited = new HashSet<IntPtr>();
        for (var current = root;
             current != IntPtr.Zero && visited.Count < MaximumRelatedWindows && visited.Add(current);
             current = ownerWindow(current))
        {
            if (isDesktopSurface(current) ||
                ShellUiWindowHeuristics.IsShellUiWindow(windowClassName(current), processName(current)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsCloaked(IntPtr window)
    {
        return DwmGetWindowAttribute(window, DwmWindowAttributeCloaked, out var cloaked, sizeof(int)) == 0 &&
               cloaked != 0;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
