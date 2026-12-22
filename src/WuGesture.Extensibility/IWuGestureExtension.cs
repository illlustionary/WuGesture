namespace WuGesture.Extensibility;

/// <summary>
/// 扩展入口契约。实现类必须提供公共无参构造函数；宿主通过 <see cref="GetActions"/> 发现可执行动作。
/// </summary>
public interface IWuGestureExtension
{
    /// <summary>
    /// 返回扩展提供的动作集合。允许返回空集合或 <see langword="null"/>（宿主按空集合处理）。
    /// </summary>
    IEnumerable<IExtensionAction> GetActions();
}
