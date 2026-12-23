namespace WuGesture.App.Updater;

/// <summary>
/// 宿主更新与扩展更新共用的版本号解析与比较规则。解析沿用发行标签规则：trim、可选前导
/// <c>v</c>/<c>V</c>、去除 <c>+</c> 之后的构建元数据、拒绝含 <c>-</c> 的预发布版本，
/// 并使用 <see cref="Version.TryParse(string, out Version)"/>（2-4 段数字）；比较时把缺失的
/// Build/Revision 视为 0 后再严格大于，避免 <c>1.3.10</c> 与 <c>1.3.10.0</c> 被误判为不同版本。
/// </summary>
internal static class AppVersionComparer
{
    internal static bool TryParseVersion(string? tagName, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return false;
        }

        var text = tagName.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        var metadataIndex = text.IndexOf('+');
        if (metadataIndex >= 0)
        {
            text = text[..metadataIndex];
        }

        // Prerelease tags (v1.4.0-beta.1) are not offered as updates.
        if (text.Contains('-'))
        {
            return false;
        }

        return Version.TryParse(text, out version!);
    }

    internal static bool IsNewerVersion(Version current, Version latest)
    {
        return NormalizeVersion(latest) > NormalizeVersion(current);
    }

    private static Version NormalizeVersion(Version version)
    {
        return new Version(
            version.Major,
            version.Minor,
            Math.Max(version.Build, 0),
            Math.Max(version.Revision, 0));
    }
}
