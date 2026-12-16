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
