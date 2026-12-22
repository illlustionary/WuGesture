using System.Drawing;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 手势阈值按显示器 DPI 缩放：阈值以逻辑单位（96 DPI 下的 DIP）定义，低级鼠标钩子给出的是
/// 物理像素坐标，因此需要用光标所在显示器的 effective DPI / 96 把逻辑阈值换算为物理像素。
/// </summary>
internal static class GestureDpiScale
{
    public const double MinimumScale = 0.5;
    public const double MaximumScale = 4.0;
    private const double BaseDpi = 96.0;
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    public static double FromDpi(int dpi)
    {
        return dpi <= 0
            ? 1.0
            : Math.Clamp(dpi / BaseDpi, MinimumScale, MaximumScale);
    }

    /// <summary>
    /// 把外部传入的缩放置信为 [0.5, 4.0] 内的合法值；非法或非正值统一回退到 1.0。
    /// </summary>
    public static double Normalize(double scale)
    {
        return double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0
            ? 1.0
            : Math.Clamp(scale, MinimumScale, MaximumScale);
    }

    /// <summary>
    /// 读取光标所在显示器的 effective DPI 缩放；没有显示器、查询失败或系统缺少导出时回退到 1.0。
    /// 每次手势开始调用一次即可，不做缓存，以便跨显示器或缩放变更后立即生效。
    /// </summary>
    public static double GetForPoint(Point location)
    {
        try
        {
            var monitor = MonitorFromPoint(
                new NativePoint { X = location.X, Y = location.Y },
                MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero)
            {
                return 1.0;
            }

            if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out var dpiX, out _) != 0)
            {
                return 1.0;
            }

            return FromDpi(unchecked((int)dpiX));
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return 1.0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
