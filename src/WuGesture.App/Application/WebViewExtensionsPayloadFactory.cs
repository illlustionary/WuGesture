using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App;

/// <summary>
/// 扩展相关出站消息（<c>extensions</c> 列表、<c>extension-action-result</c>、<c>extension-catalog</c> 与
/// <c>extension-operation-result</c>）的负载构造。字段名用 camelCase 与前端契约一致，无值的
/// <c>description</c>/<c>homepage</c>/<c>error</c> 统一输出 <c>null</c>，
/// 状态使用 <see cref="ExtensionStatusNames"/> 的稳定小写驼峰字符串。
/// <c>extension-operation-result</c> 的 <c>operation</c> 支持 <c>install</c> / <c>uninstall</c> / <c>update</c> / <c>reload</c>，
/// 其中 <c>reload</c> 额外携带布尔字段 <c>changed</c>，安装/卸载/更新负载保持不带该字段。
/// </summary>
internal static class WebViewExtensionsPayloadFactory
{
    public static string Extensions(IReadOnlyList<ExtensionSnapshot> extensions, string extensionsDirectory)
    {
        return JsonSerializer.Serialize(new
        {
            type = WebViewMessageTypes.Extensions,
            extensions = extensions.Select(extension => new
            {
                id = extension.Id,
                name = extension.Name,
                version = extension.Version,
                author = extension.Author,
                description = NullWhenBlank(extension.Description),
                license = extension.License,
                status = extension.Status.ToWireString(),
                enabled = extension.Enabled,
                apiVersion = extension.ApiVersion,
                minHostVersion = extension.MinHostVersion,
                error = NullWhenBlank(extension.Error),
                keywords = extension.Keywords ?? Array.Empty<string>(),
                directory = Path.Combine(extensionsDirectory, extension.Id),
                actions = extension.Actions.Select(action => new
                {
                    id = action.Id,
                    displayName = action.DisplayName,
                    description = NullWhenBlank(action.Description)
                }).ToArray()
            }).ToArray(),
            extensionsDirectory
        });
    }

    public static string ExtensionActionResult(string extensionId, string actionId, bool success, string? error)
    {
        return JsonSerializer.Serialize(new
        {
            type = WebViewMessageTypes.ExtensionActionResult,
            extensionId,
            actionId,
            success,
            error = NullWhenBlank(error)
        });
    }

    /// <summary>
    /// 插件商店索引负载。不下发 <c>downloadUrl</c>/<c>sha256</c>：下载与校验只由宿主完成，
    /// 前端只需要展示与发起安装所需的字段。
    /// </summary>
    public static string ExtensionCatalog(IReadOnlyList<ExtensionCatalogEntry> entries, string? error)
    {
        return JsonSerializer.Serialize(new
        {
            type = WebViewMessageTypes.ExtensionCatalog,
            entries = entries.Select(entry => new
            {
                id = entry.Id,
                name = entry.Name,
                version = entry.Version,
                author = entry.Author,
                description = NullWhenBlank(entry.Description),
                license = entry.License,
                homepage = NullWhenBlank(entry.Homepage),
                keywords = entry.Keywords ?? Array.Empty<string>(),
                minHostVersion = entry.MinHostVersion,
                apiVersion = entry.ApiVersion,
                size = entry.Size
            }).ToArray(),
            error = NullWhenBlank(error)
        });
    }

    /// <summary>
    /// 扩展操作结果负载（<c>extension-operation-result</c>）。<paramref name="operation"/> 取值
    /// <c>install</c> / <c>uninstall</c> / <c>update</c> / <c>reload</c>；仅 <c>reload</c> 传入
    /// <paramref name="changed"/>（表示重载前后扩展状态或目录文件指纹是否有变化），
    /// 安装/卸载/更新保持不传以维持负载字段一致；<c>changed</c> 为 <see langword="null"/> 时不序列化该字段。
    /// </summary>
    public static string ExtensionOperationResult(
        string operation,
        string extensionId,
        bool success,
        string? error,
        bool? changed = null)
    {
        if (changed is null)
        {
            return JsonSerializer.Serialize(new
            {
                type = WebViewMessageTypes.ExtensionOperationResult,
                operation,
                extensionId,
                success,
                error = NullWhenBlank(error)
            });
        }

        return JsonSerializer.Serialize(new
        {
            type = WebViewMessageTypes.ExtensionOperationResult,
            operation,
            extensionId,
            success,
            error = NullWhenBlank(error),
            changed = changed.Value
        });
    }

    private static string? NullWhenBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
