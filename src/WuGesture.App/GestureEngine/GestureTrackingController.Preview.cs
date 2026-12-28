using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed partial class GestureTrackingController
{
    private void PublishProgress(long? sourceTimestamp = null)
    {
        if (recordingRequestId is not null)
        {
            feedback.PublishProgress(session.Id, session.Snapshot(), [], true, ToPublicButton(activeMouseButton), sourceTimestamp: sourceTimestamp);
            return;
        }

        var pattern = wheelGesture.ResolveOrRecognize(recognizer.Recognize(session.Points));
        var path = session.Snapshot();
        feedback.PublishProgress(session.Id, path, pattern, true, ToPublicButton(activeMouseButton), sourceTimestamp: sourceTimestamp);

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
        // Until the session passes the minimum gesture distance it is still a click candidate,
        // so only the direction arrows may show; rule previews are revealed after committing.
        var rule = session.MaxDistanceFromStart() >= minimumGestureDistance
            ? matcher.Match(pattern, context, button, modifiers)
            : null;
        if (rule is null)
        {
            if (pattern.Count == 0)
            {
                feedback.ClearPreview(sessionId);
                return;
            }

            if (!session.TryBeginDirectionPreview(sessionId, pattern))
            {
                return;
            }

            feedback.PostDirectionPreview(sessionId, path, pattern);
            return;
        }

        if (!session.TryBeginPreview(sessionId, rule.ActionName, pattern))
        {
            return;
        }

        feedback.PostPreview(sessionId, path, pattern, rule.ActionName);
    }
}
