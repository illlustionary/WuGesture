using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class EdgeClickHintEventArgs : EventArgs
{
    public EdgeClickHintEventArgs(string actionName, Point location)
    {
        ActionName = actionName;
        Location = location;
    }

    public string ActionName { get; }

    public Point Location { get; }
}
