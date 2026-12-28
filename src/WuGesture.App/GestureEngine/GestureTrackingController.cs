using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed record GestureStartInput(
    Point Location,
    GestureInputButton Button,
    GestureModifierButtons Modifiers,
    long Timestamp,
    string? RecordingRequestId);

/// <summary>
/// 跟踪中会话的状态机与完成流程：开始跟踪、移动采样、修饰键与滚轮处理、预览与进度发布、
/// 取消以及松键后的规则匹配和动作派发。这里的所有可变状态只在解析线程上读写；
/// <see cref="GestureService"/> 负责把钩子事件按顺序投递进来、转发公开事件并管生命周期。
/// </summary>
internal sealed partial class GestureTrackingController
{
    private enum ActiveMouseButton
    {
        None,
        Right,
        Middle
    }

    private readonly Action<Action> post;
    private readonly Func<bool> isDisposed;
    private readonly Func<Point, double> dpiScaleProvider;
    private readonly GestureRecognizer recognizer = new();
    private readonly GestureSession session = new();
    private readonly GestureSessionFeedback feedback;
    private readonly GestureSessionPolicy sessionPolicy;
    private readonly WheelGestureController wheelGesture = new();
    private readonly ActionDispatcher actionDispatcher;
    private readonly EdgeClickController edgeClickController;
    private readonly GestureInputCapture inputCapture;
    private GestureMatcher matcher;
    private int minimumGestureDistance = GestureRuntimeDefaults.MinimumGestureDistance;
    private double dpiScale = 1.0;
    private string? recordingRequestId;
    private GestureExecutionContext activeGestureContext = GestureExecutionContext.Empty;
    private bool isPaused;
    private ActiveMouseButton activeMouseButton = ActiveMouseButton.None;
    private GestureModifierButtons activeModifiers = GestureModifierButtons.None;
    private long nextSessionId;

    public GestureTrackingController(
        GestureMatcher matcher,
        IGestureScopeContextProvider? scopeContextProvider,
        ActionExecutor actionExecutor,
        EdgeClickController edgeClickController,
        GestureInputCapture inputCapture,
        Action<Action> post,
        Func<bool> isDisposed,
        Func<Point, double>? dpiScaleProvider = null)
    {
        this.matcher = matcher;
        ApplyMatcher(matcher);
        this.edgeClickController = edgeClickController;
        this.inputCapture = inputCapture;
        this.post = post;
        this.isDisposed = isDisposed;
        this.dpiScaleProvider = dpiScaleProvider ?? (_ => 1.0);
        sessionPolicy = new GestureSessionPolicy(scopeContextProvider ?? new ForegroundWindowScopeContextProvider());
        feedback = new GestureSessionFeedback(session, post, isDisposed);
        feedback.PreviewMatched += (_, args) => PreviewMatched?.Invoke(this, args);
        feedback.PreviewCleared += (_, args) => PreviewCleared?.Invoke(this, args);
        feedback.ProgressChanged += (_, args) => ProgressChanged?.Invoke(this, args);
        actionDispatcher = new ActionDispatcher(actionExecutor, post, isDisposed);
        actionDispatcher.ActionFailed += (_, args) => ActionFailed?.Invoke(this, args);
    }

    public event EventHandler<GestureRecognizedEventArgs>? Recognized;

    public event EventHandler<GestureRecordingCompletedEventArgs>? RecordingCompleted;

    public event EventHandler<GestureRecognizedEventArgs>? PreviewMatched;

    public event EventHandler<GesturePreviewClearedEventArgs>? PreviewCleared;

    public event EventHandler<GestureProgressEventArgs>? ProgressChanged;

    public event EventHandler<GestureActionFailedEventArgs>? ActionFailed;

    public void UpdateMatcher(GestureMatcher newMatcher)
    {
        // Keep the parser-side matcher in step with configuration reloads.
        ApplyMatcher(newMatcher);
    }

    private void ApplyMatcher(GestureMatcher newMatcher)
    {
        matcher = newMatcher;
        // 斜向门控只取决于规则库，与灵敏度档位无关；ApplySensitivity 不重置该掩码。
        recognizer.ApplyRulePatterns(newMatcher.Rules.Select(rule => (IReadOnlyList<GestureDirection>)rule.Pattern));
    }

    public void ApplySensitivity(int percent)
    {
        recognizer.ApplySensitivity(percent);
        minimumGestureDistance = recognizer.MinimumGestureDistance;
    }

    public void ApplyExcludedApplications(ExcludedApplicationConfig[] snapshot)
    {
        sessionPolicy.UpdateExcludedApplications(snapshot);
        if (session.IsTracking && recordingRequestId is null && sessionPolicy.IsGestureExcluded(activeGestureContext))
        {
            CancelTracking();
        }
    }

    public void ApplyFullscreenBehavior(bool disableGestures)
    {
        sessionPolicy.UpdateFullscreenBehavior(disableGestures);
        if (sessionPolicy.IsDisabledInFullscreen())
        {
            CancelTracking();
        }
    }

    public void ApplyDesktopBehavior(bool disableGestures)
    {
        sessionPolicy.UpdateDesktopBehavior(disableGestures);
        if (sessionPolicy.IsDisabledOnDesktop())
        {
            CancelTracking();
        }
    }

    public void UpdateTargetWindowMode(string normalizedMode)
    {
        sessionPolicy.UpdateTargetWindowMode(normalizedMode);
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
        if (paused)
        {
            CancelTracking();
        }
    }

    public void BeginRecording(string requestId)
    {
        if (recordingRequestId == requestId)
        {
            return;
        }

        CancelTracking();
        recordingRequestId = requestId;
        feedback.ClearPreview();
    }

    public void EndRecording()
    {
        if (recordingRequestId is null)
        {
            return;
        }

        recordingRequestId = null;
        if (session.IsTracking)
        {
            CancelTracking();
            return;
        }

        feedback.ClearPreview();
    }

    /// <summary>
    /// Tells the overlay coordinator whether a newer session has started, so delayed UI
    /// callbacks from an older session are ignored.
    /// </summary>
    public bool HasNewerSession(long sessionId)
    {
        return Volatile.Read(ref nextSessionId) > sessionId;
    }

    public void StartTracking(GestureStartInput item)
    {
        var button = ToActiveMouseButton(item.Button);
        var recordingId = item.RecordingRequestId;
        if (session.IsCompleting)
        {
            GestureStartDiagnostics.ReportButtonDownRecoveredWhileCompleting(
                ToPublicButton(button),
                session.Id);
            session.Cancel();
        }

        if (session.IsTracking)
        {
            CancelTracking();
        }

        if (recordingId is not null)
        {
            recordingRequestId = recordingId;
        }

        var startTimestamp = item.Timestamp;
        var gestureContext = recordingId is null
            ? sessionPolicy.CreateContext(item.Location)
            : GestureExecutionContext.Empty;
        var contextCompletedAt = Stopwatch.GetTimestamp();

        var isExcluded = recordingId is null && sessionPolicy.IsGestureExcluded(gestureContext);
        var exclusionCompletedAt = Stopwatch.GetTimestamp();
        var fullscreenChecked = recordingId is null && !isExcluded;
        var isFullscreen = fullscreenChecked && sessionPolicy.IsDisabledInFullscreen();
        var fullscreenCompletedAt = Stopwatch.GetTimestamp();
        if (recordingId is null && (isExcluded || isFullscreen))
        {
            GestureStartDiagnostics.ReportButtonDown(
                startTimestamp,
                contextCompletedAt,
                exclusionCompletedAt,
                fullscreenCompletedAt,
                ToPublicButton(button),
                gestureContext.TargetWindowMode,
                gestureContext.StartWindow,
                gestureContext.ScopeContext,
                isExcluded,
                isFullscreen,
                fullscreenChecked);
            // The button-down already armed wheel capture; this gesture is excluded, so release the wheel
            // back to the target app instead of silently swallowing the next scroll.
            inputCapture.SetWheelCaptureAllowed(false);
            return;
        }

        if (recordingId is null)
        {
            GestureStartDiagnostics.ReportButtonDown(
                startTimestamp,
                contextCompletedAt,
                exclusionCompletedAt,
                fullscreenCompletedAt,
                ToPublicButton(button),
                gestureContext.TargetWindowMode,
                gestureContext.StartWindow,
                gestureContext.ScopeContext,
                isExcluded,
                isFullscreen,
                fullscreenChecked);
        }

        // 阈值按逻辑单位定义，这里按光标所在显示器的 DPI 缩放为物理像素；每次手势开始取一次，
        // 跨显示器移动后下一次手势即可生效。
        dpiScale = GestureDpiScale.Normalize(dpiScaleProvider(item.Location));
        recognizer.ApplyDpiScale(dpiScale);
        minimumGestureDistance = recognizer.MinimumGestureDistance;

        activeMouseButton = button;
        activeModifiers = item.Modifiers;
        session.Start(Interlocked.Increment(ref nextSessionId), item.Location);
        activeGestureContext = gestureContext;
        wheelGesture.Reset();
        inputCapture.SetWheelCaptureAllowed(true);
        feedback.RaisePreviewCleared(session.Id);
        feedback.PublishProgress(session.Id, session.Snapshot(), [], true, ToPublicButton(button), force: true);
        if (recordingId is null)
        {
            edgeClickController.ShowSessionHint(item.Location, ToInputButton(button));
        }
    }

    public void ProcessMove(Point location, GestureModifierButtons modifiers, long timestamp)
    {
        if (isDisposed() || !session.IsTracking)
        {
            return;
        }

        activeModifiers = modifiers;

        if (recordingRequestId is null && sessionPolicy.IsDisabledInFullscreen())
        {
            CancelTracking();
            return;
        }

        // Once a wheel modifier has selected a rule the path is frozen, matching WGestures:
        // continued pointer movement while scrolling must not change the action.
        if (session.HasWheelActivity && wheelGesture.HasLockedPattern)
        {
            return;
        }

        // The edge-click hint only survives while the pointer stays inside the click tolerance.
        // Check before the sampling guard so a series of sub-sample moves still clears it.
        if (Distance(session.Points[0], location) > EdgeActionRuntimeDefaults.ClickEdgeMaxMove)
        {
            edgeClickController.ClearHint();
        }

        if (Distance(session.LastPoint, location) < GestureRuntimeDefaults.MinimumPointDistance * dpiScale)
        {
            return;
        }

        session.Append(location);
        PublishProgress(timestamp);
    }

    public void ProcessEnd(Point location, GestureInputButton button, GestureModifierButtons modifiers)
    {
        var activeButton = ToActiveMouseButton(button);
        if (!isDisposed() && session.IsTracking && activeMouseButton == activeButton)
        {
            activeModifiers = modifiers;
            FinishTracking(location, activeButton);
        }
    }

    /// <summary>
    /// Modifiers are sticky, so a newly pressed button can change which rule is previewed while
    /// the direction path stays the same. Refresh the hint immediately instead of waiting for the
    /// next movement sample.
    /// </summary>
    public void ProcessModifiersChanged(GestureModifierButtons modifiers)
    {
        activeModifiers = modifiers;
        if (isDisposed() || !session.IsTracking || recordingRequestId is not null || session.HasWheelActivity)
        {
            return;
        }

        var pattern = wheelGesture.ResolveOrRecognize(recognizer.Recognize(session.Points));
        RaisePreviewMatch(
            session.Id,
            session.Snapshot(),
            pattern,
            activeGestureContext.ScopeContext,
            ToPublicButton(activeMouseButton),
            activeModifiers);
    }

    private void CancelTracking()
    {
        if (!session.IsTracking && !session.IsCompleting)
        {
            return;
        }

        var button = activeMouseButton;
        var sessionId = session.Id;
        var path = session.Snapshot();

        activeMouseButton = ActiveMouseButton.None;
        activeModifiers = GestureModifierButtons.None;
        activeGestureContext = GestureExecutionContext.Empty;
        inputCapture.SetWheelCaptureAllowed(false);
        wheelGesture.Reset();
        feedback.ClearPreview(sessionId);
        edgeClickController.ClearHint();
        session.Cancel();
        feedback.PublishProgress(sessionId, path, [], false, ToPublicButton(button), force: true);
    }

    private void CompleteSession(long sessionId)
    {
        session.Complete(sessionId);
    }

    private static double Distance(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static GestureMouseButton ToPublicButton(ActiveMouseButton button)
    {
        return button == ActiveMouseButton.Middle ? GestureMouseButton.Middle : GestureMouseButton.Right;
    }

    private static ActiveMouseButton ToActiveMouseButton(GestureInputButton button)
    {
        return button == GestureInputButton.Middle
            ? ActiveMouseButton.Middle
            : ActiveMouseButton.Right;
    }

    private static GestureInputButton ToInputButton(ActiveMouseButton button)
    {
        return button == ActiveMouseButton.Middle
            ? GestureInputButton.Middle
            : GestureInputButton.Right;
    }
}
