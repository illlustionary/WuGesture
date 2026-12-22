using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App;

/// <summary>
/// 扩展相关出站消息（<c>extensions</c> 列表与 <c>extension-action-result</c>）的负载构造。
/// 字段名用 camelCase 与前端契约一致，无值的 <c>description</c>/<c>error</c> 统一输出 <c>null</c>，
/// 状态使用 <see cref="ExtensionStatusNames"/> 的稳定小写驼峰字符串。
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

    private static string? NullWhenBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
