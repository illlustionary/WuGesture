using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class GestureRecordingCompletedEventArgs : EventArgs
{
    public GestureRecordingCompletedEventArgs(
        long sessionId,
        string requestId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        GestureMouseButton button,
        GestureModifierButtons modifiers)
    {
        SessionId = sessionId;
        RequestId = requestId;
        Path = path;
        Pattern = pattern;
        Button = button;
        Modifiers = modifiers;
    }

    public long SessionId { get; }

    public string RequestId { get; }

    public IReadOnlyList<Point> Path { get; }

    public IReadOnlyList<GestureDirection> Pattern { get; }

    public GestureMouseButton Button { get; }

    public GestureModifierButtons Modifiers { get; }
}
