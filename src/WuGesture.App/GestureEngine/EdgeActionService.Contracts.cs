using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class EdgeActionFailedEventArgs : EventArgs
{
    public EdgeActionFailedEventArgs(string actionName, Exception exception)
    {
        ActionName = actionName;
        Exception = exception;
    }

    public string ActionName { get; }

    public Exception Exception { get; }
}

internal sealed class EdgeScrollHintEventArgs : EventArgs
{
    public EdgeScrollHintEventArgs(string actionName, Point location, string actionType, bool? hintEnabled)
    {
        ActionName = actionName;
        Location = location;
        ActionType = actionType;
        HintEnabled = hintEnabled;
    }

    public string ActionName { get; }

    public Point Location { get; }

    public string ActionType { get; }

    public bool? HintEnabled { get; }
}

/// <summary>
/// <see cref="EdgeActionService"/> 的测试接缝：可替换系统调用、边缘几何、时间来源与动作执行。
/// 未设置的项一律回退到真实系统实现，生产路径不依赖任何覆盖项。
/// </summary>
internal sealed class EdgeActionServiceDependencies
{
    /// <summary>未设置时投递到 UI 同步上下文（<see cref="UiThreadDispatcher.Post"/>）。</summary>
    public Action<Action>? Post { get; init; }

    /// <summary>替代 <see cref="NativeMethods.GetCursorPos"/>；返回 null 表示读取失败。</summary>
    public Func<Point?>? CursorPosition { get; init; }

    /// <summary>未设置时用 GetAsyncKeyState 检测左/右/中键是否按下。</summary>
    public Func<bool>? AnyMouseButtonPressed { get; init; }

    /// <summary>替代 <see cref="ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow"/>。</summary>
    public Func<bool>? IsFullscreenForegroundWindow { get; init; }

    /// <summary>替代 <see cref="ApplicationExclusionMatcher.IsEdgeActionExcluded"/>。</summary>
    public Func<bool>? IsEdgeActionExcluded { get; init; }

    /// <summary>替代 <see cref="EdgeHitTester.GetCorner(Point)"/>。</summary>
    public Func<Point, EdgeLocation>? GetCorner { get; init; }

    /// <summary>替代 <see cref="EdgeHitTester.GetFrictionEdge(Point)"/>。</summary>
    public Func<Point, EdgeLocation>? GetFrictionEdge { get; init; }

    /// <summary>替代 <see cref="EdgeHitTester.GetEdge(Point)"/>。</summary>
    public Func<Point, EdgeLocation>? GetEdge { get; init; }

    /// <summary>替代 <see cref="EdgeHitTester.GetFrictionDistanceToEdge(EdgeLocation, Point)"/>。</summary>
    public Func<EdgeLocation, Point, int>? GetFrictionDistanceToEdge { get; init; }

    /// <summary>替代 <see cref="EdgeActionExecutor.TryExecute"/> 的动作执行入口。</summary>
    public Func<EdgeActionConfig, EdgeActionExecutionResult>? Execute { get; init; }

    /// <summary>替代 <see cref="DateTime.UtcNow"/>；用于摩擦边方向变化与重置判定。</summary>
    public Func<DateTime>? UtcNow { get; init; }
}

/// <summary>一次边缘动作的执行结果，对应 <see cref="EdgeActionExecutor.TryExecute"/> 的输出参数。</summary>
internal readonly record struct EdgeActionExecutionResult(
    bool Success,
    string ActionName,
    Exception? Error);
