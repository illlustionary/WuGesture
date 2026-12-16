using System.Drawing.Drawing2D;

namespace WuGesture.App;

/// <summary>
/// OSD 图标库：从嵌入的 SVG 资源解析出 <see cref="GraphicsPath"/> 并缓存。
/// 只支持这些图标用到的一小部分 SVG：path（M/L/H/V/C/S/Q/T/A/Z）、line、polyline、
/// polygon、rect、circle、ellipse，以及 fill/stroke/stroke-width/stroke-linecap/
/// stroke-linejoin 的继承。不支持 CSS 选择器、渐变、transform、clipPath 等；
/// 遇到不支持的输入会抛出异常，由调用方回退到内置绘制并记录一次日志。
/// </summary>
internal static class OsdIconLibrary
{
    private const string ResourceSuffix = ".Resources.Osd.";

    // 图标母版按 24×24 视口设计，但高音量最外圈弧线会略微超出右边界。
    // 绘制时按同一图标族的内容包围盒（含描边）缩放，四态切换时大小一致，
    // 四周再保留一点光学边距，避免弧线或圆头描边贴边。
    private const float ContentMarginRatio = 0.08f;
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, OsdIcon?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, RectangleF> FamilyFitBoxes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LoggedFailures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 按音量大小选择图标：静音或 0 为静音图标，1–33 低，34–66 中，其余为高。
    /// 大于 100 的值按高音量处理，不做上限裁剪。
    /// </summary>
    public static string GetVolumeIconName(int value, bool muted)
    {
        if (muted || value <= 0)
        {
            return OsdIconNames.VolumeMute;
        }

        if (value <= 33)
        {
            return OsdIconNames.VolumeLow;
        }

        return value <= 66 ? OsdIconNames.VolumeMedium : OsdIconNames.VolumeHigh;
    }

    /// <summary>
    /// 把指定图标绘制到 <paramref name="bounds"/> 中；资源缺失或解析失败时返回 false。
    /// </summary>
    public static bool TryDraw(Graphics graphics, Rectangle bounds, Color color, string iconName)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return false;
        }

        var icon = GetIcon(iconName);
        if (icon is null)
        {
            return false;
        }

        var source = GetFitBox(GetFamily(iconName), icon);
        var margin = Math.Min(bounds.Width, bounds.Height) * ContentMarginRatio;
        var contentWidth = Math.Max(1f, bounds.Width - (margin * 2f));
        var contentHeight = Math.Max(1f, bounds.Height - (margin * 2f));
        var scale = Math.Min(
            contentWidth / source.Width,
            contentHeight / source.Height);
        var originX = bounds.Left + margin + ((contentWidth - (source.Width * scale)) / 2f);
        var originY = bounds.Top + margin + ((contentHeight - (source.Height * scale)) / 2f);

        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(originX - (source.X * scale), originY - (source.Y * scale));
            graphics.ScaleTransform(scale, scale);
            foreach (var shape in icon.Shapes)
            {
                shape.Draw(graphics, color);
            }
        }
        finally
        {
            graphics.Restore(state);
        }

        return true;
    }

    internal static OsdIcon? GetIcon(string iconName)
    {
        lock (SyncRoot)
        {
            if (Cache.TryGetValue(iconName, out var cached))
            {
                return cached;
            }

            OsdIcon? icon = null;
            try
            {
                icon = LoadIcon(iconName);
            }
            catch (Exception exception)
            {
                LogFailure(iconName, exception.Message, exception);
            }

            Cache[iconName] = icon;
            return icon;
        }
    }

    private static string GetFamily(string iconName)
    {
        var separator = iconName.LastIndexOf('-');
        return separator > 0 ? iconName[..separator] : iconName;
    }

    private static RectangleF GetFitBox(string family, OsdIcon icon)
    {
        lock (SyncRoot)
        {
            if (FamilyFitBoxes.TryGetValue(family, out var cached))
            {
                return cached;
            }

            RectangleF? union = null;
            foreach (var name in GetFamilyIconNames(family))
            {
                var member = GetIcon(name);
                if (member is null)
                {
                    continue;
                }

                union = union is { } current
                    ? RectangleF.Union(current, member.ContentBounds)
                    : member.ContentBounds;
            }

            var result = union ?? icon.ContentBounds;
            if (result.Width <= 0 || result.Height <= 0)
            {
                result = icon.ViewBox;
            }

            FamilyFitBoxes[family] = result;
            return result;
        }
    }

    private static IEnumerable<string> GetFamilyIconNames(string family)
    {
        var assembly = typeof(OsdIconLibrary).Assembly;
        var prefix = family + "-";
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            var suffixIndex = resource.IndexOf(ResourceSuffix, StringComparison.OrdinalIgnoreCase);
            if (suffixIndex < 0 || !resource.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = resource[(suffixIndex + ResourceSuffix.Length)..^4];
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                yield return name;
            }
        }
    }

    private static OsdIcon? LoadIcon(string iconName)
    {
        var assembly = typeof(OsdIconLibrary).Assembly;
        var suffix = ResourceSuffix + iconName + ".svg";
        string? resourceName = null;
        foreach (var candidate in assembly.GetManifestResourceNames())
        {
            if (candidate.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                resourceName = candidate;
                break;
            }
        }

        if (resourceName is null)
        {
            LogFailure(iconName, "找不到嵌入资源。");
            return null;
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            LogFailure(iconName, "无法打开嵌入资源。");
            return null;
        }

        using var reader = new StreamReader(stream);
        return OsdSvgParser.Parse(reader.ReadToEnd());
    }

    private static void LogFailure(string iconName, string message, Exception? exception = null)
    {
        lock (SyncRoot)
        {
            if (!LoggedFailures.Add(iconName))
            {
                return;
            }
        }

        AppLogger.Warning("osd-icon", "load-failed", $"OSD 图标 {iconName} 加载失败：{message}", exception);
    }
}
