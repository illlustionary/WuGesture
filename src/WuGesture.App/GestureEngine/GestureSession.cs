using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class GestureSession
{
    private readonly List<Point> points = [];

    public long Id { get; private set; }

    public bool IsTracking { get; private set; }

    public bool IsCompleting { get; private set; }

    public IReadOnlyList<Point> Points => points;

    public Point LastPoint => points[^1];

    public IReadOnlyList<GestureDirection> LastProgressPattern { get; private set; } = [];

    public IReadOnlyList<Point> LastProgressPath { get; private set; } = [];

    public string? PreviewActionName { get; set; }

    /// <summary>
    /// Direction sequence of the visible unmatched-direction preview (rule preview is null).
    /// Deduplicates arrow hints so repeated moves within the same direction do not re-render.
    /// </summary>
    public IReadOnlyList<GestureDirection>? PreviewDirectionPattern { get; private set; }

    public bool HasPreview => PreviewActionName is not null || PreviewDirectionPattern is not null;

    public long PreviewSessionId { get; set; }

    /// <summary>
    /// True once the held button consumed at least one wheel notch. Used to suppress the
    /// "tiny movement = replay a normal click" fallback when the release ends a wheel gesture.
    /// </summary>
    public bool HasWheelActivity { get; private set; }

    public void Start(long id, Point startPoint)
    {
        Id = id;
        IsTracking = true;
        IsCompleting = false;
        HasWheelActivity = false;
        points.Clear();
        points.Add(startPoint);
        LastProgressPattern = [];
        LastProgressPath = [];
        PreviewActionName = null;
        PreviewDirectionPattern = null;
        PreviewSessionId = 0;
    }

    public void Append(Point point) => points.Add(point);

    public void MarkWheelActivity() => HasWheelActivity = true;

    public IReadOnlyList<Point> Snapshot() => points.ToArray();

    public void BeginCompleting()
    {
        IsTracking = false;
        IsCompleting = true;
    }

    public void Cancel()
    {
        IsTracking = false;
        IsCompleting = false;
        HasWheelActivity = false;
        Id = 0;
        points.Clear();
        LastProgressPattern = [];
        LastProgressPath = [];
        PreviewActionName = null;
        PreviewDirectionPattern = null;
        PreviewSessionId = 0;
    }

    public bool CanComplete(long sessionId) => IsCompleting && Id == sessionId;

    public void Complete(long sessionId)
    {
        if (Id == sessionId)
        {
            Cancel();
        }
    }

    public bool ShouldPublishProgress(
        IReadOnlyList<GestureDirection> pattern,
        IReadOnlyList<Point> path,
        bool force)
    {
        if (!force &&
            LastProgressPattern.SequenceEqual(pattern) &&
            LastProgressPath.SequenceEqual(path))
        {
            return false;
        }

        LastProgressPattern = pattern.ToArray();
        LastProgressPath = path.ToArray();
        return true;
    }

    public long ClearPreview(long? sessionId = null)
    {
        var previewSessionId = sessionId ?? PreviewSessionId;
        PreviewActionName = null;
        PreviewDirectionPattern = null;
        PreviewSessionId = 0;
        return previewSessionId;
    }

    /// <summary>
    /// Starts a preview for the given rule. Returns false while the same rule is already the
    /// visible preview, so repeated wheel notches and move updates do not re-render an
    /// unchanged hint; clearing the preview makes the same rule show up again.
    /// </summary>
    public bool TryBeginPreview(long sessionId, string actionName)
    {
        if (PreviewActionName == actionName && PreviewDirectionPattern is null)
        {
            return false;
        }

        PreviewActionName = actionName;
        PreviewDirectionPattern = null;
        PreviewSessionId = sessionId;
        return true;
    }

    /// <summary>
    /// Starts an unmatched-direction preview showing the drawn direction arrows. Returns false
    /// while the same direction sequence is already previewed and no rule preview took over.
    /// </summary>
    public bool TryBeginDirectionPreview(long sessionId, IReadOnlyList<GestureDirection> pattern)
    {
        if (PreviewActionName is null &&
            PreviewDirectionPattern is not null &&
            PreviewDirectionPattern.SequenceEqual(pattern))
        {
            return false;
        }

        PreviewActionName = null;
        PreviewDirectionPattern = pattern.ToArray();
        PreviewSessionId = sessionId;
        return true;
    }
}
