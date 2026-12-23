using WuGesture.App;

namespace WuGesture.App.Extensions;

/// <summary>
/// 扩展在宿主列表中的状态。失败状态彼此独立，便于扩展页直接展示失败原因而不是笼统的“加载失败”。
/// </summary>
internal enum ExtensionStatus
{
    Loaded,
    Disabled,
    ManifestInvalid,
    ApiUnsupported,
    HostTooOld,
    LoadFailed,
    EntryNotFound,
    InitFailed
}

/// <summary>
/// 状态的稳定字符串表示，供后续 WebView 负载与日志复用；统一输出小写驼峰（如 <c>manifestInvalid</c>）。
/// </summary>
internal static class ExtensionStatusNames
{
    public static string ToWireString(this ExtensionStatus status)
    {
        return status switch
        {
            ExtensionStatus.Loaded => "loaded",
            ExtensionStatus.Disabled => "disabled",
            ExtensionStatus.ManifestInvalid => "manifestInvalid",
            ExtensionStatus.ApiUnsupported => "apiUnsupported",
            ExtensionStatus.HostTooOld => "hostTooOld",
            ExtensionStatus.LoadFailed => "loadFailed",
            ExtensionStatus.EntryNotFound => "entryNotFound",
            ExtensionStatus.InitFailed => "initFailed",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown extension status.")
        };
    }
}

/// <summary>
/// 单个扩展动作的只读摘要，不持有插件程序集引用，可在卸载后继续安全展示。
/// </summary>
internal sealed record ExtensionActionSnapshot(string Id, string DisplayName, string? Description);

/// <summary>
/// 单个扩展的只读快照。插件被禁用或卸载后仍可保留元数据与错误信息，不保留加载上下文强引用。
/// </summary>
internal sealed record ExtensionSnapshot(
    string Id,
    string Name,
    string Version,
    string Author,
    string Description,
    string License,
    ExtensionStatus Status,
    bool Enabled,
    int ApiVersion,
    string MinHostVersion,
    string? Error,
    IReadOnlyList<ExtensionActionSnapshot> Actions)
{
    /// <summary>
    /// 清单中声明的搜索关键词（已规范化）；禁用或卸载后仍保留在只读快照中供搜索与展示。
    /// </summary>
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
}

/// <summary>
/// 某次加载后扩展目录的完整快照：目录位置与按 id 排序的扩展列表，保证前端展示确定性。
/// </summary>
internal sealed record ExtensionDirectorySnapshot(
    string ExtensionsDirectory,
    IReadOnlyList<ExtensionSnapshot> Extensions);

/// <summary>
/// 扩展子系统的日志回调；默认写入 <see cref="AppLogger"/>，测试可注入捕获实现。
/// </summary>
internal delegate void ExtensionLogHandler(AppLogLevel level, string eventName, string message, Exception? exception);
