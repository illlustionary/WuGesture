using System.Drawing;

namespace WuGesture.App.GestureEngine;

public sealed class GestureService : IDisposable
{
    private readonly MouseHook mouseHook = new();
    private readonly ActionExecutor actionExecutor = new();
    private readonly EdgeClickController edgeClickController;
    private readonly GestureTrackingController tracking;
    private readonly GestureCapturePolicy capturePolicy = new();
    private readonly GestureParserWorker parserWorker = new();
    private readonly GestureInputCapture inputCapture;
    private SynchronizationContext? synchronizationContext;
    private volatile bool capturePaused;
    private volatile bool captureRecording;
    private bool started;
    private volatile bool disposed;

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
        edgeClickController = new EdgeClickController(
            actionExecutor,
            Post,
            () => disposed,
            () => capturePaused || captureRecording);
        edgeClickController.HintShown += (_, args) => EdgeClickHintShown?.Invoke(this, args);
        edgeClickController.HintCompleted += (_, args) => EdgeClickHintCompleted?.Invoke(this, args);
        edgeClickController.HintCleared += (_, _) => EdgeClickHintCleared?.Invoke(this, EventArgs.Empty);
        edgeClickController.ActionFailed += (_, args) => EdgeActionFailed?.Invoke(this, args);
        inputCapture = new GestureInputCapture(capturePolicy.CanCapture);
        inputCapture.GestureStarted += OnGestureStarted;
        inputCapture.GestureMoved += OnGestureMoved;
        inputCapture.GestureEnded += OnGestureEnded;
        inputCapture.GestureModifiersChanged += OnGestureModifiersChanged;
        tracking = new GestureTrackingController(
            matcher,
            scopeContextProvider,
            actionExecutor,
            edgeClickController,
            inputCapture,
            Post,
            () => disposed,
            GestureDpiScale.GetForPoint);
        tracking.Recognized += (_, args) => GestureRecognized?.Invoke(this, args);
        tracking.RecordingCompleted += (_, args) => GestureRecordingCompleted?.Invoke(this, args);
        tracking.PreviewMatched += (_, args) => GesturePreviewMatched?.Invoke(this, args);
        tracking.PreviewCleared += (_, args) => GesturePreviewCleared?.Invoke(this, args);
        tracking.ProgressChanged += (_, args) => GestureProgressChanged?.Invoke(this, args);
        tracking.ActionFailed += (_, args) => GestureActionFailed?.Invoke(this, args);
    }

    public void UpdateMatcher(GestureMatcher newMatcher)
    {
        // Keep the parser-side matcher in step with configuration reloads.
        EnqueueParserAction(service => service.tracking.UpdateMatcher(newMatcher));
    }

    public void ApplyGestureSensitivity(GestureSensitivityUiSettings settings)
    {
        var percent = settings.Percent;
        EnqueueParserAction(service => service.tracking.ApplySensitivity(percent));
    }

    public void UpdateExcludedApplications(IEnumerable<ExcludedApplicationConfig>? applications)
    {
        var snapshot = (applications ?? []).ToArray();
        capturePolicy.UpdateExcludedApplications(snapshot);
        edgeClickController.UpdateExcludedApplications(snapshot);
        EnqueueParserAction(service => service.tracking.ApplyExcludedApplications(snapshot));
    }

    /// <summary>
    /// Publishes the edge-click bindings and hot-zone width. Only the click trigger type is kept:
    /// corners, friction edges and edge scrolling stay on <see cref="EdgeActionService"/>.
    /// </summary>
    public void UpdateEdgeClickActions(IEnumerable<EdgeActionConfig>? actions)
    {
        edgeClickController.UpdateActions(actions);
    }

    public void UpdateEdgeClickThickness(int thickness)
    {
        edgeClickController.UpdateThickness(thickness);
    }

    public void UpdateEdgeClickHintEnabled(bool enabled)
    {
        edgeClickController.UpdateHintEnabled(enabled);
    }

    public void UpdateEdgeFullscreenBehavior(bool disableEdgeActions)
    {
        edgeClickController.UpdateFullscreenBehavior(disableEdgeActions);
    }

    /// <summary>
    /// Ignores edge clicks for a short while after a power resume or display change, matching the
    /// edge polling service: the first cursor samples settle on (0, 0), which is a corner/edge.
    /// </summary>
    public void SuppressEdgeClicksFor(TimeSpan duration)
    {
        edgeClickController.SuppressFor(duration);
    }

    public void UpdateFullscreenBehavior(bool disableGestures)
    {
        capturePolicy.UpdateFullscreenBehavior(disableGestures);
        EnqueueParserAction(service => service.tracking.ApplyFullscreenBehavior(disableGestures));
    }

    public void UpdateDesktopBehavior(bool disableGestures)
    {
        capturePolicy.UpdateDesktopBehavior(disableGestures);
        EnqueueParserAction(service => service.tracking.ApplyDesktopBehavior(disableGestures));
    }

    public void UpdateTargetWindowMode(string? mode)
    {
        var normalizedMode = NormalizeTargetWindowMode(mode);
        capturePolicy.UpdateTargetWindowMode(normalizedMode);
        EnqueueParserAction(service => service.tracking.UpdateTargetWindowMode(normalizedMode));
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
            edgeClickController.Cancel();
        }

        if (!paused)
        {
            StopRecording();
        }

        EnqueueParserAction(service => service.tracking.SetPaused(paused));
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
        edgeClickController.Cancel();
        EnqueueParserAction(service => service.tracking.BeginRecording(trimmed));
    }

    public void StopRecording()
    {
        inputCapture.SetRecordingRequest(null);
        captureRecording = false;
        EnqueueParserAction(service => service.tracking.EndRecording());
    }

    public void Start()
    {
        if (disposed || started)
        {
            return;
        }

        synchronizationContext = SynchronizationContext.Current;
        parserWorker.Start();
        capturePolicy.Start();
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
            capturePolicy.Stop();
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
        capturePolicy.Stop();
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
            edgeClickController.TryBegin(e);
        }
    }

    private void OnRightButtonDown(object? sender, MouseHookEventArgs e)
    {
        edgeClickController.Cancel();
        inputCapture.HandleButtonDown(e, GestureInputButton.Right);
    }

    private void OnMiddleButtonDown(object? sender, MouseHookEventArgs e)
    {
        edgeClickController.Cancel();
        inputCapture.HandleButtonDown(e, GestureInputButton.Middle);
    }

    private void OnMouseMove(object? sender, MouseHookEventArgs e)
    {
        edgeClickController.ClearHintIfMoved(e.Location);
        inputCapture.HandleMove(e);
    }

    private void OnLeftButtonUp(object? sender, MouseHookEventArgs e)
    {
        if (edgeClickController.TryComplete(e))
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
            // A wheel notch modifies the gesture path accumulated so far, so it must be parsed
            // after the pending latest move; otherwise it could resolve an empty/stale direction
            // and lock the wrong wheel rule.
            parserWorker.EnqueueAfterLatestMove(() => tracking.ProcessWheel(delta));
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
        var start = new GestureStartInput(location, button, modifiers, timestamp, recordingId);
        // Flush any move still pending from a previous session first: otherwise that stale move
        // would be parsed after this start and corrupt the new session's direction path.
        parserWorker.EnqueueAfterLatestMove(() => tracking.StartTracking(start));
    }

    private void OnGestureMoved(Point location, GestureModifierButtons modifiers, long timestamp)
    {
        parserWorker.EnqueueLatestMove(() => tracking.ProcessMove(location, modifiers, timestamp));
    }

    private void OnGestureEnded(Point location, GestureInputButton button, GestureModifierButtons modifiers)
    {
        parserWorker.EnqueueAfterLatestMove(() => tracking.ProcessEnd(location, button, modifiers));
    }

    private void OnGestureModifiersChanged(GestureModifierButtons modifiers)
    {
        // Modifiers re-resolve the preview from the current path, so they must observe the
        // pending latest move instead of racing ahead of it.
        parserWorker.EnqueueAfterLatestMove(() => tracking.ProcessModifiersChanged(modifiers));
    }

    private void EnqueueParserAction(Action<GestureService> action)
    {
        if (!disposed)
        {
            parserWorker.Enqueue(() => action(this));
        }
    }

    internal bool HasNewerSession(long sessionId)
    {
        return tracking.HasNewerSession(sessionId);
    }

    private void Post(Action action)
    {
        UiThreadDispatcher.Post(synchronizationContext, action);
    }

    private static string NormalizeTargetWindowMode(string? mode)
    {
        return mode == GestureConfigContract.WindowTargetModes.CurrentWindow
            ? GestureConfigContract.WindowTargetModes.CurrentWindow
            : GestureConfigContract.WindowTargetModes.StartWindow;
    }
}
