using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class GestureRecognizedEventArgs : EventArgs
{
    public GestureRecognizedEventArgs(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        string actionName,
        bool isUnmatchedDirectionPreview = false)
    {
        SessionId = sessionId;
        Path = path;
        Pattern = pattern;
        ActionName = actionName;
        IsUnmatchedDirectionPreview = isUnmatchedDirectionPreview;
    }

    public long SessionId { get; }

    public IReadOnlyList<Point> Path { get; }

    public IReadOnlyList<GestureDirection> Pattern { get; }

    public string ActionName { get; }

    /// <summary>
    /// True when this preview comes from a tracked path that matches no rule: the overlay shows
    /// only the direction arrows derived from <see cref="Pattern"/> instead of a rule name.
    /// </summary>
    public bool IsUnmatchedDirectionPreview { get; }
}
