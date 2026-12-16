using System.Drawing;

namespace WuGesture.App;

/// <summary>
/// 覆盖层共用的颜色与透明度换算：
/// <see cref="ClampOpacity"/> 把 0–100 的配置值换算成 0–255 的 alpha；
/// <see cref="ApplyOpacity"/> 用换算后的 alpha 覆盖颜色；
/// <see cref="WithConfiguredOpacity"/> 在当前颜色自带 alpha 的基础上按配置百分比缩放，
/// 供音量/亮度 OSD 把半透明基色再乘上用户配置的不透明度。
/// </summary>
internal static class OverlayColor
{
    public static Color ApplyOpacity(Color color, byte opacity)
    {
        return Color.FromArgb(opacity, color.R, color.G, color.B);
    }

    public static byte ClampOpacity(int value)
    {
        var scaled = (int)Math.Round(value * 255d / 100d);
        return (byte)Math.Max(0, Math.Min(255, scaled));
    }

    public static Color WithConfiguredOpacity(Color color, int configuredOpacity)
    {
        var configuredAlpha = Math.Clamp(configuredOpacity, 0, 100) / 100d;
        var alpha = (int)Math.Round(color.A * configuredAlpha);
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    /// <summary>按比例把 <paramref name="from"/> 混向 <paramref name="to"/>（默认不透明），用于从单一强调色派生容器色。</summary>
    public static Color Mix(Color from, Color to, double amount)
    {
        var clamped = Math.Clamp(amount, 0d, 1d);
        return Color.FromArgb(
            255,
            (int)Math.Round(from.R + ((to.R - from.R) * clamped)),
            (int)Math.Round(from.G + ((to.G - from.G) * clamped)),
            (int)Math.Round(from.B + ((to.B - from.B) * clamped)));
    }

    /// <summary>按比例保留 <paramref name="color"/> 自带的 alpha，用于派生次要文字色。</summary>
    public static Color WithAlphaRatio(Color color, double ratio)
    {
        return Color.FromArgb(
            (int)Math.Round(color.A * Math.Clamp(ratio, 0d, 1d)),
            color.R,
            color.G,
            color.B);
    }
}
