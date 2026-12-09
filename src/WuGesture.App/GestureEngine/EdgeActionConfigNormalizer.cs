namespace WuGesture.App.GestureEngine;

internal static class EdgeActionConfigNormalizer
{
    public static IReadOnlyList<EdgeActionConfig> Normalize(IEnumerable<EdgeActionConfig>? source)
    {
        return (source ?? [])
            .Where(action => !string.IsNullOrWhiteSpace(action.TriggerType) && !string.IsNullOrWhiteSpace(action.Location))
            .Select(NormalizeAction)
            .ToArray();
    }

    private static EdgeActionConfig NormalizeAction(EdgeActionConfig action)
    {
        action.Action ??= new GestureActionConfig();
        action.ActionName = (action.ActionName ?? "").Trim();
        var isClick = string.Equals(action.TriggerType, GestureConfigContract.EdgeTriggerTypes.Click, StringComparison.OrdinalIgnoreCase);

        // Opening a file or program is only allowed for edge clicks. Corner, friction and wheel
        // bindings fire while the pointer sweeps across the edge, so launching a program there is
        // too dangerous; degrade those to an inert hotkey action.
        if (!isClick && string.Equals(action.Action.Type, GestureConfigContract.ActionTypes.Program, StringComparison.OrdinalIgnoreCase))
        {
            action.Action.Type = GestureConfigContract.ActionTypes.Hotkey;
            action.Action.Keys = [];
            action.Action.Path = "";
            action.Action.Arguments = [];
        }

        if (isClick)
        {
            action.MouseButton = NormalizeMouseButton(action.MouseButton);
            action.WheelDirection = "";
            if (!IsEdgeLocation(action.Location))
            {
                action.Location = GestureConfigContract.EdgeLocations.Left;
            }
        }
        else if (string.Equals(action.TriggerType, GestureConfigContract.EdgeTriggerTypes.Friction, StringComparison.OrdinalIgnoreCase))
        {
            if (!IsEdgeLocation(action.Location))
            {
                action.Location = GestureConfigContract.EdgeLocations.Left;
            }
        }
        else if (string.Equals(action.TriggerType, GestureConfigContract.EdgeTriggerTypes.Wheel, StringComparison.OrdinalIgnoreCase) &&
            !IsEdgeLocation(action.Location))
        {
            action.Location = GestureConfigContract.EdgeLocations.Left;
        }

        return action;
    }

    private static string NormalizeMouseButton(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        return normalized is
            GestureConfigContract.MouseButtons.Left or
            GestureConfigContract.MouseButtons.Middle or
            GestureConfigContract.MouseButtons.Right
            ? normalized
            : GestureConfigContract.MouseButtons.Left;
    }

    private static bool IsEdgeLocation(string location)
    {
        return location.Trim().ToLowerInvariant() is
            GestureConfigContract.EdgeLocations.Left or
            GestureConfigContract.EdgeLocations.Right or
            GestureConfigContract.EdgeLocations.Top or
            GestureConfigContract.EdgeLocations.Bottom;
    }

}
