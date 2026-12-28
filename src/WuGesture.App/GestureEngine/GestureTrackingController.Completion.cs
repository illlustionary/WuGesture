using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed partial class GestureTrackingController
{
    private readonly record struct CompletionSnapshot(
        long StartedAt,
        long SessionId,
        string? RecordingId,
        GestureExecutionContext GestureContext,
        GestureModifierButtons Modifiers,
        bool HasWheelActivity,
        IReadOnlyList<GestureDirection> WheelPattern,
        GestureRule? WheelRuleToRun,
        ActiveMouseButton Button,
        GestureMouseButton PublicButton,
        IReadOnlyList<Point> Path,
        Point ReleaseLocation);

    private void FinishTracking(Point location, ActiveMouseButton button)
    {
        var completion = BeginCompletion(location, button);
        if (completion.RecordingId is not null)
        {
            CompleteRecording(completion);
            return;
        }

        if (completion.HasWheelActivity)
        {
            CompleteWheelGesture(completion);
            return;
        }

        CompleteStandardGesture(completion);
    }

    private CompletionSnapshot BeginCompletion(Point location, ActiveMouseButton button)
    {
        var completionStartedAt = Stopwatch.GetTimestamp();
        var sessionId = session.Id;
        var recordingId = recordingRequestId;
        var gestureContext = activeGestureContext;
        var modifiers = activeModifiers;
        var hasWheelActivity = session.HasWheelActivity;
        var wheelPattern = hasWheelActivity
            ? wheelGesture.ResolveOrRecognize(recognizer.Recognize(session.Points))
            : [];
        var wheelRuleToRun = hasWheelActivity ? wheelGesture.ReleaseRule : null;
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

        wheelGesture.Reset();
        session.Append(location);
        var path = session.Snapshot();
        return new CompletionSnapshot(
            completionStartedAt,
            sessionId,
            recordingId,
            gestureContext,
            modifiers,
            hasWheelActivity,
            wheelPattern,
            wheelRuleToRun,
            button,
            ToPublicButton(button),
            path,
            location);
    }

    private void CompleteRecording(CompletionSnapshot completion)
    {
        var recordingPattern = recognizer.Recognize(session.Points);
        feedback.PublishProgress(
            completion.SessionId,
            completion.Path,
            recordingPattern,
            false,
            completion.PublicButton,
            force: true);
        feedback.ClearPreview(completion.SessionId);
        CompleteSession(completion.SessionId);
        post(() =>
        {
            if (isDisposed())
            {
                return;
            }

            RecordingCompleted?.Invoke(
                this,
                new GestureRecordingCompletedEventArgs(
                    completion.SessionId,
                    completion.RecordingId!,
                    completion.Path,
                    recordingPattern,
                    completion.PublicButton,
                    completion.Modifiers));
        });
    }

    private void CompleteWheelGesture(CompletionSnapshot completion)
    {
        feedback.PublishProgress(
            completion.SessionId,
            completion.Path,
            completion.WheelPattern,
            false,
            completion.PublicButton,
            force: true);
        CompleteSession(completion.SessionId);
        if (completion.WheelRuleToRun is { } wheelRule)
        {
            // One-shot wheel rules execute after the gesture button is released. Continuous
            // rules already ran on each notch and are not executed again here.
            ExecuteWheelAction(
                completion.SessionId,
                completion.Path,
                completion.WheelPattern,
                wheelRule,
                completion.GestureContext,
                wheelRule.WheelModifier ?? GestureWheelDirection.Up,
                raiseRecognized: true);
        }
    }

    private void CompleteStandardGesture(CompletionSnapshot completion)
    {
        var isCommitted = session.MaxDistanceFromStart() >= minimumGestureDistance;
        var recognizedPattern = recognizer.Recognize(session.Points);
        var (pattern, rule) = MatchReleaseRule(completion, recognizedPattern, isCommitted);
        if (rule is null)
        {
            CompleteWithoutRule(completion, isCommitted, pattern);
            return;
        }

        CompleteMatchedGesture(completion, pattern, rule);
    }

    private (IReadOnlyList<GestureDirection> Pattern, GestureRule? Rule) MatchReleaseRule(
        CompletionSnapshot completion,
        IReadOnlyList<GestureDirection> recognizedPattern,
        bool isCommitted)
    {
        var pattern = recognizedPattern;
        var rule = isCommitted
            ? matcher.Match(pattern, completion.GestureContext.ScopeContext, completion.PublicButton, completion.Modifiers)
            : null;
        if (rule is null && isCommitted && session.IsRulePreviewActive(completion.SessionId))
        {
            // The preview already showed a matched rule (colored trail + rule name). Appending
            // the release point above can add a direction or change the last one, so re-match
            // the direction sequence that was actually visible as the rule preview using the
            // release-time button/modifiers/scope context. An unmatched-direction preview or a
            // cleared preview has no rule pattern and never takes this fallback.
            var previewPattern = session.PreviewRulePattern;
            var previewRule = matcher.Match(previewPattern, completion.GestureContext.ScopeContext, completion.PublicButton, completion.Modifiers);
            if (previewRule is not null)
            {
                rule = previewRule;
                pattern = previewPattern;
            }
        }

        return (pattern, rule);
    }

    private void CompleteWithoutRule(
        CompletionSnapshot completion,
        bool isCommitted,
        IReadOnlyList<GestureDirection> pattern)
    {
        if (session.Points.Count < 2 || !isCommitted)
        {
            feedback.PublishProgress(
                completion.SessionId,
                completion.Path,
                [],
                false,
                completion.PublicButton,
                force: true);
            var startLocation = completion.Path.Count > 0 ? completion.Path[0] : completion.ReleaseLocation;
            CompleteSession(completion.SessionId);

            if (completion.Button is ActiveMouseButton.Right or ActiveMouseButton.Middle)
            {
                var inputButton = ToInputButton(completion.Button);
                var edgeClick = edgeClickController.ResolveAtRelease(inputButton, startLocation, completion.ReleaseLocation);
                if (edgeClick is not null)
                {
                    edgeClickController.CompleteHint(edgeClick, startLocation);
                }
                else
                {
                    edgeClickController.ClearHint();
                }

                post(() =>
                {
                    if (isDisposed())
                    {
                        return;
                    }

                    if (edgeClick is not null)
                    {
                        edgeClickController.ExecuteCore(edgeClick);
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

        feedback.PublishProgress(
            completion.SessionId,
            completion.Path,
            pattern,
            false,
            completion.PublicButton,
            force: true);
        CompleteSession(completion.SessionId);
    }

    private void CompleteMatchedGesture(
        CompletionSnapshot completion,
        IReadOnlyList<GestureDirection> pattern,
        GestureRule rule)
    {
        var postedAt = Stopwatch.GetTimestamp();
        CompleteSession(completion.SessionId);
        post(() =>
        {
            var callbackStartedAt = Stopwatch.GetTimestamp();
            var feedbackCompletedAt = callbackStartedAt;
            var targetCheckedAt = feedbackCompletedAt;
            var foregroundActivatedAt = targetCheckedAt;
            var outcome = "completed";
            if (isDisposed())
            {
                return;
            }

            try
            {
                Recognized?.Invoke(
                    this,
                    new GestureRecognizedEventArgs(completion.SessionId, completion.Path, pattern, rule.ActionName));
                feedbackCompletedAt = Stopwatch.GetTimestamp();
                var dispatch = actionDispatcher.Dispatch(
                    rule,
                    completion.GestureContext.UsesStartWindow,
                    completion.GestureContext.StartWindow,
                    completion.SessionId,
                    completion.Path,
                    pattern);
                targetCheckedAt = dispatch.TargetCheckedAt;
                foregroundActivatedAt = dispatch.ForegroundActivatedAt;
                outcome = dispatch.DescribeOutcome();
            }
            catch (Exception exception)
            {
                outcome = $"failed:{exception.GetType().Name}";
                AppLogger.Error(
                    "GestureService",
                    "action-failed",
                    $"Gesture action failed. Session: {completion.SessionId}; action: {rule.ActionName}; pattern: {string.Join(",", pattern)}.",
                    exception);
                ActionFailed?.Invoke(
                    this,
                    new GestureActionFailedEventArgs(
                        completion.SessionId,
                        completion.Path,
                        pattern,
                        rule.ActionName,
                        exception));
            }
            finally
            {
                GestureStartDiagnostics.ReportMatchedCompletion(
                    completion.StartedAt,
                    postedAt,
                    callbackStartedAt,
                    feedbackCompletedAt,
                    targetCheckedAt,
                    foregroundActivatedAt,
                    Stopwatch.GetTimestamp(),
                    completion.PublicButton,
                    rule.ActionName,
                    outcome);
            }
        });
    }
}
