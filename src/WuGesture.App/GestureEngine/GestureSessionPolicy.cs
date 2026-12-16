using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed record GestureExecutionContext(
    string TargetWindowMode,
    IntPtr StartWindow,
    GestureScopeContext ScopeContext)
{
    public static GestureExecutionContext Empty { get; } = new(
        GestureConfigContract.WindowTargetModes.StartWindow,
        IntPtr.Zero,
        GestureScopeContext.Empty);

    public bool UsesStartWindow =>
        TargetWindowMode == GestureConfigContract.WindowTargetModes.StartWindow;
}

/// <summary>
/// 解析线程侧的手势会话策略：按目标窗口模式构建手势上下文（起始窗口与作用域），并判断当前
/// 是否命中排除应用、禁用桌面或禁用全屏。配置由 UI 线程经解析队列顺序写入；钩子/采集门线程
/// 使用的即时快照由 <see cref="GestureCapturePolicy"/> 独立维护，保持拆分前的双份语义。
/// </summary>
internal sealed class GestureSessionPolicy
{
    private readonly IGestureScopeContextProvider scopeContextProvider;
    private readonly ApplicationExclusionMatcher exclusionMatcher = new();
    private string targetWindowMode = GestureConfigContract.WindowTargetModes.StartWindow;
    private bool disableGesturesInFullscreen;
    private bool disableGesturesOnDesktop;

    public GestureSessionPolicy(IGestureScopeContextProvider scopeContextProvider)
    {
        this.scopeContextProvider = scopeContextProvider;
    }

    public void UpdateTargetWindowMode(string normalizedMode)
    {
        targetWindowMode = normalizedMode;
    }

    public void UpdateExcludedApplications(ExcludedApplicationConfig[] snapshot)
    {
        exclusionMatcher.Update(snapshot);
    }

    public void UpdateFullscreenBehavior(bool disableGestures)
    {
        disableGesturesInFullscreen = disableGestures;
    }

    public void UpdateDesktopBehavior(bool disableGestures)
    {
        disableGesturesOnDesktop = disableGestures;
    }

    public bool IsDisabledInFullscreen()
    {
        return disableGesturesInFullscreen && ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow();
    }

    public bool IsDisabledOnDesktop()
    {
        return disableGesturesOnDesktop && DesktopWindowClassifier.IsDesktopSurface(NativeMethods.GetForegroundWindow());
    }

    public GestureExecutionContext CreateContext(Point startLocation)
    {
        if (targetWindowMode == GestureConfigContract.WindowTargetModes.StartWindow)
        {
            var startTarget = GestureCapturePolicy.ResolveStartTargetWindow(startLocation);
            return new GestureExecutionContext(
                targetWindowMode,
                startTarget,
                scopeContextProvider.GetContextForWindow(startTarget));
        }

        return new GestureExecutionContext(
            targetWindowMode,
            IntPtr.Zero,
            scopeContextProvider.GetCurrentContext());
    }

    public bool IsGestureExcluded(GestureExecutionContext context)
    {
        return context.UsesStartWindow
            ? exclusionMatcher.IsGestureExcluded(context.StartWindow)
            : exclusionMatcher.IsGestureExcluded();
    }
}
