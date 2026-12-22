namespace WuGesture.Extensibility;

/// <summary>
/// 扩展提供的单个动作。实现应保持无状态或自行保证线程安全，因为宿主可能在后台线程调用 <see cref="Execute"/>。
/// </summary>
public interface IExtensionAction
{
    /// <summary>
    /// 扩展内唯一且稳定的动作标识，例如 <c>hide</c>、<c>show</c>、<c>toggle</c>。
    /// </summary>
    string Id { get; }

    /// <summary>
    /// 中文默认显示名，用于动作选择器展示。
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// 可选说明；没有说明时可为 <see langword="null"/>。
    /// </summary>
    string? Description { get; }

    /// <summary>
    /// 执行动作。抛出的异常会由宿主捕获、记录日志并转换为失败结果，不会向外传播。
    /// </summary>
    void Execute(ExtensionActionContext context);
}
