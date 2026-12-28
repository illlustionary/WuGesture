namespace WuGesture.App.GestureEngine;

internal enum GestureMouseButton
{
    Right,
    Middle
}

/// <summary>
/// Mouse buttons that can modify a gesture after the trigger button is held. The flags are
/// compared as a set, so the order in which the user presses modifiers does not matter.
/// </summary>
[Flags]
internal enum GestureModifierButtons
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 4
}

internal static class GestureModifierButtonsExtensions
{
    /// <summary>
    /// Serializes modifiers in the fixed left/right/middle order used by the configuration
    /// contract.
    /// </summary>
    public static IReadOnlyList<string> ToConfigNames(this GestureModifierButtons modifiers)
    {
        var names = new List<string>(3);
        if ((modifiers & GestureModifierButtons.Left) != 0)
        {
            names.Add(GestureConfigContract.MouseButtons.Left);
        }

        if ((modifiers & GestureModifierButtons.Right) != 0)
        {
            names.Add(GestureConfigContract.MouseButtons.Right);
        }

        if ((modifiers & GestureModifierButtons.Middle) != 0)
        {
            names.Add(GestureConfigContract.MouseButtons.Middle);
        }

        return names;
    }
}
