using System.Drawing;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 钩子/采集门线程侧的手势采集门控策略：解析光标下的目标窗口，并按排除应用、桌面与全屏开关
/// 判断是否允许开始手势。配置由 UI 线程写入 volatile 快照，采集门后台线程提前评估窗口，
/// 钩子线程只读快照；解析线程侧的同名策略见 <see cref="GestureSessionPolicy"/>。
/// </summary>
internal sealed class GestureCapturePolicy
{
    private readonly GestureCaptureGate captureGate;
    private ApplicationExclusionMatcher captureExclusionMatcher = new();
    private string captureTargetWindowMode = GestureConfigContract.WindowTargetModes.StartWindow;
    private bool captureDisableGesturesInFullscreen;
    private bool captureDisableGesturesOnDesktop;

    public GestureCapturePolicy()
    {
        captureGate = new GestureCaptureGate(ResolveCaptureWindow, EvaluateCaptureBlocked);
    }

    public void Start()
    {
        captureGate.Start();
    }

    public void Stop()
    {
        captureGate.Stop();
    }

    public void UpdateExcludedApplications(ExcludedApplicationConfig[] snapshot)
    {
        Volatile.Write(ref captureExclusionMatcher, new ApplicationExclusionMatcher(snapshot));
    }

    public void UpdateFullscreenBehavior(bool disableGestures)
    {
        Volatile.Write(ref captureDisableGesturesInFullscreen, disableGestures);
    }

    public void UpdateDesktopBehavior(bool disableGestures)
    {
        Volatile.Write(ref captureDisableGesturesOnDesktop, disableGestures);
    }

    public void UpdateTargetWindowMode(string normalizedMode)
    {
        Volatile.Write(ref captureTargetWindowMode, normalizedMode);
    }

    /// <summary>在低层鼠标钩子线程上调用：只有快照缺失、过期或属于其他窗口时才做窗口解析。</summary>
    public bool CanCapture(Point location)
    {
        var targetWindow = ResolveCaptureWindow(location);
        if (captureGate.TryGetDecision(targetWindow, out var blocked))
        {
            return !blocked;
        }

        return !EvaluateCaptureBlocked(targetWindow);
    }

    public IntPtr ResolveCaptureWindow(Point location)
    {
        return Volatile.Read(ref captureTargetWindowMode) == GestureConfigContract.WindowTargetModes.StartWindow
            ? ResolveStartTargetWindow(location)
            : NativeMethods.GetForegroundWindow();
    }

    public bool EvaluateCaptureBlocked(IntPtr window)
    {
        var exclusionMatcher = Volatile.Read(ref captureExclusionMatcher);
        var isExcluded = Volatile.Read(ref captureTargetWindowMode) == GestureConfigContract.WindowTargetModes.StartWindow
            ? exclusionMatcher.IsGestureExcluded(window)
            : exclusionMatcher.IsGestureExcluded();
        if (isExcluded)
        {
            return true;
        }

        if (Volatile.Read(ref captureDisableGesturesOnDesktop) && DesktopWindowClassifier.IsDesktopSurface(window))
        {
            return true;
        }

        return Volatile.Read(ref captureDisableGesturesInFullscreen) &&
               ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow();
    }

    /// <summary>取光标位置所在窗口的顶层根窗口，供起始窗口模式的作用域与目标解析共用。</summary>
    internal static IntPtr ResolveStartTargetWindow(Point location)
    {
        var window = WindowFromPoint(location);
        if (window == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var rootWindow = NativeMethods.GetAncestor(window, NativeMethods.GetAncestorRoot);
        return rootWindow != IntPtr.Zero ? rootWindow : window;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);
}
