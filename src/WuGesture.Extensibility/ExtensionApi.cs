namespace WuGesture.Extensibility;

/// <summary>
/// 扩展契约的版本与程序集标识。宿主与插件都必须引用同一个 SDK 程序集，才能保证接口类型恒等。
/// </summary>
public static class ExtensionApi
{
    /// <summary>
    /// 当前契约版本，对应清单里的 <c>apiVersion</c>；破坏性变更时加 1。
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// 契约程序集名称。插件加载上下文遇到该程序集时回落到默认上下文，避免出现两份同名类型。
    /// </summary>
    public const string ContractAssemblyName = "WuGesture.Extensibility";
}
