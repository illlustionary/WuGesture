using WuGesture.App.Configuration;

namespace WuGesture.App.GestureEngine;

internal static class EdgeActionLocationMapper
{
    public static string ToConfigLocation(EdgeLocation location)
    {
        return location switch
        {
            EdgeLocation.TopLeft => GestureConfigContract.EdgeLocations.TopLeft,
            EdgeLocation.TopRight => GestureConfigContract.EdgeLocations.TopRight,
            EdgeLocation.BottomLeft => GestureConfigContract.EdgeLocations.BottomLeft,
            EdgeLocation.BottomRight => GestureConfigContract.EdgeLocations.BottomRight,
            EdgeLocation.Left => GestureConfigContract.EdgeLocations.Left,
            EdgeLocation.Right => GestureConfigContract.EdgeLocations.Right,
            EdgeLocation.Top => GestureConfigContract.EdgeLocations.Top,
            EdgeLocation.Bottom => GestureConfigContract.EdgeLocations.Bottom,
            _ => ""
        };
    }
}

internal static class EdgeActionNameFormatter
{
    /// <summary>
    /// Name shown in logs, failure notifications and, once the UI consumes it, the hint bubble.
    /// A user-provided name always wins; otherwise the trigger description stays as fallback.
    /// </summary>
    public static string GetDisplayName(EdgeActionConfig config)
    {
        var name = (config.ActionName ?? "").Trim();
        return name.Length > 0 ? name : Format(config);
    }

    /// <summary>
    /// Name used by the press-time hint. Unlike <see cref="GetDisplayName(EdgeActionConfig)"/> it
    /// falls back to the command summary before the trigger description, so the bubble says
    /// "Win + Tab" instead of "边缘点击 右边 右键" when the user did not name the action.
    /// </summary>
    public static string GetHintName(EdgeActionConfig config)
    {
        var name = (config.ActionName ?? "").Trim();
        if (name.Length > 0)
        {
            return name;
        }

        var actionName = FormatAction(config.Action);
        return actionName.Length > 0 ? actionName : Format(config);
    }

    private static string FormatAction(GestureActionConfig? config)
    {
        if (config is null)
        {
            return "";
        }

        var actionType = (config.Type ?? "").Trim().ToLowerInvariant();
        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Hotkey, StringComparison.Ordinal))
        {
            return HotkeyDisplayFormatter.Format(config.Keys);
        }

        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Program, StringComparison.Ordinal))
        {
            return Path.GetFileNameWithoutExtension((config.Path ?? "").Trim());
        }

        var operation = (config.Operation ?? "").Trim().ToLowerInvariant();
        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Window, StringComparison.Ordinal))
        {
            return operation switch
            {
                GestureConfigContract.Operations.ToggleTopMost => "置顶切换",
                GestureConfigContract.Operations.ToggleMaximize => "最大化/还原",
                GestureConfigContract.Operations.Minimize => "最小化",
                GestureConfigContract.Operations.Close => "关闭",
                _ => ""
            };
        }

        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Volume, StringComparison.Ordinal))
        {
            return operation switch
            {
                GestureConfigContract.Operations.Increase => $"音量 +{config.Amount}",
                GestureConfigContract.Operations.Decrease => $"音量 -{config.Amount}",
                GestureConfigContract.Operations.Mute => "静音",
                _ => ""
            };
        }

        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Brightness, StringComparison.Ordinal))
        {
            return operation switch
            {
                GestureConfigContract.Operations.Increase => $"亮度 +{config.Amount}",
                GestureConfigContract.Operations.Decrease => $"亮度 -{config.Amount}",
                _ => ""
            };
        }

        if (string.Equals(actionType, GestureConfigContract.ActionTypes.Extension, StringComparison.Ordinal))
        {
            var extensionId = (config.ExtensionId ?? "").Trim();
            var extensionActionId = (config.ExtensionActionId ?? "").Trim();
            return extensionId.Length > 0 && extensionActionId.Length > 0
                ? $"扩展: {extensionId}/{extensionActionId}"
                : "";
        }

        return "";
    }

    public static string Format(EdgeActionConfig config)
    {
        var triggerLabel = (config.TriggerType ?? "").Trim().ToLowerInvariant() switch
        {
            GestureConfigContract.EdgeTriggerTypes.Corner => "触发角",
            GestureConfigContract.EdgeTriggerTypes.Friction => "摩擦边",
            GestureConfigContract.EdgeTriggerTypes.Wheel => "边缘滚动",
            GestureConfigContract.EdgeTriggerTypes.Click => "边缘点击",
            _ => "边缘操作"
        };
        var locationLabel = (config.Location ?? "").Trim().ToLowerInvariant() switch
        {
            GestureConfigContract.EdgeLocations.TopLeft => "左上角",
            GestureConfigContract.EdgeLocations.TopRight => "右上角",
            GestureConfigContract.EdgeLocations.BottomLeft => "左下角",
            GestureConfigContract.EdgeLocations.BottomRight => "右下角",
            GestureConfigContract.EdgeLocations.Left => "左边",
            GestureConfigContract.EdgeLocations.Right => "右边",
            GestureConfigContract.EdgeLocations.Top => "上边",
            GestureConfigContract.EdgeLocations.Bottom => "下边",
            _ => ""
        };
        var wheelLabel = string.Equals(config.WheelDirection, GestureConfigContract.WheelDirections.Down, StringComparison.OrdinalIgnoreCase)
            ? "滚轮下"
            : string.Equals(config.WheelDirection, GestureConfigContract.WheelDirections.Up, StringComparison.OrdinalIgnoreCase)
                ? "滚轮上"
                : "";
        var buttonLabel = string.Equals(config.TriggerType, GestureConfigContract.EdgeTriggerTypes.Click, StringComparison.OrdinalIgnoreCase)
            ? (config.MouseButton ?? "").Trim().ToLowerInvariant() switch
            {
                GestureConfigContract.MouseButtons.Middle => "中键",
                GestureConfigContract.MouseButtons.Right => "右键",
                _ => "左键"
            }
            : "";

        return string.Join(' ', new[] { triggerLabel, locationLabel, buttonLabel, wheelLabel }.Where(static part => part.Length > 0));
    }
}
