using WuGesture.App.Extensions;

namespace WuGesture.App.Configuration;

/// <summary>
/// 统一解析手势规则与边缘操作的显示名称：用户自定义名称 → 所引用动作库条目的名称 →
/// 动作命令默认名。默认名格式与前端 <c>getDefaultActionName</c> 保持一致。
/// </summary>
internal sealed class GestureActionNameContext
{
    public static GestureActionNameContext Empty { get; } = new([], []);

    private readonly Dictionary<string, string> libraryNames;
    private readonly Dictionary<string, string> extensionActionDisplayNames;

    public GestureActionNameContext(
        IEnumerable<GestureActionDefinition>? actions,
        IEnumerable<ExtensionSnapshot>? extensionSnapshots)
    {
        libraryNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var action in actions ?? [])
        {
            if (action is null)
            {
                continue;
            }

            var id = (action.Id ?? "").Trim();
            var name = (action.Name ?? "").Trim();
            if (id.Length > 0 && name.Length > 0)
            {
                libraryNames.TryAdd(id, name);
            }
        }

        extensionActionDisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var extension in extensionSnapshots ?? [])
        {
            if (extension is null)
            {
                continue;
            }

            var extensionId = (extension.Id ?? "").Trim();
            if (extensionId.Length == 0)
            {
                continue;
            }

            foreach (var action in extension.Actions ?? [])
            {
                if (action is null)
                {
                    continue;
                }

                var actionId = (action.Id ?? "").Trim();
                var displayName = (action.DisplayName ?? "").Trim();
                if (actionId.Length > 0 && displayName.Length > 0)
                {
                    extensionActionDisplayNames.TryAdd(BuildExtensionKey(extensionId, actionId), displayName);
                }
            }
        }
    }

    public static GestureActionNameContext FromConfig(GestureConfig? config)
    {
        return new GestureActionNameContext(
            config?.Actions,
            ExtensionRuntime.Manager?.GetSnapshots());
    }

    public string Resolve(string? customName, string? actionId, GestureActionConfig? action)
    {
        var name = (customName ?? "").Trim();
        if (name.Length > 0)
        {
            return name;
        }

        var id = (actionId ?? "").Trim();
        if (id.Length > 0 && libraryNames.TryGetValue(id, out var libraryName))
        {
            return libraryName;
        }

        return GetDefaultActionName(action);
    }

    public string GetDefaultActionName(GestureActionConfig? action)
    {
        if (action is null)
        {
            return "快捷键";
        }

        var actionType = (action.Type ?? "").Trim().ToLowerInvariant();
        if (actionType.Length == 0)
        {
            actionType = GestureConfigContract.ActionTypes.Hotkey;
        }

        return actionType switch
        {
            GestureConfigContract.ActionTypes.Window => GetWindowDefaultName(action.Operation),
            GestureConfigContract.ActionTypes.Volume => GetVolumeDefaultName(action),
            GestureConfigContract.ActionTypes.Brightness => GetBrightnessDefaultName(action),
            GestureConfigContract.ActionTypes.Program => GetProgramDefaultName(action),
            GestureConfigContract.ActionTypes.Extension => GetExtensionDefaultName(action),
            _ => GetHotkeyDefaultName(action.Keys)
        };
    }

    private static string GetHotkeyDefaultName(IEnumerable<string>? keys)
    {
        var formatted = HotkeyDisplayFormatter.Format(keys).Trim();
        return formatted.Length > 0 ? $"快捷键：{formatted}" : "快捷键";
    }

    private static string GetWindowDefaultName(string? operation)
    {
        var normalized = NormalizeOperation(operation);
        return normalized switch
        {
            "toggletopmost" or "topmost" => "窗口：置顶/取消置顶",
            "togglemaximize" or "maximize" => "窗口：最大化/还原",
            "minimize" => "窗口：最小化",
            "close" => "窗口：关闭窗口",
            _ => "窗口控制"
        };
    }

    private static string GetVolumeDefaultName(GestureActionConfig action)
    {
        var operation = NormalizeOperation(action.Operation);
        if (operation == "mute")
        {
            return "静音";
        }

        var sign = operation is "decrease" or "down" or "minus" ? "-" : "+";
        return $"音量{sign}{NormalizeAmount(action.Amount)}";
    }

    private static string GetBrightnessDefaultName(GestureActionConfig action)
    {
        var operation = NormalizeOperation(action.Operation);
        var sign = operation is "decrease" or "down" or "minus" ? "-" : "+";
        return $"亮度{sign}{NormalizeAmount(action.Amount)}";
    }

    private static string GetProgramDefaultName(GestureActionConfig action)
    {
        var path = (action.Path ?? "").Trim();
        var name = path.Length > 0 ? Path.GetFileNameWithoutExtension(path) : "";
        return string.IsNullOrWhiteSpace(name) ? "打开文件或程序" : name;
    }

    private string GetExtensionDefaultName(GestureActionConfig action)
    {
        var extensionId = (action.ExtensionId ?? "").Trim();
        var extensionActionId = (action.ExtensionActionId ?? "").Trim();
        if (extensionId.Length > 0 &&
            extensionActionId.Length > 0 &&
            extensionActionDisplayNames.TryGetValue(BuildExtensionKey(extensionId, extensionActionId), out var displayName))
        {
            return displayName;
        }

        if (extensionId.Length == 0 && extensionActionId.Length == 0)
        {
            return "扩展动作";
        }

        return $"扩展: {extensionId}/{extensionActionId}";
    }

    private static string NormalizeOperation(string? operation)
    {
        return (operation ?? "")
            .Trim()
            .Replace("-", "", StringComparison.Ordinal)
            .Replace("_", "", StringComparison.Ordinal)
            .ToLowerInvariant();
    }

    private static int NormalizeAmount(int amount)
    {
        return Math.Min(100, Math.Max(1, amount <= 0 ? 5 : amount));
    }

    private static string BuildExtensionKey(string extensionId, string actionId)
    {
        return $"{extensionId}\u001f{actionId}";
    }
}
