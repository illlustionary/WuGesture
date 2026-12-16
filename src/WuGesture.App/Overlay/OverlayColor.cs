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
}
