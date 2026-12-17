using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 外部浮层的预设尺寸、圆角与手势方向符号。尺寸单位为 DIP，渲染器按 DPI 缩放。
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

    public const int ExpressiveWidth = 240;
    public const int ExpressiveHeight = 220;
    public const int ExpressiveCornerRadius = 32;

    public const int MinimalWidth = 300;
    public const int MinimalHeight = 64;

    public const int FluentWidth = 300;
    public const int FluentHeight = 56;
    public const int FluentCornerRadius = 8;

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
            _ => (HintClassicHeight, HintClassicCornerRadius)
        };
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
