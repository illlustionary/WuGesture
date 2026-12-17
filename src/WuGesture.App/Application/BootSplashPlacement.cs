namespace WuGesture.App;

/// <summary>
/// 启动动画窗口的尺寸与位置计算：窗口固定在目标屏幕物理边界的正中心，
/// 不依赖主窗口位置/尺寸，也不被任务栏工作区夹紧；拆成纯函数便于单测。
/// </summary>
internal static class BootSplashPlacement
{
    public const float LogoSizeDip = 172f;
    public const float PaddingDip = 20f;
    public const int BaseDpi = 96;

    /// <summary>
    /// 按 DPI 把包含图标与四周留白的 DIP 边长换算成物理像素（四舍五入，半点远离零）。
    /// 非正 DPI 回退到 96，保证结果始终为正且可预测。
    /// </summary>
    public static int GetWindowSide(int dpi)
    {
        var effectiveDpi = dpi > 0 ? dpi : BaseDpi;
        var side = ((double)LogoSizeDip + (PaddingDip * 2)) * effectiveDpi / BaseDpi;
        return Math.Max(1, (int)Math.Round(side, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// 计算启动窗口在 <paramref name="screenBounds"/>（物理像素）上的尺寸与左上角位置。
    /// 居中使用向下取整：剩余奇偶像素固定在右侧/下方，负坐标副屏也稳定；结果不夹紧到工作区。
    /// </summary>
    public static BootSplashLayout Calculate(Rectangle screenBounds, int dpi)
    {
        var side = GetWindowSide(dpi);
        var size = new Size(side, side);
        var x = screenBounds.Left + (int)Math.Floor((screenBounds.Width - side) / 2.0);
        var y = screenBounds.Top + (int)Math.Floor((screenBounds.Height - side) / 2.0);
        return new BootSplashLayout(size, new Point(x, y));
    }
}

internal readonly record struct BootSplashLayout(Size Size, Point Location);
