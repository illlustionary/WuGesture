using WuGesture.App.Configuration;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 启动时按设置执行扩展动作。当前仅支持任务栏控制扩展的隐藏动作，插件无需新增钩子。
/// </summary>
internal static class ExtensionStartupActions
{
    internal const string TaskbarControlExtensionId = "wugesture.taskbar-control";
    internal const string HideTaskbarActionId = "hide";

    /// <summary>
    /// 当 <see cref="ExtensionsUiSettings.HideTaskbarOnLaunch"/> 为 true 时尝试隐藏任务栏。
    /// 返回是否成功执行；扩展不可用（未安装/禁用/未加载/无对应动作）时跳过，不抛异常。
    /// </summary>
    internal static bool TryHideTaskbarOnLaunch(ExtensionsUiSettings settings)
    {
        if (!settings.HideTaskbarOnLaunch)
        {
            return false;
        }

        try
        {
            var executed = TryExecuteLaunchAction(
                TaskbarControlExtensionId,
                HideTaskbarActionId,
                ExtensionRuntime.Manager,
                out var applicable,
                out var error);
            if (!applicable)
            {
                AppLogger.Information(
                    "Extensions",
                    "startup-hide-taskbar-skipped",
                    $"Skipped startup taskbar hide: {error}");
                return false;
            }

            if (executed)
            {
                AppLogger.Information(
                    "Extensions",
                    "startup-hide-taskbar-invoked",
                    $"Startup taskbar hide action '{TaskbarControlExtensionId}/{HideTaskbarActionId}' finished successfully.");
            }
            else
            {
                AppLogger.Warning(
                    "Extensions",
                    "startup-hide-taskbar-failed",
                    $"Startup taskbar hide action '{TaskbarControlExtensionId}/{HideTaskbarActionId}' failed: {error}");
            }

            return executed;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "Extensions",
                "startup-hide-taskbar-failed",
                "Startup taskbar hide action failed unexpectedly.",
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
