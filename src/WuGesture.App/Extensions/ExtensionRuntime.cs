using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 扩展子系统的静态入口。ActionExecutor 无构造参数且被边缘服务直接 new()，因此通过静态持有者访问管理器；
/// 由宿主在启动时设置、退出时释放并置空。
/// </summary>
internal static class ExtensionRuntime
{
    private static ExtensionManager? manager;

    public static ExtensionManager? Manager
    {
        get => Volatile.Read(ref manager);
        set => Volatile.Write(ref manager, value);
    }

    /// <summary>
    /// 经由 <see cref="TryExecute"/> 成功执行扩展动作后触发（手势、边缘操作与扩展页手动执行都会触发）。
    /// 启动/退出/禁用清理等宿主内部恢复动作直接调用管理器，不触发该事件。
    /// 处理程序在调用线程同步执行，异常会被捕获并记录日志，不影响动作结果。
    /// </summary>
    public static event Action<string, string>? ActionExecuted;

    public static bool TryExecute(string extensionId, string actionId, ExtensionActionContext context, out string error)
    {
        var current = Manager;
        if (current is null)
        {
            error = "扩展系统未初始化";
            return false;
        }

        var executed = current.TryExecute(extensionId, actionId, context, out error);
        if (executed)
        {
            RaiseActionExecuted(extensionId, actionId);
        }

        return executed;
    }

    private static void RaiseActionExecuted(string extensionId, string actionId)
    {
        var handlers = ActionExecuted;
        if (handlers is null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<string, string>)handler)(extensionId, actionId);
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "Extensions",
                    "extension-action-observer-failed",
                    $"Handling the executed action '{extensionId}/{actionId}' failed.",
                    exception);
            }
        }
    }
}
