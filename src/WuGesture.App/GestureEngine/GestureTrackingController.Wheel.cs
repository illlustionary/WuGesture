using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed partial class GestureTrackingController
{
    public void ProcessWheel(int delta)
    {
        if (isDisposed() || !session.IsTracking || recordingRequestId is not null ||
            activeMouseButton == ActiveMouseButton.None || delta == 0)
        {
            return;
        }

        if (sessionPolicy.IsDisabledInFullscreen())
        {
            CancelTracking();
            return;
        }

        if (wheelGesture.Accumulate(delta) is not { } burst)
        {
            return;
        }

        for (var index = 0; index < burst.Count && session.IsTracking; index++)
        {
            HandleWheelNotch(burst.Direction);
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
        edgeClickController.ClearHint();

        // Any consumed notch suppresses the "tiny movement = replay a normal click" fallback,
        // even when no wheel-modifier rule matches.
        session.MarkWheelActivity();

        // Freeze the direction path once a wheel modifier has identified a rule: continued
        // movement while scrolling must not turn the gesture into a different action.
        var pattern = wheelGesture.ResolveOrRecognize(recognizer.Recognize(session.Points));
        var rule = matcher.MatchWheel(direction, pattern, gestureContext.ScopeContext, button, activeModifiers);
        if (rule is null)
        {
            wheelGesture.ReleaseRule = null;
            feedback.ClearPreview(sessionId);
            return;
        }

        wheelGesture.Lock(pattern);

        // The preview owns the visible hint while a wheel modifier is active; it follows the
        // current wheel direction and stays on screen for the rest of the session.
        ShowWheelPreview(sessionId, pattern, rule);

        if (rule.ExecuteOnWheel)
        {
            // Continuous mode: every notch executes immediately and releasing the button does
            // not execute again. Like WGestures, executing a wheel action must not end the
            // visual session, so the trail and hint stay visible while the user keeps scrolling.
            wheelGesture.ReleaseRule = null;
            ExecuteWheelAction(sessionId, session.Snapshot(), pattern, rule, gestureContext, direction, raiseRecognized: false);
            return;
        }

        // One-shot mode: the wheel only selects the rule. The latest modifier wins and the
        // action executes once when the gesture button is released.
        wheelGesture.ReleaseRule = rule;
    }

    private void ShowWheelPreview(
        long sessionId,
        IReadOnlyList<GestureDirection> pattern,
        GestureRule rule)
    {
        if (!session.TryBeginPreview(sessionId, rule.ActionName, pattern))
        {
            return;
        }

        feedback.PostPreview(sessionId, session.Snapshot(), pattern, rule.ActionName);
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
        post(() =>
        {
            if (isDisposed())
            {
                return;
            }

            try
            {
                if (raiseRecognized)
                {
                    Recognized?.Invoke(this, new GestureRecognizedEventArgs(sessionId, path, pattern, rule.ActionName));
                }

                actionDispatcher.Dispatch(
                    rule,
                    gestureContext.UsesStartWindow,
                    gestureContext.StartWindow,
                    sessionId,
                    path,
                    pattern);
            }
            catch (Exception exception)
            {
                AppLogger.Error(
                    "GestureService",
                    "wheel-action-failed",
                    $"Wheel gesture action failed. Session: {sessionId}; action: {rule.ActionName}; direction: {direction}.",
                    exception);
                ActionFailed?.Invoke(
                    this,
                    new GestureActionFailedEventArgs(sessionId, path, pattern, rule.ActionName, exception));
            }
        });
    }
}
