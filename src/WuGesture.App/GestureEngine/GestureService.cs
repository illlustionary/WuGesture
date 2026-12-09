using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

public sealed class GestureService : IDisposable
{
    private const int HotkeyForegroundWaitMilliseconds = 150;
    private const int HotkeyForegroundPollMilliseconds = 10;

    private enum ActiveMouseButton
    {
        None,
        Right,
        Middle
    }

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

    private readonly MouseHook mouseHook = new();
    private readonly GestureRecognizer recognizer = new();
    private GestureMatcher matcher;
    private readonly IGestureScopeContextProvider scopeContextProvider;
    private readonly ActionExecutor actionExecutor = new();
    private readonly ApplicationExclusionMatcher exclusionMatcher = new();
    private readonly GestureSession session = new();
    private readonly GestureParserWorker parserWorker = new();
    private readonly GestureInputCapture inputCapture;
    private readonly GestureCaptureGate captureGate;
    private readonly ConcurrentQueue<PendingAction> pendingActions = new();
    private GestureProgressEventArgs? pendingTrackingProgress;
    private ApplicationExclusionMatcher captureExclusionMatcher = new();
    private ApplicationExclusionMatcher captureEdgeExclusionMatcher = new();
    private int minimumGestureDistance = GestureRuntimeDefaults.MinimumGestureDistance;
    private int actionWorkerScheduled;
    private int trackingProgressPostScheduled;
    private string? recordingRequestId;
    private string targetWindowMode = GestureConfigContract.WindowTargetModes.StartWindow;
    private string captureTargetWindowMode = GestureConfigContract.WindowTargetModes.StartWindow;
    private GestureExecutionContext activeGestureContext = GestureExecutionContext.Empty;
    private SynchronizationContext? synchronizationContext;
    private bool isPaused;
    private bool disableGesturesInFullscreen;
    private bool disableGesturesOnDesktop;
    private volatile bool capturePaused;
    private volatile bool captureRecording;
    private bool captureDisableEdgeActionsInFullscreen;
    private ActiveMouseButton activeMouseButton = ActiveMouseButton.None;
    private GestureModifierButtons activeModifiers = GestureModifierButtons.None;
    private GestureWheelDirection? wheelAccumulatorDirection;
    private int wheelAccumulator;
    private IReadOnlyList<GestureDirection>? wheelLockedPattern;
    private GestureRule? wheelReleaseRule;
    private bool captureDisableGesturesInFullscreen;
    private bool captureDisableGesturesOnDesktop;
    private IReadOnlyList<EdgeActionConfig> edgeClickActions = [];
    private int edgeClickThickness = EdgeActionRuntimeDefaults.ClickEdgeThickness;
    private long edgeClickSuppressUntilTimestamp;
    private int edgeClickHintEnabled = 1;
    private readonly object edgeClickHintLock = new();
    private bool edgeClickHintShown;
    private long edgeClickHintVersion;
    private readonly object leftEdgeClickLock = new();
    private LeftEdgeClickState leftEdgeClickState;
    private Point leftEdgeClickStart;
    private long nextSessionId;
    private bool started;
    private volatile bool disposed;

    private sealed record PendingAction(
        long SessionId,
        IReadOnlyList<Point> Path,
        IReadOnlyList<GestureDirection> Pattern,
        GestureRule Rule,
        IntPtr TargetWindow,
        bool ActivateTargetWindow);

    private sealed record GestureExecutionContext(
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

    public event EventHandler<GestureRecognizedEventArgs>? GestureRecognized;

    public event EventHandler<GestureRecordingCompletedEventArgs>? GestureRecordingCompleted;

    public event EventHandler<GestureRecognizedEventArgs>? GesturePreviewMatched;

    public event EventHandler<GesturePreviewClearedEventArgs>? GesturePreviewCleared;

    public event EventHandler<GestureProgressEventArgs>? GestureProgressChanged;

    public event EventHandler<GestureActionFailedEventArgs>? GestureActionFailed;

    public event EventHandler<EdgeActionFailedEventArgs>? EdgeActionFailed;

    public event EventHandler<EdgeClickHintEventArgs>? EdgeClickHintShown;

    public event EventHandler<EdgeClickHintEventArgs>? EdgeClickHintCompleted;

    public event EventHandler? EdgeClickHintCleared;

    public GestureService(GestureMatcher matcher, IGestureScopeContextProvider? scopeContextProvider = null)
    {
        this.matcher = matcher;
        this.scopeContextProvider = scopeContextProvider ?? new ForegroundWindowScopeContextProvider();
        captureGate = new GestureCaptureGate(ResolveCaptureWindow, EvaluateCaptureBlocked);
        inputCapture = new GestureInputCapture(CanCaptureNormalGesture);
        inputCapture.GestureStarted += OnGestureStarted;
        inputCapture.GestureMoved += OnGestureMoved;
        inputCapture.GestureEnded += OnGestureEnded;
        inputCapture.GestureModifiersChanged += OnGestureModifiersChanged;
    }

    public void UpdateMatcher(GestureMatcher newMatcher)
    {
        // Keep the parser-side matcher in step with configuration reloads.
        EnqueueParserAction(service => service.matcher = newMatcher);
    }

    private sealed record GestureStartInput(
        Point Location,
        ActiveMouseButton Button,
        GestureModifierButtons Modifiers,
        long Timestamp,
        string? RecordingRequestId);

    public void ApplyGestureSensitivity(GestureSensitivityUiSettings settings)
    {
        var percent = settings.Percent;
        EnqueueParserAction(service =>
        {
            service.recognizer.ApplySensitivity(percent);
            service.minimumGestureDistance = service.recognizer.MinimumGestureDistance;
        });
    }

    public void UpdateExcludedApplications(IEnumerable<ExcludedApplicationConfig>? applications)
    {
        var snapshot = (applications ?? []).ToArray();
        Volatile.Write(ref captureExclusionMatcher, new ApplicationExclusionMatcher(snapshot));
        Volatile.Write(ref captureEdgeExclusionMatcher, new ApplicationExclusionMatcher(snapshot));
        CancelLeftEdgeClick();
        EnqueueParserAction(service =>
        {
            service.exclusionMatcher.Update(snapshot);
            if (service.session.IsTracking && service.recordingRequestId is null && service.IsGestureExcluded(service.activeGestureContext))
            {
                service.CancelTracking();
            }
        });
    }

    /// <summary>
    /// Publishes the edge-click bindings and hot-zone width. Only the click trigger type is kept:
    /// corners, friction edges and edge scrolling stay on <see cref="EdgeActionService"/>.
    /// </summary>
    public void UpdateEdgeClickActions(IEnumerable<EdgeActionConfig>? actions)
    {
        var clickActions = EdgeActionConfigNormalizer.Normalize(actions)
            .Where(action => string.Equals(
                action.TriggerType,
                GestureConfigContract.EdgeTriggerTypes.Click,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Volatile.Write(ref edgeClickActions, clickActions);
        CancelLeftEdgeClick();
    }

    public void UpdateEdgeClickThickness(int thickness)
    {
        Volatile.Write(
            ref edgeClickThickness,
            Math.Clamp(
                thickness,
                EdgeActionRuntimeDefaults.ClickEdgeMinThickness,
                EdgeActionRuntimeDefaults.ClickEdgeMaxThickness));
    }

    public void UpdateEdgeClickHintEnabled(bool enabled)
    {
        var previous = Interlocked.Exchange(ref edgeClickHintEnabled, enabled ? 1 : 0);
        if (previous != 0 && !enabled)
        {
            ClearEdgeClickHint();
        }
    }

    public void UpdateEdgeFullscreenBehavior(bool disableEdgeActions)
    {
        Volatile.Write(ref captureDisableEdgeActionsInFullscreen, disableEdgeActions);
        CancelLeftEdgeClick();
    }

    /// <summary>
    /// Ignores edge clicks for a short while after a power resume or display change, matching the
    /// edge polling service: the first cursor samples settle on (0, 0), which is a corner/edge.
    /// </summary>
    public void SuppressEdgeClicksFor(TimeSpan duration)
    {
        var until = Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency);
        Interlocked.Exchange(ref edgeClickSuppressUntilTimestamp, until);
        CancelLeftEdgeClick();
    }

    public void UpdateFullscreenBehavior(bool disableGestures)
    {
        Volatile.Write(ref captureDisableGesturesInFullscreen, disableGestures);
        EnqueueParserAction(service =>
        {
            service.disableGesturesInFullscreen = disableGestures;
            if (service.disableGesturesInFullscreen && ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow())
            {
                service.CancelTracking();
            }
        });
    }

    public void UpdateDesktopBehavior(bool disableGestures)
    {
        Volatile.Write(ref captureDisableGesturesOnDesktop, disableGestures);
        EnqueueParserAction(service =>
        {
            service.disableGesturesOnDesktop = disableGestures;
            if (service.disableGesturesOnDesktop && DesktopWindowClassifier.IsDesktopSurface(GetForegroundWindow()))
            {
                service.CancelTracking();
            }
        });
    }

    public void UpdateTargetWindowMode(string? mode)
    {
        var normalizedMode = NormalizeTargetWindowMode(mode);
        Volatile.Write(ref captureTargetWindowMode, normalizedMode);
        EnqueueParserAction(service => service.targetWindowMode = normalizedMode);
    }

    public void SetPaused(bool paused)
    {
        if (disposed)
        {
            return;
        }

        inputCapture.SetPaused(paused);
        capturePaused = paused;
        if (paused)
        {
            CancelLeftEdgeClick();
        }

        if (!paused)
        {
            StopRecording();
        }

        EnqueueParserAction(service =>
        {
            service.isPaused = paused;
            if (paused)
            {
                service.CancelTracking();
            }
        });
    }

    public void StartRecording(string requestId)
    {
        if (disposed)
        {
            return;
        }

        var trimmed = requestId.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        inputCapture.SetRecordingRequest(trimmed);
        captureRecording = true;
        CancelLeftEdgeClick();
        EnqueueParserAction(service =>
        {
            if (service.recordingRequestId == trimmed)
            {
                return;
            }

            service.CancelTracking();
            service.recordingRequestId = trimmed;
            service.ClearPreviewMatch();
        });
    }

    public void StopRecording()
    {
        inputCapture.SetRecordingRequest(null);
        captureRecording = false;
        EnqueueParserAction(service =>
        {
            if (service.recordingRequestId is null)
            {
                return;
            }

            service.recordingRequestId = null;
            if (service.session.IsTracking)
            {
                service.CancelTracking();
                return;
            }

            service.ClearPreviewMatch();
        });
    }

    public void Start()
    {
        if (disposed || started)
        {
            return;
        }

        synchronizationContext = SynchronizationContext.Current;
        parserWorker.Start();
        captureGate.Start();
        mouseHook.LeftButtonDown += OnLeftButtonDown;
        mouseHook.RightButtonDown += OnRightButtonDown;
        mouseHook.MiddleButtonDown += OnMiddleButtonDown;
        mouseHook.MouseMove += OnMouseMove;
        mouseHook.LeftButtonUp += OnLeftButtonUp;
        mouseHook.RightButtonUp += OnRightButtonUp;
        mouseHook.MiddleButtonUp += OnMiddleButtonUp;
        mouseHook.MouseWheel += OnMouseWheel;
        mouseHook.MouseHorizontalWheel += OnMouseHorizontalWheel;
        try
        {
            mouseHook.Start();
        }
        catch
        {
            mouseHook.LeftButtonDown -= OnLeftButtonDown;
            mouseHook.RightButtonDown -= OnRightButtonDown;
            mouseHook.MiddleButtonDown -= OnMiddleButtonDown;
            mouseHook.MouseMove -= OnMouseMove;
            mouseHook.LeftButtonUp -= OnLeftButtonUp;
            mouseHook.RightButtonUp -= OnRightButtonUp;
            mouseHook.MiddleButtonUp -= OnMiddleButtonUp;
            mouseHook.MouseWheel -= OnMouseWheel;
            mouseHook.MouseHorizontalWheel -= OnMouseHorizontalWheel;
            captureGate.Stop();
            parserWorker.Dispose();
            throw;
        }
        GestureStartDiagnostics.ReportServiceStarted();
        started = true;
    }

    public void Stop()
    {
        if (!started)
        {
            return;
        }

        mouseHook.LeftButtonDown -= OnLeftButtonDown;
        mouseHook.RightButtonDown -= OnRightButtonDown;
        mouseHook.MiddleButtonDown -= OnMiddleButtonDown;
        mouseHook.MouseMove -= OnMouseMove;
        mouseHook.LeftButtonUp -= OnLeftButtonUp;
        mouseHook.RightButtonUp -= OnRightButtonUp;
        mouseHook.MiddleButtonUp -= OnMiddleButtonUp;
        mouseHook.MouseWheel -= OnMouseWheel;
        mouseHook.MouseHorizontalWheel -= OnMouseHorizontalWheel;
        mouseHook.Dispose();
        captureGate.Stop();
        parserWorker.Dispose();
        started = false;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        inputCapture.Dispose();
        Stop();
    }

    private void OnLeftButtonDown(object? sender, MouseHookEventArgs e)
    {
        // A left press that acts as a modifier for a running gesture must be handled first,
        // otherwise it would be mistaken for an edge click near the screen border.
        inputCapture.HandleButtonDown(e, GestureInputButton.Left);
        if (!e.Handled)
        {
            TryBeginLeftEdgeClick(e);
        }
    }

    private void OnRightButtonDown(object? sender, MouseHookEventArgs e)
    {
        CancelLeftEdgeClick();
        inputCapture.HandleButtonDown(e, GestureInputButton.Right);
    }

    private void OnMiddleButtonDown(object? sender, MouseHookEventArgs e)
    {
        CancelLeftEdgeClick();
        inputCapture.HandleButtonDown(e, GestureInputButton.Middle);
    }

    private void OnMouseMove(object? sender, MouseHookEventArgs e)
    {
        ClearLeftEdgeClickHintIfMoved(e.Location);
        inputCapture.HandleMove(e);
    }

    private void OnLeftButtonUp(object? sender, MouseHookEventArgs e)
    {
        if (TryCompleteLeftEdgeClick(e))
        {
            return;
        }

        inputCapture.HandleButtonUp(e, GestureInputButton.Left);
    }

    private void OnRightButtonUp(object? sender, MouseHookEventArgs e)
    {
        inputCapture.HandleButtonUp(e, GestureInputButton.Right);
    }

    private void OnMiddleButtonUp(object? sender, MouseHookEventArgs e)
    {
        inputCapture.HandleButtonUp(e, GestureInputButton.Middle);
    }

    private void OnMouseHorizontalWheel(object? sender, MouseWheelHookEventArgs e)
    {
        // Horizontal scrolling is never a gesture modifier, but while a gesture is held it must
        // not leak to the target application either.
        if (disposed)
        {
            return;
        }

        if (inputCapture.ShouldCaptureWheel() || inputCapture.ShouldSuppressWheel())
        {
            e.Handled = true;
        }
    }

    private void OnMouseWheel(object? sender, MouseWheelHookEventArgs e)
    {
        // Runs on the low-level hook thread: the capture decision must be synchronous and cheap.
        if (disposed)
        {
            return;
        }

        if (inputCapture.ShouldCaptureWheel())
        {
            e.Handled = true;
            var delta = e.Delta;
            parserWorker.Enqueue(() => ProcessWheel(delta));
            return;
        }

        // Do not leak trailing scroll into the target app right after a gesture action.
        if (inputCapture.ShouldSuppressWheel())
        {
            e.Handled = true;
        }
    }

    private void OnGestureStarted(
        Point location,
        GestureInputButton button,
        GestureModifierButtons modifiers,
        long timestamp,
        string? recordingId)
    {
        var start = new GestureStartInput(location, ToActiveMouseButton(button), modifiers, timestamp, recordingId);
        parserWorker.Enqueue(() => StartTracking(start));
    }

    private void OnGestureMoved(Point location, GestureModifierButtons modifiers, long timestamp)
    {
        parserWorker.EnqueueLatestMove(() => ProcessMove(location, modifiers, timestamp));
    }

    private void OnGestureEnded(Point location, GestureInputButton button, GestureModifierButtons modifiers)
    {
        var activeButton = ToActiveMouseButton(button);
        parserWorker.EnqueueAfterLatestMove(() => ProcessEnd(location, activeButton, modifiers));
    }

    private void OnGestureModifiersChanged(GestureModifierButtons modifiers)
    {
        parserWorker.Enqueue(() => ProcessModifiersChanged(modifiers));
    }

    private void StartTracking(GestureStartInput item)
    {
        var button = item.Button;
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
            ? CreateGestureContext(item.Location)
            : GestureExecutionContext.Empty;
        var contextCompletedAt = Stopwatch.GetTimestamp();

        var isExcluded = recordingId is null && IsGestureExcluded(gestureContext);
        var exclusionCompletedAt = Stopwatch.GetTimestamp();
        var fullscreenChecked = recordingId is null && !isExcluded;
        var isFullscreen = fullscreenChecked && IsDisabledInFullscreen();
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

        activeMouseButton = button;
        activeModifiers = item.Modifiers;
        session.Start(Interlocked.Increment(ref nextSessionId), item.Location);
        activeGestureContext = gestureContext;
        ResetWheelGestureState();
        inputCapture.SetWheelCaptureAllowed(true);
        RaisePreviewCleared(session.Id);
        RaiseProgress(session.Id, session.Snapshot(), [], true, ToPublicButton(button), force: true);
        if (recordingId is null)
        {
            TryShowSessionEdgeClickHint(item.Location, button);
        }
    }

    private void ProcessMove(Point location, GestureModifierButtons modifiers, long timestamp)
    {
        if (disposed || !session.IsTracking)
        {
            return;
        }

        activeModifiers = modifiers;

        if (recordingRequestId is null && IsDisabledInFullscreen())
        {
            CancelTracking();
            return;
        }

        // Once a wheel modifier has selected a rule the path is frozen, matching WGestures:
        // continued pointer movement while scrolling must not change the action.
        if (session.HasWheelActivity && wheelLockedPattern is not null)
        {
            return;
        }

        // The edge-click hint only survives while the pointer stays inside the click tolerance.
        // Check before the sampling guard so a series of sub-sample moves still clears it.
        if (Distance(session.Points[0], location) > EdgeActionRuntimeDefaults.ClickEdgeMaxMove)
        {
            ClearEdgeClickHint();
        }

        if (Distance(session.LastPoint, location) < GestureRuntimeDefaults.MinimumPointDistance)
        {
            return;
        }

        session.Append(location);
        PublishProgress(timestamp);
    }

    private void ProcessEnd(Point location, ActiveMouseButton button, GestureModifierButtons modifiers)
    {
        if (!disposed && session.IsTracking && activeMouseButton == button)
        {
            activeModifiers = modifiers;
            FinishTracking(location, button);
        }
    }

    /// <summary>
    /// Modifiers are sticky, so a newly pressed button can change which rule is previewed while
    /// the direction path stays the same. Refresh the hint immediately instead of waiting for the
    /// next movement sample.
    /// </summary>
    private void ProcessModifiersChanged(GestureModifierButtons modifiers)
    {
        activeModifiers = modifiers;
        if (disposed || !session.IsTracking || recordingRequestId is not null || session.HasWheelActivity)
        {
            return;
        }

        var pattern = wheelLockedPattern ?? recognizer.Recognize(session.Points);
        RaisePreviewMatch(
            session.Id,
            session.Snapshot(),
            pattern,
            activeGestureContext.ScopeContext,
            ToPublicButton(activeMouseButton),
            activeModifiers);
    }

    private void ProcessWheel(int delta)
    {
        if (disposed || !session.IsTracking || recordingRequestId is not null ||
            activeMouseButton == ActiveMouseButton.None || delta == 0)
        {
            return;
        }

        if (IsDisabledInFullscreen())
        {
            CancelTracking();
            return;
        }

        var direction = delta > 0 ? GestureWheelDirection.Up : GestureWheelDirection.Down;
        if (wheelAccumulatorDirection != direction)
        {
            wheelAccumulatorDirection = direction;
            wheelAccumulator = 0;
        }

        wheelAccumulator += Math.Abs(delta);
        var notches = wheelAccumulator / GestureRuntimeDefaults.WheelNotchDelta;
        if (notches <= 0)
        {
            return;
        }

        // Keep the sub-notch remainder for high-resolution wheels, but cap one burst so a
        // single large delta cannot flood the action queue.
        wheelAccumulator -= notches * GestureRuntimeDefaults.WheelNotchDelta;
        notches = Math.Min(notches, 5);
        for (var index = 0; index < notches && session.IsTracking; index++)
        {
            HandleWheelNotch(direction);
        }
    }

    /// <summary>
    /// Applies one wheel notch as a modifier on the currently held gesture. The direction path
    /// and the wheel direction together identify the rule, mirroring WGestures' gesture model.
    /// </summary>
    private void HandleWheelNotch(GestureWheelDirection direction)
    {
        var sessionId = session.Id;
        var button = ToPublicButton(activeMouseButton);
        var gestureContext = activeGestureContext;

        // Scrolling turns the press into a wheel gesture, so the click hint must go away before
        // the wheel preview (if any) takes over the bubble.
        ClearEdgeClickHint();

        // Any consumed notch suppresses the "tiny movement = replay a normal click" fallback,
        // even when no wheel-modifier rule matches.
        session.MarkWheelActivity();

        // Freeze the direction path once a wheel modifier has identified a rule: continued
        // movement while scrolling must not turn the gesture into a different action.
        var pattern = wheelLockedPattern ?? recognizer.Recognize(session.Points);
        var rule = matcher.MatchWheel(direction, pattern, gestureContext.ScopeContext, button, activeModifiers);
        if (rule is null)
        {
            wheelReleaseRule = null;
            ClearPreviewMatch(sessionId);
            return;
        }

        if (wheelLockedPattern is null)
        {
            wheelLockedPattern = pattern.ToArray();
        }

        // The preview owns the visible hint while a wheel modifier is active; it follows the
        // current wheel direction and stays on screen for the rest of the session.
        ShowWheelPreview(sessionId, pattern, rule);

        if (rule.ExecuteOnWheel)
        {
            // Continuous mode: every notch executes immediately and releasing the button does
            // not execute again. Like WGestures, executing a wheel action must not end the
            // visual session, so the trail and hint stay visible while the user keeps scrolling.
            wheelReleaseRule = null;
            ExecuteWheelAction(sessionId, session.Snapshot(), pattern, rule, gestureContext, direction, raiseRecognized: false);
            return;
        }

        // One-shot mode: the wheel only selects the rule. The latest modifier wins and the
        // action executes once when the gesture button is released.
        wheelReleaseRule = rule;
    }

    private void ShowWheelPreview(
        long sessionId,
        IReadOnlyList<GestureDirection> pattern,
        GestureRule rule)
    {
        if (!session.TryBeginPreview(sessionId, rule.ActionName))
        {
            return;
        }

        PostPreview(sessionId, session.Snapshot(), pattern, rule.ActionName);
    }

    private void ExecuteWheelAction(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        GestureRule rule,
        GestureExecutionContext gestureContext,
        GestureWheelDirection direction,
        bool raiseRecognized)
    {
        Post(() =>
        {
            if (disposed)
            {
                return;
            }

            try
            {
                if (raiseRecognized)
                {
                    GestureRecognized?.Invoke(this, new GestureRecognizedEventArgs(sessionId, path, pattern, rule.ActionName));
                }

                var targetWindow = gestureContext.UsesStartWindow
                    ? gestureContext.StartWindow
                    : GetForegroundWindow();
                var isRejectedWindowControlTarget = rule.Action is WindowControlAction &&
                                                    targetWindow != IntPtr.Zero &&
                                                    !WindowControlTargetPolicy.IsWindowControlTarget(targetWindow);
                if (isRejectedWindowControlTarget)
                {
                    return;
                }

                if (RunsInBackground(rule))
                {
                    if (gestureContext.UsesStartWindow && gestureContext.StartWindow == IntPtr.Zero)
                    {
                        return;
                    }

                    DispatchAction(new PendingAction(
                        sessionId,
                        path,
                        pattern,
                        rule,
                        targetWindow,
                        gestureContext.UsesStartWindow));
                    return;
                }

                if (gestureContext.UsesStartWindow)
                {
                    if (gestureContext.StartWindow == IntPtr.Zero)
                    {
                        return;
                    }

                    SetForegroundWindowForAction(gestureContext.StartWindow);
                }

                actionExecutor.Execute(rule, targetWindow);
            }
            catch (Exception exception)
            {
                AppLogger.Error(
                    "GestureService",
                    "wheel-action-failed",
                    $"Wheel gesture action failed. Session: {sessionId}; action: {rule.ActionName}; direction: {direction}.",
                    exception);
                GestureActionFailed?.Invoke(
                    this,
                    new GestureActionFailedEventArgs(sessionId, path, pattern, rule.ActionName, exception));
            }
        });
    }

    private void ResetWheelGestureState()
    {
        wheelAccumulatorDirection = null;
        wheelAccumulator = 0;
        wheelLockedPattern = null;
        wheelReleaseRule = null;
    }

    private void EnqueueParserAction(Action<GestureService> action)
    {
        if (!disposed)
        {
            parserWorker.Enqueue(() => action(this));
        }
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
        ResetWheelGestureState();
        ClearPreviewMatch(sessionId);
        ClearEdgeClickHint();
        session.Cancel();
        RaiseProgress(sessionId, path, [], false, ToPublicButton(button), force: true);
    }

    private void FinishTracking(Point location, ActiveMouseButton button)
    {
        var completionStartedAt = Stopwatch.GetTimestamp();
        var sessionId = session.Id;
        var recordingId = recordingRequestId;
        var gestureContext = activeGestureContext;
        var modifiers = activeModifiers;
        var hasWheelActivity = session.HasWheelActivity;
        var wheelPattern = hasWheelActivity
            ? wheelLockedPattern ?? recognizer.Recognize(session.Points)
            : [];
        var wheelRuleToRun = hasWheelActivity ? wheelReleaseRule : null;
        recordingRequestId = null;
        session.BeginCompleting();
        activeMouseButton = ActiveMouseButton.None;
        activeModifiers = GestureModifierButtons.None;
        activeGestureContext = GestureExecutionContext.Empty;
        inputCapture.SetWheelCaptureAllowed(false);
        if (hasWheelActivity)
        {
            inputCapture.SuppressWheelFor(GestureRuntimeDefaults.WheelSuppressionAfterGesture);
        }

        ResetWheelGestureState();
        session.Append(location);
        var path = session.Snapshot();

        if (recordingId is not null)
        {
            var recordingPattern = recognizer.Recognize(session.Points);
            RaiseProgress(sessionId, path, recordingPattern, false, ToPublicButton(button), force: true);
            ClearPreviewMatch(sessionId);
            CompleteSession(sessionId);
            Post(() =>
            {
                if (disposed)
                {
                    return;
                }

                GestureRecordingCompleted?.Invoke(
                    this,
                    new GestureRecordingCompletedEventArgs(
                        sessionId,
                        recordingId,
                        path,
                        recordingPattern,
                        ToPublicButton(button),
                        modifiers));
            });
            return;
        }

        if (hasWheelActivity)
        {
            var wheelButton = ToPublicButton(button);
            RaiseProgress(sessionId, path, wheelPattern, false, wheelButton, force: true);
            CompleteSession(sessionId);
            if (wheelRuleToRun is not null)
            {
                // One-shot wheel rules execute after the gesture button is released. Continuous
                // rules already ran on each notch and are not executed again here.
                ExecuteWheelAction(
                    sessionId,
                    path,
                    wheelPattern,
                    wheelRuleToRun,
                    gestureContext,
                    wheelRuleToRun.WheelModifier ?? GestureWheelDirection.Up,
                    raiseRecognized: true);
            }

            return;
        }

        if (session.Points.Count < 2 || PathLength(session.Points) < minimumGestureDistance)
        {
            RaiseProgress(sessionId, path, [], false, ToPublicButton(button), force: true);
            var startLocation = path.Count > 0 ? path[0] : location;
            CompleteSession(sessionId);

            if (button is ActiveMouseButton.Right or ActiveMouseButton.Middle)
            {
                var inputButton = button == ActiveMouseButton.Middle
                    ? GestureInputButton.Middle
                    : GestureInputButton.Right;
                var edgeClick = ResolveEdgeClickAtRelease(inputButton, startLocation, location);
                if (edgeClick is not null)
                {
                    CompleteEdgeClickHint(EdgeActionNameFormatter.GetHintName(edgeClick), startLocation);
                }
                else
                {
                    ClearEdgeClickHint();
                }

                Post(() =>
                {
                    if (disposed)
                    {
                        return;
                    }

                    if (edgeClick is not null)
                    {
                        ExecuteEdgeClickCore(edgeClick);
                        return;
                    }

                    if (inputButton == GestureInputButton.Middle)
                    {
                        MouseInput.ReplayMiddleClick();
                    }
                    else
                    {
                        MouseInput.ReplayRightClick();
                    }
                });
            }

            return;
        }

        var publicButton = ToPublicButton(button);
        var pattern = recognizer.Recognize(session.Points);
        var rule = matcher.Match(pattern, gestureContext.ScopeContext, publicButton, modifiers);
        if (rule is null)
        {
            RaiseProgress(sessionId, path, pattern, false, publicButton, force: true);
            CompleteSession(sessionId);
            return;
        }

        var postedAt = Stopwatch.GetTimestamp();
        CompleteSession(sessionId);
        Post(() =>
        {
            var callbackStartedAt = Stopwatch.GetTimestamp();
            var feedbackCompletedAt = callbackStartedAt;
            var targetCheckedAt = feedbackCompletedAt;
            var foregroundActivatedAt = targetCheckedAt;
            var outcome = "completed";
            if (disposed)
            {
                return;
            }

            try
            {
                GestureRecognized?.Invoke(this, new GestureRecognizedEventArgs(sessionId, path, pattern, rule.ActionName));
                feedbackCompletedAt = Stopwatch.GetTimestamp();
                var targetWindow = gestureContext.UsesStartWindow
                    ? gestureContext.StartWindow
                    : GetForegroundWindow();
                // Only real application windows may receive window control. Desktop, taskbar,
                // task view, Alt+Tab switcher, start menu, search, shell flyouts and hidden or
                // cloaked windows are rejected: sending them ShowWindow/WM_CLOSE can hang or
                // crash explorer.exe.
                var isRejectedWindowControlTarget = rule.Action is WindowControlAction &&
                                                    targetWindow != IntPtr.Zero &&
                                                    !WindowControlTargetPolicy.IsWindowControlTarget(targetWindow);
                targetCheckedAt = Stopwatch.GetTimestamp();
                if (isRejectedWindowControlTarget)
                {
                    outcome = "non-application-window-control-ignored";
                    return;
                }

                if (RunsInBackground(rule))
                {
                    if (gestureContext.UsesStartWindow && gestureContext.StartWindow == IntPtr.Zero)
                    {
                        outcome = "start-window-unresolved";
                        return;
                    }

                    DispatchAction(new PendingAction(
                        sessionId,
                        path,
                        pattern,
                        rule,
                        targetWindow,
                        gestureContext.UsesStartWindow));
                    foregroundActivatedAt = Stopwatch.GetTimestamp();
                    outcome = "dispatched";
                }
                else
                {
                    if (gestureContext.UsesStartWindow)
                    {
                        if (gestureContext.StartWindow == IntPtr.Zero)
                        {
                            outcome = "start-window-unresolved";
                            return;
                        }

                        SetForegroundWindowForAction(gestureContext.StartWindow);
                    }

                    foregroundActivatedAt = Stopwatch.GetTimestamp();
                    actionExecutor.Execute(rule, targetWindow);
                }
            }
            catch (Exception exception)
            {
                outcome = $"failed:{exception.GetType().Name}";
                AppLogger.Error("GestureService", "action-failed", $"Gesture action failed. Session: {sessionId}; action: {rule.ActionName}; pattern: {string.Join(",", pattern)}.", exception);
                GestureActionFailed?.Invoke(this, new GestureActionFailedEventArgs(sessionId, path, pattern, rule.ActionName, exception));
            }
            finally
            {
                GestureStartDiagnostics.ReportMatchedCompletion(
                    completionStartedAt,
                    postedAt,
                    callbackStartedAt,
                    feedbackCompletedAt,
                    targetCheckedAt,
                    foregroundActivatedAt,
                    Stopwatch.GetTimestamp(),
                    publicButton,
                    rule.ActionName,
                    outcome);
            }
        });
    }

    private void DispatchAction(PendingAction action)
    {
        pendingActions.Enqueue(action);
        ScheduleActionWorker();
    }

    private void ScheduleActionWorker()
    {
        if (Interlocked.Exchange(ref actionWorkerScheduled, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem<object?>(static state =>
            {
                ((GestureService)state!).ProcessPendingActions();
            }, this, preferLocal: false);
        }
    }

    private void ProcessPendingActions()
    {
        try
        {
            while (pendingActions.TryDequeue(out var pendingAction))
            {
                if (disposed)
                {
                    continue;
                }

                var startedAt = Stopwatch.GetTimestamp();
                var outcome = "completed";
                try
                {
                    if (pendingAction.ActivateTargetWindow)
                    {
                        SetForegroundWindowForAction(pendingAction.TargetWindow);
                    }

                    // Shortcut injection is delivered to whichever window owns the foreground
                    // queue. If activation was denied (foreground lock, another app stealing
                    // focus), sending anyway would type into the wrong window or nowhere at all,
                    // so give the target a short chance to become foreground. A minimized UWP
                    // frame or a shell surface cannot be replaced at all, so that is detected
                    // without waiting. When activation is impossible, a single-key action is
                    // posted straight to the target window instead of being dropped.
                    if (pendingAction.Rule.Action is HotkeyAction hotkey &&
                        !EnsureHotkeyTargetForeground(pendingAction.TargetWindow, out var foregroundOutcome))
                    {
                        var reason = HotkeyDeliveryPolicy.Describe(foregroundOutcome);
                        if (ActionExecutor.TryPostHotkeyToTarget(hotkey, pendingAction.TargetWindow))
                        {
                            outcome = "hotkey-posted-to-target";
                            AppLogger.Information(
                                "GestureService",
                                "hotkey-posted-to-target",
                                $"Posted hotkey action '{pendingAction.Rule.ActionName}' for session {pendingAction.SessionId} to target window 0x{pendingAction.TargetWindow.ToInt64():X} ({reason}).");
                            continue;
                        }
                        else
                        {
                            outcome = "hotkey-target-not-foreground";
                            AppLogger.Warning(
                                "GestureService",
                                "hotkey-target-not-foreground",
                                $"Skipped hotkey action '{pendingAction.Rule.ActionName}' for session {pendingAction.SessionId}: target window 0x{pendingAction.TargetWindow.ToInt64():X} did not become foreground ({reason}).");
                            continue;
                        }
                    }

                    actionExecutor.Execute(pendingAction.Rule, pendingAction.TargetWindow);
                }
                catch (Exception exception)
                {
                    outcome = $"failed:{exception.GetType().Name}";
                    AppLogger.Error("GestureService", "background-action-failed", $"Background gesture action failed. Session: {pendingAction.SessionId}; action: {pendingAction.Rule.ActionName}; pattern: {string.Join(",", pendingAction.Pattern)}.", exception);
                    Post(() =>
                    {
                        if (!disposed)
                        {
                            GestureActionFailed?.Invoke(
                                this,
                                new GestureActionFailedEventArgs(
                                    pendingAction.SessionId,
                                    pendingAction.Path,
                                    pendingAction.Pattern,
                                    pendingAction.Rule.ActionName,
                                    exception));
                        }
                    });
                }
                finally
                {
                    GestureStartDiagnostics.ReportActionExecution(
                        pendingAction.SessionId,
                        startedAt,
                        Stopwatch.GetTimestamp(),
                        pendingAction.Rule.ActionName,
                        outcome);
                }
            }
        }
        finally
        {
            Volatile.Write(ref actionWorkerScheduled, 0);
            if (!pendingActions.IsEmpty)
            {
                ScheduleActionWorker();
            }
        }
    }

    private static bool RunsInBackground(GestureRule rule)
    {
        return rule.Action is HotkeyAction or WindowControlAction or ProgramAction;
    }

    /// <summary>
    /// Activates the gesture start window before running the matched action. Shell surfaces (task
    /// view, Alt+Tab switcher, taskbar, start menu, desktop) and non-interactive windows are skipped:
    /// activating them is meaningless and can make the shell dismiss or redraw the surface the user
    /// is currently interacting with.
    /// </summary>
    private static void SetForegroundWindowForAction(IntPtr window)
    {
        if (!WindowControlTargetPolicy.IsWindowControlTarget(window))
        {
            return;
        }

        SetForegroundWindow(window);
    }

    /// <summary>
    /// Makes sure a hotkey action is injected into the intended window. The check only applies to
    /// real application windows: shell surfaces and unresolved targets keep the previous
    /// best-effort behavior. Returns false when the target could not be brought to the foreground
    /// within the short grace period (or cannot be brought forward at all).
    /// </summary>
    internal static bool EnsureHotkeyTargetForeground(IntPtr window, out HotkeyForegroundOutcome outcome)
    {
        if (window == IntPtr.Zero || !WindowControlTargetPolicy.IsWindowControlTarget(window))
        {
            outcome = HotkeyForegroundOutcome.NotApplicable;
            return true;
        }

        if (IsForegroundWindow(window))
        {
            outcome = HotkeyForegroundOutcome.AlreadyForeground;
            return true;
        }

        if (HasUnrecoverableForeground())
        {
            // A minimized foreground window (UWP ApplicationFrameHost frames stay foreground after
            // SW_MINIMIZE) or a shell surface (taskbar, task view, ForegroundStaging) cannot be
            // replaced by a background process. Skip the grace period and let the caller fall back.
            outcome = HotkeyForegroundOutcome.ForegroundUnrecoverable;
            return false;
        }

        SetForegroundWindow(window);
        var deadline = Environment.TickCount64 + HotkeyForegroundWaitMilliseconds;
        while (Environment.TickCount64 < deadline)
        {
            if (IsForegroundWindow(window))
            {
                outcome = HotkeyForegroundOutcome.Activated;
                return true;
            }

            Thread.Sleep(HotkeyForegroundPollMilliseconds);
        }

        outcome = IsForegroundWindow(window)
            ? HotkeyForegroundOutcome.Activated
            : HotkeyForegroundOutcome.ActivationDenied;
        return outcome == HotkeyForegroundOutcome.Activated;
    }

    private static bool HasUnrecoverableForeground()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            // No foreground window means the system allows SetForegroundWindow, keep trying.
            return false;
        }

        return HotkeyDeliveryPolicy.IsForegroundUnrecoverable(
            IsIconic(foreground),
            ShellUiWindowHeuristics.IsShellUiWindow(GetWindowClassName(foreground), GetWindowProcessName(foreground)));
    }

    private static string GetWindowClassName(IntPtr window)
    {
        var buffer = new char[256];
        var length = GetClassName(window, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    private static string GetWindowProcessName(IntPtr window)
    {
        return WindowProcessCache.TryGet(window, includeExecutablePath: false, out var info)
            ? info.ProcessName
            : string.Empty;
    }

    private static bool IsForegroundWindow(IntPtr window)
    {
        var foreground = GetForegroundWindow();
        if (foreground == window)
        {
            return true;
        }

        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        if (GetAncestor(foreground, GetAncestorRoot) == window)
        {
            return true;
        }

        // An owned popup or modal dialog is still served by the target's UI thread, so injected
        // keys reach the same input queue even though the foreground handle differs.
        var foregroundThread = GetWindowThreadProcessId(foreground, out _);
        return foregroundThread != 0 &&
               foregroundThread == GetWindowThreadProcessId(window, out _);
    }

    internal bool HasNewerSession(long sessionId)
    {
        return Volatile.Read(ref nextSessionId) > sessionId;
    }

    private void CompleteSession(long sessionId)
    {
        session.Complete(sessionId);
    }

    private void PublishProgress(long? sourceTimestamp = null)
    {
        if (recordingRequestId is not null)
        {
            RaiseProgress(session.Id, session.Snapshot(), [], true, ToPublicButton(activeMouseButton), sourceTimestamp: sourceTimestamp);
            return;
        }

        var pattern = wheelLockedPattern ?? recognizer.Recognize(session.Points);
        var path = session.Snapshot();
        RaiseProgress(session.Id, path, pattern, true, ToPublicButton(activeMouseButton), sourceTimestamp: sourceTimestamp);

        if (session.HasWheelActivity)
        {
            // A plain direction preview would ignore the wheel modifier; the hint name is owned
            // by HandleWheelNotch, and GestureFeedbackCoordinator moves that hint with the trail.
            return;
        }

        RaisePreviewMatch(session.Id, path, pattern, activeGestureContext.ScopeContext, ToPublicButton(activeMouseButton), activeModifiers);
    }

    private void RaisePreviewMatch(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        GestureScopeContext context,
        GestureMouseButton button,
        GestureModifierButtons modifiers)
    {
        var rule = matcher.Match(pattern, context, button, modifiers);
        if (rule is null)
        {
            ClearPreviewMatch(sessionId);
            return;
        }

        if (!session.TryBeginPreview(sessionId, rule.ActionName))
        {
            return;
        }

        PostPreview(sessionId, path, pattern, rule.ActionName);
    }

    private void PostPreview(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        string actionName)
    {
        Post(() =>
        {
            if (!disposed)
            {
                GesturePreviewMatched?.Invoke(this, new GestureRecognizedEventArgs(sessionId, path, pattern, actionName));
            }
        });
    }

    private void ClearPreviewMatch(long? sessionId = null)
    {
        if (session.PreviewActionName is null)
        {
            return;
        }

        var previewSessionId = session.ClearPreview(sessionId);
        RaisePreviewCleared(previewSessionId);
    }

    private void RaisePreviewCleared(long sessionId)
    {
        Post(() =>
        {
            if (!disposed)
            {
                GesturePreviewCleared?.Invoke(this, new GesturePreviewClearedEventArgs(sessionId));
            }
        });
    }

    private void RaiseProgress(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        bool isCurrentlyTracking,
        GestureMouseButton button,
        bool force = false,
        long? sourceTimestamp = null)
    {
        if (!session.ShouldPublishProgress(pattern, path, force))
        {
            return;
        }

        var progress = new GestureProgressEventArgs(
            sessionId,
            path,
            pattern,
            isCurrentlyTracking,
            button,
            sourceTimestamp,
            session.HasWheelActivity);
        if (isCurrentlyTracking && !force)
        {
            Volatile.Write(ref pendingTrackingProgress, progress);
            if (Interlocked.Exchange(ref trackingProgressPostScheduled, 1) == 0)
            {
                Post(DispatchTrackingProgress);
            }

            return;
        }

        Post(() =>
        {
            if (!disposed)
            {
                GestureProgressChanged?.Invoke(this, progress);
            }
        });
    }

    private void DispatchTrackingProgress()
    {
        var progress = Interlocked.Exchange(ref pendingTrackingProgress, null);
        Volatile.Write(ref trackingProgressPostScheduled, 0);
        if (!disposed && progress is not null)
        {
            GestureProgressChanged?.Invoke(this, progress);
        }

        if (Volatile.Read(ref pendingTrackingProgress) is not null &&
            Interlocked.CompareExchange(ref trackingProgressPostScheduled, 1, 0) == 0)
        {
            Post(DispatchTrackingProgress);
        }
    }

    private void Post(Action action)
    {
        var context = synchronizationContext;
        if (context is null)
        {
            action();
            return;
        }

        context.Post(_ => action(), null);
    }

    private bool CanCaptureNormalGesture(Point location)
    {
        // Runs on the low-level mouse hook thread: never do a window or process query
        // unless the gate snapshot is missing, stale, or belongs to another window.
        var targetWindow = ResolveCaptureWindow(location);
        if (captureGate.TryGetDecision(targetWindow, out var blocked))
        {
            return !blocked;
        }

        return !EvaluateCaptureBlocked(targetWindow);
    }

    private IntPtr ResolveCaptureWindow(Point location)
    {
        return Volatile.Read(ref captureTargetWindowMode) == GestureConfigContract.WindowTargetModes.StartWindow
            ? ResolveStartTargetWindow(location)
            : GetForegroundWindow();
    }

    private bool EvaluateCaptureBlocked(IntPtr window)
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

    private bool IsDisabledInFullscreen()
    {
        return disableGesturesInFullscreen && ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow();
    }

    private static string NormalizeTargetWindowMode(string? mode)
    {
        return mode == GestureConfigContract.WindowTargetModes.CurrentWindow
            ? GestureConfigContract.WindowTargetModes.CurrentWindow
            : GestureConfigContract.WindowTargetModes.StartWindow;
    }

    private GestureExecutionContext CreateGestureContext(Point startLocation)
    {
        var mode = targetWindowMode;
        if (mode == GestureConfigContract.WindowTargetModes.StartWindow)
        {
            var startTarget = ResolveStartTargetWindow(startLocation);
            return new GestureExecutionContext(
                mode,
                startTarget,
                scopeContextProvider.GetContextForWindow(startTarget));
        }

        return new GestureExecutionContext(
            mode,
            IntPtr.Zero,
            scopeContextProvider.GetCurrentContext());
    }

    private bool IsGestureExcluded(GestureExecutionContext context)
    {
        return context.UsesStartWindow
            ? exclusionMatcher.IsGestureExcluded(context.StartWindow)
            : exclusionMatcher.IsGestureExcluded();
    }

    private static IntPtr ResolveStartTargetWindow(Point location)
    {
        var window = WindowFromPoint(location);
        if (window == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var rootWindow = GetAncestor(window, GetAncestorRoot);
        return rootWindow != IntPtr.Zero ? rootWindow : window;
    }

    private static double Distance(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static double PathLength(IReadOnlyList<Point> path)
    {
        var length = 0.0;
        for (var i = 1; i < path.Count; i++)
        {
            length += Distance(path[i - 1], path[i]);
        }

        return length;
    }

    /// <summary>
    /// Left-button edge click entry point. Runs synchronously on the low-level hook thread and
    /// swallows the press only when a matching enabled click binding exists for that edge.
    /// </summary>
    private void TryBeginLeftEdgeClick(MouseHookEventArgs e)
    {
        if (!IsEdgeClickGatingAllowed() ||
            !TryResolveEdgeClickAction(GestureInputButton.Left, e.Location, out var config) ||
            config is null)
        {
            return;
        }

        lock (leftEdgeClickLock)
        {
            if (leftEdgeClickState != LeftEdgeClickState.None)
            {
                return;
            }

            leftEdgeClickState = LeftEdgeClickState.Tracking;
            leftEdgeClickStart = e.Location;
        }

        e.Handled = true;
        if (IsEdgeClickHintAllowed(config.HintEnabled))
        {
            ShowEdgeClickHint(EdgeActionNameFormatter.GetHintName(config), e.Location);
        }
    }

    private bool TryCompleteLeftEdgeClick(MouseHookEventArgs e)
    {
        Point start;
        LeftEdgeClickState state;
        lock (leftEdgeClickLock)
        {
            state = leftEdgeClickState;
            if (state == LeftEdgeClickState.None)
            {
                return false;
            }

            start = leftEdgeClickStart;
            leftEdgeClickState = LeftEdgeClickState.None;
        }

        // The press was swallowed by the hook, so the matching release must stay invisible too.
        e.Handled = true;
        if (state == LeftEdgeClickState.Tracking &&
            IsEdgeClickGatingAllowed() &&
            Distance(start, e.Location) <= EdgeActionRuntimeDefaults.ClickEdgeMaxMove &&
            TryResolveEdgeClickAction(GestureInputButton.Left, start, out var config) &&
            config is not null)
        {
            ExecuteEdgeClick(config);
            CompleteEdgeClickHint(EdgeActionNameFormatter.GetHintName(config), start);
        }
        else
        {
            ClearEdgeClickHint();
        }

        return true;
    }

    /// <summary>
    /// Cancels a pending left edge click when another button or a configuration change arrives.
    /// The release is still swallowed because the target never saw the press.
    /// </summary>
    private void CancelLeftEdgeClick()
    {
        lock (leftEdgeClickLock)
        {
            if (leftEdgeClickState == LeftEdgeClickState.Tracking)
            {
                leftEdgeClickState = LeftEdgeClickState.SwallowRelease;
            }
        }

        ClearEdgeClickHint();
    }

    private void TryShowSessionEdgeClickHint(Point location, ActiveMouseButton button)
    {
        if (button is not (ActiveMouseButton.Right or ActiveMouseButton.Middle) ||
            !IsEdgeClickGatingAllowed())
        {
            return;
        }

        var inputButton = button == ActiveMouseButton.Middle
            ? GestureInputButton.Middle
            : GestureInputButton.Right;
        if (TryResolveEdgeClickAction(inputButton, location, out var config) &&
            config is not null &&
            IsEdgeClickHintAllowed(config.HintEnabled))
        {
            ShowEdgeClickHint(EdgeActionNameFormatter.GetHintName(config), location);
        }
    }

    private bool IsEdgeClickHintAllowed(bool? localHintEnabled)
    {
        // Null means "follow the global switch"; an explicit true/false overrides it.
        return localHintEnabled ?? Volatile.Read(ref edgeClickHintEnabled) != 0;
    }

    private void ShowEdgeClickHint(string actionName, Point location)
    {
        long version;
        lock (edgeClickHintLock)
        {
            edgeClickHintShown = true;
            version = ++edgeClickHintVersion;
        }

        Post(() =>
        {
            if (!disposed && version == Volatile.Read(ref edgeClickHintVersion))
            {
                EdgeClickHintShown?.Invoke(this, new EdgeClickHintEventArgs(actionName, location));
            }
        });
    }

    private void CompleteEdgeClickHint(string actionName, Point location)
    {
        long version;
        lock (edgeClickHintLock)
        {
            if (!edgeClickHintShown)
            {
                return;
            }

            edgeClickHintShown = false;
            version = ++edgeClickHintVersion;
        }

        Post(() =>
        {
            if (!disposed && version == Volatile.Read(ref edgeClickHintVersion))
            {
                EdgeClickHintCompleted?.Invoke(this, new EdgeClickHintEventArgs(actionName, location));
            }
        });
    }

    private void ClearEdgeClickHint()
    {
        long version;
        lock (edgeClickHintLock)
        {
            if (!edgeClickHintShown)
            {
                return;
            }

            edgeClickHintShown = false;
            version = ++edgeClickHintVersion;
        }

        Post(() =>
        {
            if (!disposed && version == Volatile.Read(ref edgeClickHintVersion))
            {
                EdgeClickHintCleared?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    private void ClearLeftEdgeClickHintIfMoved(Point location)
    {
        bool moved;
        lock (leftEdgeClickLock)
        {
            moved = leftEdgeClickState == LeftEdgeClickState.Tracking &&
                    Distance(leftEdgeClickStart, location) > EdgeActionRuntimeDefaults.ClickEdgeMaxMove;
        }

        if (moved)
        {
            ClearEdgeClickHint();
        }
    }

    private EdgeActionConfig? ResolveEdgeClickAtRelease(GestureInputButton button, Point start, Point release)
    {
        if (Distance(start, release) > EdgeActionRuntimeDefaults.ClickEdgeMaxMove)
        {
            return null;
        }

        if (!IsEdgeClickGatingAllowed())
        {
            return null;
        }

        return TryResolveEdgeClickAction(button, start, out var config) ? config : null;
    }

    private bool IsEdgeClickGatingAllowed()
    {
        if (disposed || capturePaused || captureRecording || IsEdgeClickSuppressed())
        {
            return false;
        }

        // Edge clicks honour the edge-action exclusion switch, not the gesture one: an
        // application may disable gestures while keeping edge actions enabled.
        if (Volatile.Read(ref captureEdgeExclusionMatcher).IsEdgeActionExcluded())
        {
            return false;
        }

        return !(Volatile.Read(ref captureDisableEdgeActionsInFullscreen) &&
                 ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow());
    }

    private bool IsEdgeClickSuppressed()
    {
        var until = Volatile.Read(ref edgeClickSuppressUntilTimestamp);
        return until != 0 && Stopwatch.GetTimestamp() < until;
    }

    private bool TryResolveEdgeClickAction(GestureInputButton button, Point location, out EdgeActionConfig? config)
    {
        config = null;
        var actions = Volatile.Read(ref edgeClickActions);
        if (actions.Count == 0)
        {
            return false;
        }

        var edge = EdgeHitTester.GetClickEdge(location, Volatile.Read(ref edgeClickThickness));
        if (edge == EdgeLocation.None)
        {
            return false;
        }

        var locationName = EdgeActionLocationMapper.ToConfigLocation(edge);
        var buttonName = ToConfigMouseButton(button);
        foreach (var action in actions)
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

    private void ExecuteEdgeClick(EdgeActionConfig config)
    {
        Post(() =>
        {
            if (!disposed)
            {
                ExecuteEdgeClickCore(config);
            }
        });
    }

    private void ExecuteEdgeClickCore(EdgeActionConfig config)
    {
        var action = GestureConfigMapper.ToAction(config.Action);
        if (action is null)
        {
            return;
        }

        var actionName = EdgeActionNameFormatter.GetDisplayName(config);
        try
        {
            actionExecutor.Execute(
                new GestureRule([], GestureConfigContract.Scopes.Global, actionName, action),
                IntPtr.Zero,
                useCurrentWindowWhenTargetMissing: true);
        }
        catch (Exception exception)
        {
            AppLogger.Error(
                "GestureService",
                "edge-click-action-failed",
                $"Edge click action failed: {actionName}.",
                exception);
            Post(() =>
            {
                if (!disposed)
                {
                    EdgeActionFailed?.Invoke(this, new EdgeActionFailedEventArgs(actionName, exception));
                }
            });
        }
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

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, char[] lpClassName, int nMaxCount);

    private const uint GetAncestorRoot = 2;
}

public sealed class EdgeClickHintEventArgs : EventArgs
{
    public EdgeClickHintEventArgs(string actionName, Point location)
    {
        ActionName = actionName;
        Location = location;
    }

    public string ActionName { get; }

    public Point Location { get; }
}
