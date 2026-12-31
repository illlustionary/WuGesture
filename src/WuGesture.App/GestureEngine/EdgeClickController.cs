using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 边缘点击的完整状态机：绑定解析、热区判定、左键按下即触发、提示显示，以及右键/中键抬手后的
/// 点击判定和执行。跨线程状态都在这里收口，<see cref="GestureService"/> 只负责把钩子事件和
/// 配置变更转进来；提示事件和失败事件再转发给 UI。
/// </summary>
internal sealed class EdgeClickController
{
    /// <summary>日志来源保持 <c>GestureService</c>，避免拆分后日志检索方式发生变化。</summary>
    private const string LogSource = "GestureService";

    /// <summary>
    /// Left-button edge clicks are swallowed by the hook itself, so the state machine has to
    /// remember that the matching button-up must stay invisible to the target application even
    /// when the press was cancelled.
    /// </summary>
    private enum LeftEdgeClickState
    {
        None,
        Tracking,
        SwallowRelease
    }

    private readonly EdgeActionExecutor edgeActionExecutor;
    private readonly EdgeClickHintPublisher hintPublisher;
    private readonly Action<Action> post;
    private readonly Func<bool> isDisposed;
    private readonly Func<bool> isSuspended;
    private readonly object leftClickLock = new();
    private IReadOnlyList<EdgeActionConfig> actions = [];
    private GestureActionNameContext nameContext = GestureActionNameContext.Empty;
    private ApplicationExclusionMatcher exclusionMatcher = new();
    private int thickness = EdgeActionRuntimeDefaults.ClickEdgeThickness;
    private long suppressUntilTimestamp;
    private int hintEnabled = 1;
    private bool disableInFullscreen;
    private LeftEdgeClickState leftClickState;
    private Point leftClickStart;

    public EdgeClickController(
        ActionExecutor actionExecutor,
        Action<Action> post,
        Func<bool> isDisposed,
        Func<bool> isSuspended)
    {
        edgeActionExecutor = new EdgeActionExecutor(actionExecutor);
        this.post = post;
        this.isDisposed = isDisposed;
        this.isSuspended = isSuspended;
        hintPublisher = new EdgeClickHintPublisher(post, isDisposed);
        hintPublisher.Shown += (_, args) => HintShown?.Invoke(this, args);
        hintPublisher.Completed += (_, args) => HintCompleted?.Invoke(this, args);
        hintPublisher.Cleared += (_, _) => HintCleared?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler<EdgeClickHintEventArgs>? HintShown;

    public event EventHandler<EdgeClickHintEventArgs>? HintCompleted;

    public event EventHandler? HintCleared;

    public event EventHandler<EdgeActionFailedEventArgs>? ActionFailed;

    /// <summary>
    /// Publishes the edge-click bindings and hot-zone width. Only the click trigger type is kept:
    /// corners, friction edges and edge scrolling stay on <see cref="EdgeActionService"/>.
    /// </summary>
    public void UpdateActions(
        IEnumerable<EdgeActionConfig>? source,
        GestureActionNameContext? nameContext = null)
    {
        var clickActions = EdgeActionConfigNormalizer.Normalize(source)
            .Where(action => string.Equals(
                action.TriggerType,
                GestureConfigContract.EdgeTriggerTypes.Click,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (nameContext is not null)
        {
            Volatile.Write(ref this.nameContext, nameContext);
        }

        Volatile.Write(ref actions, clickActions);
        Cancel();
    }

    public void UpdateThickness(int value)
    {
        Volatile.Write(
            ref thickness,
            Math.Clamp(
                value,
                EdgeActionRuntimeDefaults.ClickEdgeMinThickness,
                EdgeActionRuntimeDefaults.ClickEdgeMaxThickness));
    }

    public void UpdateHintEnabled(bool enabled)
    {
        var previous = Interlocked.Exchange(ref hintEnabled, enabled ? 1 : 0);
        if (previous != 0 && !enabled)
        {
            ClearHint();
        }
    }

    public void UpdateFullscreenBehavior(bool disableEdgeActions)
    {
        Volatile.Write(ref disableInFullscreen, disableEdgeActions);
        Cancel();
    }

    public void UpdateExcludedApplications(ExcludedApplicationConfig[] snapshot)
    {
        Volatile.Write(ref exclusionMatcher, new ApplicationExclusionMatcher(snapshot));
        Cancel();
    }

    /// <summary>
    /// Ignores edge clicks for a short while after a power resume or display change, matching the
    /// edge polling service: the first cursor samples settle on (0, 0), which is a corner/edge.
    /// </summary>
    public void SuppressFor(TimeSpan duration)
    {
        var until = Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency);
        Interlocked.Exchange(ref suppressUntilTimestamp, until);
        Cancel();
    }

    /// <summary>
    /// Left-button edge click entry point. Runs synchronously on the low-level hook thread and
    /// swallows the press only when a matching enabled click binding exists for that edge.
    /// </summary>
    public void TryBegin(MouseHookEventArgs e)
    {
        if (!IsGatingAllowed() ||
            !TryResolve(GestureInputButton.Left, e.Location, out var config) ||
            config is null)
        {
            return;
        }

        lock (leftClickLock)
        {
            if (leftClickState != LeftEdgeClickState.None)
            {
                return;
            }

            leftClickState = LeftEdgeClickState.Tracking;
            leftClickStart = e.Location;
        }

        e.Handled = true;
        if (IsHintAllowed(config.HintEnabled))
        {
            hintPublisher.Show(EdgeActionNameFormatter.GetHintName(config, Volatile.Read(ref nameContext)), e.Location);
        }
    }

    public bool TryComplete(MouseHookEventArgs e)
    {
        Point start;
        LeftEdgeClickState state;
        lock (leftClickLock)
        {
            state = leftClickState;
            if (state == LeftEdgeClickState.None)
            {
                return false;
            }

            start = leftClickStart;
            leftClickState = LeftEdgeClickState.None;
        }

        // The press was swallowed by the hook, so the matching release must stay invisible too.
        e.Handled = true;
        if (state == LeftEdgeClickState.Tracking &&
            IsGatingAllowed() &&
            IsWithinClickSlop(start, e.Location) &&
            TryResolve(GestureInputButton.Left, start, out var config) &&
            config is not null)
        {
            Execute(config);
            CompleteHint(config, start);
        }
        else
        {
            ClearHint();
        }

        return true;
    }

    /// <summary>
    /// Cancels a pending left edge click when another button or a configuration change arrives.
    /// The release is still swallowed because the target never saw the press.
    /// </summary>
    public void Cancel()
    {
        lock (leftClickLock)
        {
            if (leftClickState == LeftEdgeClickState.Tracking)
            {
                leftClickState = LeftEdgeClickState.SwallowRelease;
            }
        }

        ClearHint();
    }

    public void ShowSessionHint(Point location, GestureInputButton button)
    {
        if (button == GestureInputButton.Left || !IsGatingAllowed())
        {
            return;
        }

        if (TryResolve(button, location, out var config) &&
            config is not null &&
            IsHintAllowed(config.HintEnabled))
        {
            hintPublisher.Show(EdgeActionNameFormatter.GetHintName(config, Volatile.Read(ref nameContext)), location);
        }
    }

    public void ClearHintIfMoved(Point location)
    {
        bool moved;
        lock (leftClickLock)
        {
            moved = leftClickState == LeftEdgeClickState.Tracking &&
                    !IsWithinClickSlop(leftClickStart, location);
        }

        if (moved)
        {
            ClearHint();
        }
    }

    public EdgeActionConfig? ResolveAtRelease(GestureInputButton button, Point start, Point release)
    {
        if (!IsWithinClickSlop(start, release))
        {
            return null;
        }

        if (!IsGatingAllowed())
        {
            return null;
        }

        return TryResolve(button, start, out var config) ? config : null;
    }

    public void CompleteHint(EdgeActionConfig config, Point location)
    {
        hintPublisher.Complete(EdgeActionNameFormatter.GetHintName(config, Volatile.Read(ref nameContext)), location);
    }

    public void ClearHint()
    {
        hintPublisher.Clear();
    }

    /// <summary>把点击执行投递到 UI 线程；调用方已确认不在 UI 线程时使用。</summary>
    public void Execute(EdgeActionConfig config)
    {
        post(() =>
        {
            if (!isDisposed())
            {
                ExecuteCore(config);
            }
        });
    }

    /// <summary>在 UI 线程上执行一次边缘点击，并把失败上报给 UI。</summary>
    public void ExecuteCore(EdgeActionConfig config)
    {
        if (edgeActionExecutor.TryExecute(config, out var actionName, out var error, Volatile.Read(ref nameContext)) ||
            error is null)
        {
            return;
        }

        AppLogger.Error(
            LogSource,
            "edge-click-action-failed",
            $"Edge click action failed: {actionName}.",
            error);
        post(() =>
        {
            if (!isDisposed())
            {
                ActionFailed?.Invoke(this, new EdgeActionFailedEventArgs(actionName, error));
            }
        });
    }

    private bool IsHintAllowed(bool? localHintEnabled)
    {
        // Null means "follow the global switch"; an explicit true/false overrides it.
        return localHintEnabled ?? Volatile.Read(ref hintEnabled) != 0;
    }

    private bool IsGatingAllowed()
    {
        if (isDisposed() || isSuspended() || IsSuppressed())
        {
            return false;
        }

        // Edge clicks honour the edge-action exclusion switch, not the gesture one: an
        // application may disable gestures while keeping edge actions enabled.
        if (Volatile.Read(ref exclusionMatcher).IsEdgeActionExcluded())
        {
            return false;
        }

        return !(Volatile.Read(ref disableInFullscreen) &&
                 ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow());
    }

    private bool IsSuppressed()
    {
        var until = Volatile.Read(ref suppressUntilTimestamp);
        return until != 0 && Stopwatch.GetTimestamp() < until;
    }

    private bool TryResolve(GestureInputButton button, Point location, out EdgeActionConfig? config)
    {
        config = null;
        var currentActions = Volatile.Read(ref actions);
        if (currentActions.Count == 0)
        {
            return false;
        }

        var edge = EdgeHitTester.GetClickEdge(location, Volatile.Read(ref thickness));
        if (edge == EdgeLocation.None)
        {
            return false;
        }

        var locationName = EdgeActionLocationMapper.ToConfigLocation(edge);
        var buttonName = ToConfigMouseButton(button);
        foreach (var action in currentActions)
        {
            if (!action.Enabled ||
                !string.Equals(action.MouseButton, buttonName, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(action.Location, locationName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (GestureConfigMapper.ToAction(action.Action) is null)
            {
                continue;
            }

            config = action;
            return true;
        }

        return false;
    }

    private static bool IsWithinClickSlop(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt((dx * dx) + (dy * dy)) <= EdgeActionRuntimeDefaults.ClickEdgeMaxMove;
    }

    private static string ToConfigMouseButton(GestureInputButton button)
    {
        return button switch
        {
            GestureInputButton.Left => GestureConfigContract.MouseButtons.Left,
            GestureInputButton.Middle => GestureConfigContract.MouseButtons.Middle,
            _ => GestureConfigContract.MouseButtons.Right
        };
    }
}
