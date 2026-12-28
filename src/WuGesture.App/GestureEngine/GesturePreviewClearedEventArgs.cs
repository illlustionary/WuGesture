namespace WuGesture.App.GestureEngine;

internal sealed class GesturePreviewClearedEventArgs(long sessionId) : EventArgs
{
    public long SessionId { get; } = sessionId;
}
