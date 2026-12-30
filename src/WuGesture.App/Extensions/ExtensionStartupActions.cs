using WuGesture.App.Configuration;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 任务栏控制扩展的启动恢复与清理动作。插件无需新增钩子，宿主直接复用其
/// <c>wugesture.taskbar-control</c> 扩展的 <c>hide</c> / <c>show</c> 动作。
/// </summary>
internal static class ExtensionStartupActions
{
    internal const string TaskbarControlExtensionId = "wugesture.taskbar-control";
    internal const string HideTaskbarActionId = "hide";
    internal const string ShowTaskbarActionId = "show";

    /// <summary>
    /// 判断扩展动作是否对应任务栏控制扩展的目标隐藏状态：<c>hide</c> → true，<c>show</c> → false。
    /// </summary>
    internal static bool TryMapTaskbarHiddenState(string actionId, out bool hidden)
    {
        if (string.Equals(actionId?.Trim(), HideTaskbarActionId, StringComparison.OrdinalIgnoreCase))
        {
            hidden = true;
            return true;
        }

        if (string.Equals(actionId?.Trim(), ShowTaskbarActionId, StringComparison.OrdinalIgnoreCase))
        {
            hidden = false;
            return true;
        }

        hidden = false;
        return false;
    }

    internal static bool IsTaskbarControlExtension(string? extensionId)
    {
        return string.Equals(extensionId?.Trim(), TaskbarControlExtensionId, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 应用启动时按持久化的目标状态恢复任务栏：<see cref="ExtensionsUiSettings.TaskbarHidden"/> 为 true 时
    /// 尝试执行一次 <c>hide</c> 动作；为 false 时不做任何操作。扩展不可用（未安装/禁用/未加载/无对应动作）时
    /// 跳过，不抛异常。
    /// </summary>
    internal static bool TryApplyStartupTaskbarState(ExtensionsUiSettings settings)
    {
        if (!settings.TaskbarHidden)
        {
            return false;
        }

        return TryRunTaskbarAction(
            HideTaskbarActionId,
            "startup-hide-taskbar",
            "startup taskbar hide");
    }

    /// <summary>
    /// 禁用/卸载任务栏控制扩展或应用退出时恢复显示任务栏（清理操作），不改变持久化的目标状态。
    /// 扩展不可用时跳过并记录日志。
    /// </summary>
    internal static bool TryRestoreTaskbar(string reason)
    {
        return TryRunTaskbarAction(
            ShowTaskbarActionId,
            "restore-taskbar",
            $"taskbar restore ({reason})");
    }

    private static bool TryRunTaskbarAction(string actionId, string eventPrefix, string description)
    {
        try
        {
            var executed = TryExecuteLaunchAction(
                TaskbarControlExtensionId,
                actionId,
                ExtensionRuntime.Manager,
                out var applicable,
                out var error);
            if (!applicable)
            {
                AppLogger.Information(
                    "Extensions",
                    $"{eventPrefix}-skipped",
                    $"Skipped {description}: {error}");
                return false;
            }

            if (executed)
            {
                AppLogger.Information(
                    "Extensions",
                    $"{eventPrefix}-invoked",
                    $"Action '{TaskbarControlExtensionId}/{actionId}' for {description} finished successfully.");
            }
            else
            {
                AppLogger.Warning(
                    "Extensions",
                    $"{eventPrefix}-failed",
                    $"Action '{TaskbarControlExtensionId}/{actionId}' for {description} failed: {error}");
            }

            return executed;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "Extensions",
                $"{eventPrefix}-failed",
                $"Action for {description} failed unexpectedly.",
                exception);
            return false;
        }
    }

    /// <summary>
    /// 在管理器已加载的扩展中查找指定扩展与动作并执行一次。
    /// <paramref name="applicable"/> 表示扩展已加载且声明了该动作；为 false 时属于可预期跳过。
    /// </summary>
    internal static bool TryExecuteLaunchAction(
        string extensionId,
        string actionId,
        ExtensionManager? manager,
        out bool applicable,
        out string error)
    {
        applicable = false;
        if (manager is null)
        {
            error = "扩展系统未初始化";
            return false;
        }

        var snapshot = manager
            .GetSnapshots()
            .FirstOrDefault(item => string.Equals(item.Id, extensionId, StringComparison.OrdinalIgnoreCase));
        if (snapshot is null)
        {
            error = $"未安装扩展：{extensionId}";
            return false;
        }

        if (!snapshot.Enabled || snapshot.Status == ExtensionStatus.Disabled)
        {
            error = $"扩展已禁用：{extensionId}";
            return false;
        }

        if (snapshot.Status != ExtensionStatus.Loaded)
        {
            error = $"扩展未加载（{snapshot.Status.ToWireString()}）：{extensionId}";
            return false;
        }

        if (!snapshot.Actions.Any(action => string.Equals(action.Id, actionId, StringComparison.OrdinalIgnoreCase)))
        {
            error = $"扩展 {extensionId} 中未找到动作：{actionId}";
            return false;
        }

        applicable = true;
        var context = new ExtensionActionContext
        {
            TargetWindow = IntPtr.Zero,
            CursorX = 0,
            CursorY = 0
        };
        return manager.TryExecute(extensionId, actionId, context, out error);
    }
}
