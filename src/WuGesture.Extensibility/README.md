# WuGesture.Extensibility

WuGesture 扩展契约 SDK，只依赖 .NET 基础类库（BCL），不引用 WinForms、WebView2 或宿主程序集。

## 许可

- 本 SDK 以 **MIT** 许可发布，全文见同目录 `LICENSE`。
- WuGesture 宿主程序以 **AGPL-3.0-only** 发布；插件可独立选择许可，但引用本 SDK 时须遵守 MIT 条款。

## 接口版本规则

- `ExtensionApi.Version` 表示契约版本，与扩展清单中的 `apiVersion` 对应。
- 只做向后兼容的新增（如给上下文加可选属性）时不提升版本；删除/修改既有成员等破坏性变更时版本加 1。
- 宿主遇到高于自身支持的 `apiVersion` 时会拒绝加载（状态 `apiUnsupported`）。

## 基本用法

```csharp
using WuGesture.Extensibility;

public sealed class MyExtension : IWuGestureExtension, IDisposable
{
    public IEnumerable<IExtensionAction> GetActions() => [new MyAction()];

    public void Dispose()
    {
        // 恢复扩展改动过的系统状态
    }
}

public sealed class MyAction : IExtensionAction
{
    public string Id => "toggle";
    public string DisplayName => "切换";
    public string? Description => null;
    public void Execute(ExtensionActionContext context) { /* ... */ }
}
```

实现 `IDisposable` 或 `IAsyncDisposable` 时，宿主会在禁用、重载与退出时调用释放逻辑；需要长期恢复的系统状态必须放在 `Dispose` 中处理。
