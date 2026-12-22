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

    public static bool TryExecute(string extensionId, string actionId, ExtensionActionContext context, out string error)
    {
        var current = Manager;
        if (current is null)
        {
            error = "扩展系统未初始化";
            return false;
        }

        return current.TryExecute(extensionId, actionId, context, out error);
    }
}
