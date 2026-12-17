using System.Diagnostics;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class GestureFeedbackCoordinator : IDisposable
{
    private readonly Control uiControl;
    private readonly GestureService gestureService;
    private readonly EdgeActionService edgeActionService;
    private readonly Func<GestureUiSettings?> getUiSettings;
    private readonly Func<MouseTrailForm> ensureMouseTrailForm;
    private readonly Func<MouseTrailForm?> getMouseTrailForm;
    private readonly Action<string> postWebMessage;
    private readonly Func<bool> canUseUi;
    private long latestSessionId;
    private long latestFirstTrailFrameSessionId;
    private string? currentPreviewHintName;
    private string? activeScrollHintName;
    private Point activeScrollHintAnchor;
    private bool scrollHintActive;
    private bool disposed;

    public GestureFeedbackCoordinator(
        Control uiControl,
        GestureService gestureService,
        EdgeActionService edgeActionService,
        Func<GestureUiSettings?> getUiSettings,
        Func<MouseTrailForm> ensureMouseTrailForm,
        Func<MouseTrailForm?> getMouseTrailForm,
        Action<string> postWebMessage,
        Func<bool> canUseUi)
    {
        this.uiControl = uiControl;
        this.gestureService = gestureService;
        this.edgeActionService = edgeActionService;
        this.getUiSettings = getUiSettings;
        this.ensureMouseTrailForm = ensureMouseTrailForm;
        this.getMouseTrailForm = getMouseTrailForm;
        this.postWebMessage = postWebMessage;
        this.canUseUi = canUseUi;

        gestureService.GesturePreviewMatched += OnPreviewMatched;
        gestureService.GesturePreviewCleared += OnPreviewCleared;
        gestureService.GestureRecognized += OnRecognized;
        gestureService.GestureRecordingCompleted += OnRecordingCompleted;
        gestureService.GestureActionFailed += OnActionFailed;
        gestureService.GestureProgressChanged += OnProgressChanged;
        gestureService.EdgeClickHintShown += OnEdgeClickHintShown;
        gestureService.EdgeClickHintCompleted += OnEdgeClickHintCompleted;
        gestureService.EdgeClickHintCleared += OnEdgeClickHintCleared;
        edgeActionService.EdgeScrollHintRequested += OnEdgeScrollHintRequested;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        gestureService.GesturePreviewMatched -= OnPreviewMatched;
        gestureService.GesturePreviewCleared -= OnPreviewCleared;
        gestureService.GestureRecognized -= OnRecognized;
        gestureService.GestureRecordingCompleted -= OnRecordingCompleted;
        gestureService.GestureActionFailed -= OnActionFailed;
        gestureService.GestureProgressChanged -= OnProgressChanged;
        gestureService.EdgeClickHintShown -= OnEdgeClickHintShown;
        gestureService.EdgeClickHintCompleted -= OnEdgeClickHintCompleted;
        gestureService.EdgeClickHintCleared -= OnEdgeClickHintCleared;
        edgeActionService.EdgeScrollHintRequested -= OnEdgeScrollHintRequested;
    }

    private void OnPreviewMatched(object? sender, GestureRecognizedEventArgs e)
    {
        RunOnUi(() =>
        {
            if (!AcceptVisualSession(e.SessionId))
            {
                return;
            }

            var settings = getUiSettings();
            if (e.IsUnmatchedDirectionPreview)
            {
                // 未匹配到任何规则：提示弹窗只显示方向箭头，轨迹保持非激活色不高亮。
                currentPreviewHintName = null;
                scrollHintActive = false;
                if (IsEnabled(settings?.MouseTrail.Enabled))
                {
                    getMouseTrailForm()?.SetHighlighted(false);
                }

                if (IsEnabled(settings?.GestureHint.Enabled))
                {
                    var symbols = OverlayMetrics.ToDirectionSymbols(e.Pattern);
                    if (e.Path.Count > 0 && !string.IsNullOrEmpty(symbols))
                    {
                        ensureMouseTrailForm().ShowDirectionGestureHint(symbols, e.Path[^1]);
                    }
                    else
                    {
                        getMouseTrailForm()?.ClearGestureHint();
                    }
                }

                return;
            }

            currentPreviewHintName = e.ActionName;
            scrollHintActive = false;
            if (IsEnabled(settings?.MouseTrail.Enabled))
            {
                getMouseTrailForm()?.SetHighlighted(true);
            }

            if (IsEnabled(settings?.GestureHint.Enabled))
            {
                ensureMouseTrailForm().ShowGestureHint(e.ActionName, e.Path[^1], autoHide: false, OverlayMetrics.ToDirectionSymbols(e.Pattern));
            }
        });
    }

    private void OnPreviewCleared(object? sender, GesturePreviewClearedEventArgs e)
    {
        RunOnUi(() =>
        {
            if (!AcceptVisualSession(e.SessionId))
            {
                return;
            }

            currentPreviewHintName = null;
            scrollHintActive = false;
            var settings = getUiSettings();
            if (IsEnabled(settings?.MouseTrail.Enabled))
            {
                getMouseTrailForm()?.SetHighlighted(false);
            }

            if (IsEnabled(settings?.GestureHint.Enabled))
            {
                getMouseTrailForm()?.ClearGestureHint();
            }
        });
    }

    private void OnRecognized(object? sender, GestureRecognizedEventArgs e)
    {
        RunOnUi(() =>
        {
            if (!AcceptVisualSession(e.SessionId))
            {
                return;
            }

            scrollHintActive = false;
            if (IsEnabled(getUiSettings()?.GestureHint.Enabled))
            {
                var timing = ensureMouseTrailForm().CompletePathWithHint(e.ActionName, e.Path[^1], OverlayMetrics.ToDirectionSymbols(e.Pattern));
                GestureStartDiagnostics.ReportFinalOverlay(e.SessionId, timing);
                return;
            }

            getMouseTrailForm()?.EndPath();
        });
    }

    private void OnRecordingCompleted(object? sender, GestureRecordingCompletedEventArgs e)
    {
        RunOnUi(() =>
        {
            if (!AcceptVisualSession(e.SessionId))
            {
                return;
            }

            getMouseTrailForm()?.HideTrail();
            postWebMessage(WebViewOutboundPayloadFactory.GestureRecorded(
                e.RequestId,
                e.Button.ToString().ToLowerInvariant(),
                e.Modifiers.ToConfigNames(),
                e.Pattern.Select(x => x.ToString()).ToArray()));
        });
    }

    private void OnActionFailed(object? sender, GestureActionFailedEventArgs e)
    {
        RunOnUi(() =>
        {
            postWebMessage(WebViewOutboundPayloadFactory.GestureActionFailed(
                e.Pattern.Select(x => x.ToString()).ToArray(),
                e.ActionName,
                e.Exception.Message));
        });
    }

    private void OnProgressChanged(object? sender, GestureProgressEventArgs e)
    {
        RunOnUi(() =>
        {
            var callbackStartedAt = Stopwatch.GetTimestamp();
            if (!AcceptVisualSession(e.SessionId))
            {
                return;
            }

            var settings = getUiSettings();
            var isTrailEnabled = IsEnabled(settings?.MouseTrail.Enabled);
            var isHintEnabled = IsEnabled(settings?.GestureHint.Enabled);
            if (scrollHintActive)
            {
                // A real gesture just started; the scroll feedback must not linger under it.
                scrollHintActive = false;
                getMouseTrailForm()?.ClearGestureHint();
            }

            if (!isTrailEnabled && !isHintEnabled)
            {
                getMouseTrailForm()?.HideTrail();
                return;
            }

            if (!e.IsTracking || e.Path.Count < 2)
            {
                getMouseTrailForm()?.EndPath();
                return;
            }

            if (isTrailEnabled)
            {
                var timing = ensureMouseTrailForm().ShowPath(e.Path, e.Button);
                if (e.SourceTimestamp is { } moveReceivedAt &&
                    timing.IsPresented &&
                    latestFirstTrailFrameSessionId != e.SessionId)
                {
                    latestFirstTrailFrameSessionId = e.SessionId;
                    GestureStartDiagnostics.ReportFirstTrailFrame(
                        e.SessionId,
                        moveReceivedAt,
                        callbackStartedAt,
                        timing);
                }
            }

            // While a wheel modifier is active the hint is already on screen and must not be
            // re-selected from the plain direction; just follow the latest path end so the
            // bubble stays attached to the trail while the user keeps moving and scrolling.
            if (e.HasWheelModifier && isHintEnabled && currentPreviewHintName is { } hintName)
            {
                ensureMouseTrailForm().ShowGestureHint(hintName, e.Path[^1], autoHide: false, OverlayMetrics.ToDirectionSymbols(e.Pattern));
            }
        });
    }

    private void OnEdgeClickHintShown(object? sender, EdgeClickHintEventArgs e)
    {
        RunOnUi(() =>
        {
            scrollHintActive = false;
            if (!IsEnabled(getUiSettings()?.GestureHint.Enabled))
            {
                return;
            }

            ensureMouseTrailForm().ShowGestureHint(e.ActionName, e.Location, autoHide: false);
        });
    }

    private void OnEdgeClickHintCompleted(object? sender, EdgeClickHintEventArgs e)
    {
        RunOnUi(() =>
        {
            scrollHintActive = false;
            if (!IsEnabled(getUiSettings()?.GestureHint.Enabled))
            {
                return;
            }

            ensureMouseTrailForm().ShowGestureHint(e.ActionName, e.Location, autoHide: true);
        });
    }

    private void OnEdgeClickHintCleared(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            scrollHintActive = false;
            getMouseTrailForm()?.ClearGestureHint();
        });
    }

    private void OnEdgeScrollHintRequested(object? sender, EdgeScrollHintEventArgs e)
    {
        RunOnUi(() =>
        {
            var settings = getUiSettings();
            if (!IsEnabled(settings?.GestureHint.Enabled) || !IsEdgeScrollHintAllowed(settings, e))
            {
                scrollHintActive = false;
                return;
            }

            // The bubble only needs a timer reset while the same action keeps firing; a full
            // redraw is reserved for a name/anchor change or when the previous hint is fading.
            if (scrollHintActive &&
                string.Equals(activeScrollHintName, e.ActionName, StringComparison.Ordinal) &&
                activeScrollHintAnchor == e.Location &&
                getMouseTrailForm() is { } currentForm &&
                currentForm.TryExtendGestureHint())
            {
                return;
            }

            activeScrollHintName = e.ActionName;
            activeScrollHintAnchor = e.Location;
            scrollHintActive = true;
            ensureMouseTrailForm().ShowGestureHint(e.ActionName, e.Location, autoHide: true);
        });
    }

    private static bool IsEdgeScrollHintAllowed(GestureUiSettings? settings, EdgeScrollHintEventArgs e)
    {
        if (e.HintEnabled == false)
        {
            return false;
        }

        if (e.HintEnabled is null && !(settings?.AppBehavior.EdgeScrollHintEnabled ?? true))
        {
            return false;
        }

        // Volume/brightness already draw a level OSD; a second bubble would overlap it.
        var actionType = (e.ActionType ?? "").Trim().ToLowerInvariant();
        return !(IsEnabled(settings?.LevelOsd.Enabled) &&
                 actionType is GestureConfigContract.ActionTypes.Volume or GestureConfigContract.ActionTypes.Brightness);
    }

    private void RunOnUi(Action action)
    {
        if (disposed || !canUseUi())
        {
            return;
        }

        if (uiControl.InvokeRequired)
        {
            uiControl.BeginInvoke(() =>
            {
                if (!disposed && canUseUi())
                {
                    action();
                }
            });
            return;
        }

        action();
    }

    private bool AcceptSession(long sessionId)
    {
        if (sessionId < latestSessionId)
        {
            return false;
        }

        latestSessionId = sessionId;
        return true;
    }

    private bool AcceptVisualSession(long sessionId)
    {
        return !gestureService.HasNewerSession(sessionId) && AcceptSession(sessionId);
    }

    private static bool IsEnabled(bool? enabled) => enabled ?? true;
}
