using WuGesture.Extensibility;

namespace WuGesture.TestExtensions;

/// <summary>
/// 没有实现 <see cref="IWuGestureExtension"/> 的类型，用于验证 entryType 校验。
/// </summary>
public sealed class NotAnExtension
{
}

/// <summary>
/// 构造函数抛异常，用于验证 InitFailed。
/// </summary>
public sealed class ThrowingCtorExtension : IWuGestureExtension
{
    public ThrowingCtorExtension()
    {
        throw new InvalidOperationException("ctor failed");
    }

    public IEnumerable<IExtensionAction> GetActions()
    {
        return [];
    }
}

/// <summary>
/// GetActions 抛异常，用于验证 InitFailed。
/// </summary>
public sealed class ThrowingGetActionsExtension : IWuGestureExtension
{
    public IEnumerable<IExtensionAction> GetActions()
    {
        throw new InvalidOperationException("get actions failed");
    }
}

/// <summary>
/// GetActions 返回 null，宿主应按空动作集合处理。
/// </summary>
public sealed class NullActionsExtension : IWuGestureExtension
{
    public IEnumerable<IExtensionAction> GetActions()
    {
        return null!;
    }
}

/// <summary>
/// 包含空 Id、空显示名与重复 Id 动作的扩展，用于验证坏动作被跳过而不是拖垮插件。
/// </summary>
public sealed class MixedActionsExtension : IWuGestureExtension
{
    public IEnumerable<IExtensionAction> GetActions()
    {
        return
        [
            new SimpleAction("valid", "有效动作", "可用"),
            new SimpleAction("", "空标识", null),
            new SimpleAction("empty-name", "", null),
            new SimpleAction("valid", "重复标识", null)
        ];
    }

    private sealed class SimpleAction(string id, string displayName, string? description) : IExtensionAction
    {
        public string Id => id;

        public string DisplayName => displayName;

        public string? Description => description;

        public void Execute(ExtensionActionContext context)
        {
        }
    }
}
