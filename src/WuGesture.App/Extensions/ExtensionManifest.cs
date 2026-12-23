using System.Text.Json;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 扩展清单 <c>extension.json</c> 的模型。解析与校验全部返回状态结果而不抛异常，避免一个坏插件阻塞其他插件。
/// </summary>
internal sealed record ExtensionManifest(
    int SchemaVersion,
    string Id,
    string Name,
    string Version,
    string Author,
    string Description,
    string EntryAssembly,
    string EntryType,
    int ApiVersion,
    string MinHostVersion,
    string License,
    string Homepage)
{
    private const int SupportedSchemaVersion = 1;
    private const int MaxKeywordCount = 8;
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    /// <summary>
    /// 清单的可选搜索关键词（规范化后的只读列表）。不进入位置参数，保证现有构造调用与字段顺序稳定。
    /// </summary>
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();

    /// <summary>
    /// 解析并校验清单。成功时返回 <see cref="ExtensionStatus.Loaded"/> 与解析后的模型；失败时返回
    /// <see cref="ExtensionStatus.ManifestInvalid"/>、<see cref="ExtensionStatus.ApiUnsupported"/> 或
    /// <see cref="ExtensionStatus.HostTooOld"/>。
    /// </summary>
    internal static ExtensionManifestParseResult Parse(string json, string pluginDirectory, System.Version hostVersion)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return ExtensionManifestParseResult.Invalid($"清单 JSON 无效：{exception.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ExtensionManifestParseResult.Invalid("清单根节点必须是 JSON 对象。");
            }

            if (!TryReadRequiredInt(root, "schemaVersion", out var schemaVersion, out var error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (schemaVersion != SupportedSchemaVersion)
            {
                return ExtensionManifestParseResult.Invalid($"不支持的清单 schemaVersion：{schemaVersion}，仅支持 {SupportedSchemaVersion}。");
            }

            if (!TryReadRequiredString(root, "id", out var id, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!IsValidId(id))
            {
                return ExtensionManifestParseResult.Invalid($"扩展 id 格式非法：{id}");
            }

            // id 必须与插件目录名一致，防止复制目录后与配置里的扩展引用错位。
            var directoryName = ResolveDirectoryName(pluginDirectory);
            if (!string.Equals(id, directoryName, StringComparison.Ordinal))
            {
                return ExtensionManifestParseResult.Invalid($"扩展 id \"{id}\" 与所在文件夹名 \"{directoryName}\" 不一致。");
            }

            if (!TryReadRequiredString(root, "name", out var name, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryReadRequiredString(root, "version", out var version, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryReadOptionalString(root, "author", out var author, out error) ||
                !TryReadOptionalString(root, "description", out var description, out error) ||
                !TryReadOptionalString(root, "license", out var license, out error) ||
                !TryReadOptionalString(root, "homepage", out var homepage, out error) ||
                !TryReadOptionalKeywords(root, "keywords", out var keywords, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryReadRequiredString(root, "entryAssembly", out var entryAssembly, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryResolveEntryAssemblyPath(pluginDirectory, entryAssembly, out var entryAssemblyPath, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryReadRequiredString(root, "entryType", out var entryType, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryReadRequiredInt(root, "apiVersion", out var apiVersion, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (apiVersion < 1)
            {
                return ExtensionManifestParseResult.Invalid($"apiVersion 必须大于等于 1，当前为 {apiVersion}。");
            }

            if (!TryReadRequiredString(root, "minHostVersion", out var minHostVersionText, out error))
            {
                return ExtensionManifestParseResult.Invalid(error);
            }

            if (!TryParseMinHostVersion(minHostVersionText, out var minHostVersion))
            {
                return ExtensionManifestParseResult.Invalid($"minHostVersion 格式非法：{minHostVersionText}（应形如 major.minor[.build]）。");
            }

            var manifest = new ExtensionManifest(
                schemaVersion,
                id,
                name,
                version,
                author,
                description,
                entryAssembly,
                entryType,
                apiVersion,
                minHostVersionText,
                license,
                homepage)
            {
                Keywords = keywords
            };

            if (apiVersion > ExtensionApi.Version)
            {
                return new ExtensionManifestParseResult(
                    ExtensionStatus.ApiUnsupported,
                    manifest,
                    entryAssemblyPath,
                    $"扩展要求契约版本 {apiVersion}，当前宿主仅支持 {ExtensionApi.Version}。");
            }

            // Debug 构建的宿主版本占位为 0.0.0，无法判定版本下限时跳过比较，避免误拦截本地调试插件。
            if (hostVersion > new System.Version(0, 0, 0) && hostVersion < minHostVersion)
            {
                return new ExtensionManifestParseResult(
                    ExtensionStatus.HostTooOld,
                    manifest,
                    entryAssemblyPath,
                    $"宿主版本 {hostVersion} 低于扩展要求的最低版本 {minHostVersionText}。");
            }

            return new ExtensionManifestParseResult(ExtensionStatus.Loaded, manifest, entryAssemblyPath, null);
        }
    }

    /// <summary>
    /// 规范化关键词：逐项去除首尾空白、丢弃空字符串、按忽略大小写去重（保留首次出现的顺序与原文），最多保留 8 个。
    /// </summary>
    internal static IReadOnlyList<string> NormalizeKeywords(IEnumerable<string> values)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<string>();
        foreach (var value in values)
        {
            if (normalized.Count >= MaxKeywordCount)
            {
                break;
            }

            var trimmed = (value ?? "").Trim();
            if (trimmed.Length == 0 || !seen.Add(trimmed))
            {
                continue;
            }

            normalized.Add(trimmed);
        }

        return normalized.Count == 0 ? Array.Empty<string>() : Array.AsReadOnly(normalized.ToArray());
    }

    private static bool IsValidId(string id)
    {
        // 等价于 ^[a-z0-9][a-z0-9.-]{1,63}$；手写判定避免每次解析都编译正则。
        if (id.Length is < 2 or > 64)
        {
            return false;
        }

        if (!IsLowerLetterOrDigit(id[0]))
        {
            return false;
        }

        for (var index = 1; index < id.Length; index++)
        {
            var character = id[index];
            if (!IsLowerLetterOrDigit(character) && character != '.' && character != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLowerLetterOrDigit(char character)
    {
        return character is (>= 'a' and <= 'z') or (>= '0' and <= '9');
    }

    private static bool TryResolveEntryAssemblyPath(
        string pluginDirectory,
        string entryAssembly,
        out string resolvedPath,
        out string error)
    {
        resolvedPath = "";
        error = "";

        if (entryAssembly.Length == 0)
        {
            error = "entryAssembly 不能为空。";
            return false;
        }

        if (entryAssembly.Contains("..", StringComparison.Ordinal))
        {
            error = $"entryAssembly 不允许包含 \"..\"：{entryAssembly}";
            return false;
        }

        if (entryAssembly.IndexOfAny(['/', '\\']) >= 0 ||
            Path.IsPathRooted(entryAssembly) ||
            entryAssembly.Contains(':', StringComparison.Ordinal))
        {
            error = $"entryAssembly 只能是插件目录内的文件名，不能包含路径或盘符：{entryAssembly}";
            return false;
        }

        if (entryAssembly.IndexOfAny(InvalidFileNameChars) >= 0)
        {
            error = $"entryAssembly 包含非法文件名字符：{entryAssembly}";
            return false;
        }

        var fileName = Path.GetFileName(entryAssembly);
        if (string.IsNullOrEmpty(fileName) || !string.Equals(fileName, entryAssembly, StringComparison.Ordinal))
        {
            error = $"entryAssembly 只能是插件目录内的文件名：{entryAssembly}";
            return false;
        }

        // 用完整路径前缀（带目录分隔符边界）再次确认目标位于插件目录内，防止漏网的路径穿越。
        var fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pluginDirectory));
        var candidate = Path.GetFullPath(Path.Combine(fullDirectory, entryAssembly));
        var directoryPrefix = fullDirectory + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            error = $"entryAssembly 解析后不在插件目录内：{entryAssembly}";
            return false;
        }

        resolvedPath = candidate;
        return true;
    }

    private static bool TryParseMinHostVersion(string text, out System.Version version)
    {
        version = new System.Version(0, 0);
        if (!System.Version.TryParse(text, out var parsed))
        {
            return false;
        }

        // 只接受 major.minor[.build]：三段以上（Revision 非 -1）与负数段都视为非法。
        if (parsed.Major < 0 || parsed.Minor < 0 || parsed.Build < -1 || parsed.Revision != -1)
        {
            return false;
        }

        version = parsed;
        return true;
    }

    private static string ResolveDirectoryName(string pluginDirectory)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(pluginDirectory);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name;
    }

    private static bool TryReadRequiredString(JsonElement root, string propertyName, out string value, out string error)
    {
        value = "";
        error = "";
        if (!TryGetProperty(root, propertyName, out var element))
        {
            error = $"清单缺少必填字段：{propertyName}";
            return false;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"清单字段 {propertyName} 必须是字符串。";
            return false;
        }

        var raw = element.GetString() ?? "";
        value = raw.Trim();
        if (value.Length == 0)
        {
            error = $"清单字段 {propertyName} 不能为空。";
            return false;
        }

        return true;
    }

    private static bool TryReadOptionalString(JsonElement root, string propertyName, out string value, out string error)
    {
        value = "";
        error = "";
        if (!TryGetProperty(root, propertyName, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"清单字段 {propertyName} 必须是字符串。";
            return false;
        }

        value = (element.GetString() ?? "").Trim();
        return true;
    }

    private static bool TryReadOptionalKeywords(
        JsonElement root,
        string propertyName,
        out IReadOnlyList<string> keywords,
        out string error)
    {
        keywords = Array.Empty<string>();
        error = "";
        if (!TryGetProperty(root, propertyName, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            error = $"清单字段 {propertyName} 必须是字符串数组。";
            return false;
        }

        var values = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                error = $"清单字段 {propertyName} 的所有元素必须是字符串。";
                return false;
            }

            values.Add(item.GetString() ?? "");
        }

        keywords = NormalizeKeywords(values);
        return true;
    }

    private static bool TryReadRequiredInt(JsonElement root, string propertyName, out int value, out string error)
    {
        value = 0;
        error = "";
        if (!TryGetProperty(root, propertyName, out var element))
        {
            error = $"清单缺少必填字段：{propertyName}";
            return false;
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out value))
        {
            error = $"清单字段 {propertyName} 必须是整数。";
            return false;
        }

        return true;
    }

    private static bool TryGetProperty(JsonElement root, string propertyName, out JsonElement element)
    {
        // 清单字段固定使用 camelCase；逐字匹配，避免 "ID" 之类字段被意外接受。
        return root.TryGetProperty(propertyName, out element);
    }
}

/// <summary>
/// 清单解析结果：失败时 <see cref="Status"/> 指出具体原因；字段已解析出的版本类失败仍携带模型供展示。
/// </summary>
internal sealed record ExtensionManifestParseResult(
    ExtensionStatus Status,
    ExtensionManifest? Manifest,
    string? EntryAssemblyPath,
    string? Error)
{
    internal bool IsValid => Status == ExtensionStatus.Loaded;

    internal static ExtensionManifestParseResult Invalid(string error)
    {
        return new ExtensionManifestParseResult(ExtensionStatus.ManifestInvalid, null, null, error);
    }
}
