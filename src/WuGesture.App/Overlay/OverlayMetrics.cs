using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 外部浮层的预设尺寸、圆角、居中定位、字体创建与手势方向符号。尺寸单位为 DIP，渲染器按 DPI 缩放。
/// </summary>
internal static class OverlayMetrics
{
    public const int ClassicWidth = 260;
    public const int ClassicHeight = 120;
    public const int ClassicCornerRadius = 20;

    /// <summary>classic 顶部内容行与底部进度条行之间的纵向行间距（DIP）：0–48，默认 24 保持原布局。</summary>
    public const int ClassicRowGapMin = 0;
    public const int ClassicRowGapMax = 48;
    public const int ClassicRowGapDefault = 24;

    /// <summary>classic 布局基准（DIP/u）：顶行 top 16、行高 52、进度条高 4、底部最小留白 8。</summary>
    public const float ClassicRowTop = 16f;
    public const float ClassicRowHeight = 52f;
    public const float ClassicTrackHeight = 4f;
    public const float ClassicBottomMinMargin = 8f;

    /// <summary>OSD 文字/图标缩放百分比契约范围（25–400，默认 100）。</summary>
    public const int LevelOsdTextScaleMin = 25;
    public const int LevelOsdTextScaleMax = 400;
    public const int LevelOsdTextScaleDefault = 100;
    public const int LevelOsdIconScaleMin = 25;
    public const int LevelOsdIconScaleMax = 400;
    public const int LevelOsdIconScaleDefault = 100;

    /// <summary>渲染/预览时的实际生效缩放上限（150%）：配置值与滑块保留 25–400，超出部分收敛以避免溢出重叠。</summary>
    public const int LevelOsdRenderScaleMax = 150;

    /// <summary>OSD 卡片外阴影扩散范围契约范围（DIP，0–32，默认 0）。</summary>
    public const int LevelOsdShadowSpreadMin = 0;
    public const int LevelOsdShadowSpreadMax = 32;
    public const int LevelOsdShadowSpreadDefault = 0;

    /// <summary>OSD 卡片外阴影模糊半径契约范围（DIP，0–64，默认 29）。</summary>
    public const int LevelOsdShadowBlurMin = 0;
    public const int LevelOsdShadowBlurMax = 64;
    public const int LevelOsdShadowBlurDefault = 29;

    /// <summary>OSD 卡片外阴影不透明度契约范围（百分比，0–100，默认 20）。</summary>
    public const int LevelOsdShadowOpacityMin = 0;
    public const int LevelOsdShadowOpacityMax = 100;
    public const int LevelOsdShadowOpacityDefault = 20;

    /// <summary>OSD 卡片外阴影偏移契约范围（DIP，-32–32；默认 X 0 / Y 7）。</summary>
    public const int LevelOsdShadowOffsetMin = -32;
    public const int LevelOsdShadowOffsetMax = 32;

    public const int ExpressiveWidth = 292;
    public const int ExpressiveHeight = 156;
    public const int ExpressiveCornerRadius = 28;

    public const int SegmentedWidth = 184;
    public const int SegmentedHeight = 144;
    public const int SegmentedCornerRadius = 28;

    public const int MinimalWidth = 312;
    public const int MinimalHeight = 54;

    public const int FluentWidth = 320;
    public const int FluentHeight = 64;
    public const int FluentCornerRadius = 14;

    public const int RingWidth = 168;
    public const int RingHeight = 168;
    public const int RingCornerRadius = 40;

    public const int HintClassicHeight = 64;
    public const int HintClassicCornerRadius = 16;
    public const int HintExpressiveHeight = 88;
    public const int HintExpressiveCornerRadius = 32;
    public const int HintFluentHeight = 48;
    public const int HintFluentCornerRadius = 8;
    public const int HintMinimalHeight = 56;
    public const int HintMinimalCornerRadius = 28;

    public static (int Width, int Height) GetLevelOsdPreset(OverlayCardStyle style)
    {
        return style switch
        {
            OverlayCardStyle.Expressive => (ExpressiveWidth, ExpressiveHeight),
            OverlayCardStyle.Fluent => (FluentWidth, FluentHeight),
            OverlayCardStyle.Minimal => (MinimalWidth, MinimalHeight),
            OverlayCardStyle.Segmented => (SegmentedWidth, SegmentedHeight),
            OverlayCardStyle.Ring => (RingWidth, RingHeight),
            _ => (ClassicWidth, ClassicHeight)
        };
    }

    public static int GetLevelOsdPresetCornerRadius(OverlayCardStyle style)
    {
        return style switch
        {
            OverlayCardStyle.Expressive => ExpressiveCornerRadius,
            OverlayCardStyle.Fluent => FluentCornerRadius,
            OverlayCardStyle.Minimal => MinimalHeight / 2,
            OverlayCardStyle.Segmented => SegmentedCornerRadius,
            OverlayCardStyle.Ring => RingCornerRadius,
            _ => ClassicCornerRadius
        };
    }

    public static (int Height, int CornerRadius) GetGestureHintPreset(OverlayCardStyle style)
    {
        return style switch
        {
            OverlayCardStyle.Expressive => (HintExpressiveHeight, HintExpressiveCornerRadius),
            OverlayCardStyle.Fluent => (HintFluentHeight, HintFluentCornerRadius),
            OverlayCardStyle.Minimal => (HintMinimalHeight, HintMinimalCornerRadius),
            // 极简分段与环形进度仅用于音量/亮度 OSD；手势提示回退经典单行预设。
            OverlayCardStyle.Segmented or OverlayCardStyle.Ring => (HintClassicHeight, HintClassicCornerRadius),
            _ => (HintClassicHeight, HintClassicCornerRadius)
        };
    }

    /// <summary>按工作区居中放置浮层并夹紧到工作区内，返回相对屏幕边界的局部矩形。</summary>
    public static Rectangle ComputeCenteredBounds(
        Rectangle screenBounds,
        Rectangle workArea,
        int width,
        int height,
        int offsetX,
        int offsetY)
    {
        var x = workArea.Left + ((workArea.Width - width) / 2) + offsetX;
        var y = workArea.Top + ((workArea.Height - height) / 2) + offsetY;
        var maxX = Math.Max(workArea.Left, workArea.Right - width);
        var maxY = Math.Max(workArea.Top, workArea.Bottom - height);
        x = Math.Clamp(x, workArea.Left, maxX);
        y = Math.Clamp(y, workArea.Top, maxY);
        return new Rectangle(x - screenBounds.Left, y - screenBounds.Top, width, height);
    }

    /// <summary>
    /// 解析浮层圆角：关闭跟随预设时使用自定义值（含 0 直角）并按短边一半夹取避免路径自交；
    /// 跟随预设时极简胶囊取半高，其余造型取预设半径并按 DPI 缩放。
    /// </summary>
    public static float ResolveCornerRadius(
        Rectangle bounds,
        OverlayCardStyle style,
        bool cornerRadiusFollowPreset,
        float customCornerRadius,
        int presetCornerRadius,
        float dpiScale)
    {
        if (!cornerRadiusFollowPreset)
        {
            return Math.Min(customCornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
        }

        if (style == OverlayCardStyle.Minimal)
        {
            return bounds.Height / 2f;
        }

        return presetCornerRadius * dpiScale;
    }

    /// <summary>以像素字号创建浮层字体；族名缺失时回退 Segoe UI Semibold，字体不可用时回退 Segoe UI。</summary>
    public static Font CreateOverlayFont(string? familyName, float pixelSize, FontStyle style)
    {
        var resolvedFamily = string.IsNullOrWhiteSpace(familyName) ? "Segoe UI Semibold" : familyName.Trim();
        var resolvedSize = Math.Max(8f, pixelSize);

        try
        {
            return new Font(resolvedFamily, resolvedSize, style, GraphicsUnit.Pixel);
        }
        catch
        {
            return new Font("Segoe UI", resolvedSize, style, GraphicsUnit.Pixel);
        }
    }

    public static string ToDirectionSymbols(IReadOnlyList<GestureDirection>? pattern)
    {
        if (pattern is null || pattern.Count == 0)
        {
            return "";
        }

        var builder = new System.Text.StringBuilder(pattern.Count * 2);
        foreach (var direction in pattern)
        {
            builder.Append(direction switch
            {
                GestureDirection.Up => "↑",
                GestureDirection.UpRight => "↗",
                GestureDirection.Right => "→",
                GestureDirection.DownRight => "↘",
                GestureDirection.Down => "↓",
                GestureDirection.DownLeft => "↙",
                GestureDirection.Left => "←",
                GestureDirection.UpLeft => "↖",
                _ => ""
            });
        }

        return builder.ToString();
    }
}
