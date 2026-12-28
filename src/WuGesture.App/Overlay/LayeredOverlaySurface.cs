using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WuGesture.App;

/// <summary>
/// 分层覆盖窗口的 DIB 后台缓冲：持有屏幕 DC、内存 DC、32 位 DIB 和用于绘制的
/// <see cref="Graphics"/>，负责整窗/脏矩形 Present 以及资源释放。
/// <see cref="MouseTrailForm"/> 只负责窗口外观、渲染编排和失败上报。
/// </summary>
internal sealed class LayeredOverlaySurface : IDisposable
{
    private readonly Size bufferSize;
    private readonly Rectangle screenBounds;
    private readonly IntPtr screenDc;
    private readonly IntPtr memDc;
    private readonly IntPtr dibSection;
    private readonly IntPtr oldBitmap;

    public LayeredOverlaySurface(Size bufferSize, Rectangle screenBounds)
    {
        this.bufferSize = bufferSize;
        this.screenBounds = screenBounds;

        screenDc = NativeMethods.GetDC(IntPtr.Zero);
        memDc = NativeMethods.CreateCompatibleDC(screenDc);
        dibSection = CreateDibSection(memDc, bufferSize);
        oldBitmap = NativeMethods.SelectObject(memDc, dibSection);
        Graphics = Graphics.FromHdc(memDc);
        Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Graphics.CompositingMode = CompositingMode.SourceOver;
        Graphics.CompositingQuality = CompositingQuality.HighSpeed;
        Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Graphics.Clear(Color.Transparent);
    }

    public Graphics Graphics { get; }

    /// <summary>
    /// 把内存 DC 的指定区域合成到分层窗口。整窗更新走 <c>UpdateLayeredWindow</c>，
    /// 局部更新走 <c>UpdateLayeredWindowIndirect</c> 的脏矩形路径。
    /// 失败时返回 false，并带出 Win32 错误码与实际调用的 API 名称。
    /// </summary>
    public unsafe bool TryPresent(IntPtr window, Rectangle dirtyRect, bool fullWindow, out int errorCode, out string operation)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            dirtyRect = new Rectangle(0, 0, bufferSize.Width, bufferSize.Height);
        }

        var dstPoint = new Point(screenBounds.Left, screenBounds.Top);
        var srcPoint = new Point(0, 0);
        var size = new Size(bufferSize.Width, bufferSize.Height);
        var blend = new NativeMethods.BlendFunction
        {
            BlendOp = NativeMethods.AcSrcOver,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = NativeMethods.AcSrcAlpha
        };

        if (fullWindow)
        {
            operation = "UpdateLayeredWindow";
            var succeeded = NativeMethods.UpdateLayeredWindow(
                window,
                screenDc,
                ref dstPoint,
                ref size,
                memDc,
                ref srcPoint,
                0,
                ref blend,
                NativeMethods.UlwAlpha);
            errorCode = succeeded ? 0 : Marshal.GetLastWin32Error();
            return succeeded;
        }

        operation = "UpdateLayeredWindowIndirect";
        var dirty = new NativeRect(dirtyRect.Left, dirtyRect.Top, dirtyRect.Right, dirtyRect.Bottom);
        var updateInfo = new UpdateLayeredWindowInfo
        {
            Size = (uint)Marshal.SizeOf<UpdateLayeredWindowInfo>(),
            DestinationDc = screenDc,
            SourceDc = memDc,
            ColorKey = 0,
            Flags = NativeMethods.UlwAlpha,
            Dirty = &dirty,
            DestinationPoint = &dstPoint,
            WindowSize = &size,
            SourcePoint = &srcPoint,
            Blend = &blend
        };

        var presented = UpdateLayeredWindowIndirect(window, ref updateInfo);
        errorCode = presented ? 0 : Marshal.GetLastWin32Error();
        return presented;
    }

    public void Dispose()
    {
        Graphics.Dispose();
        NativeMethods.SelectObject(memDc, oldBitmap);
        NativeMethods.DeleteObject(dibSection);
        NativeMethods.DeleteDC(memDc);
        _ = NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
    }

    private static IntPtr CreateDibSection(IntPtr hdc, Size size)
    {
        var bmi = new BitmapInfo();
        bmi.Header.Size = (uint)Marshal.SizeOf<BitmapInfoHeader>();
        bmi.Header.Width = size.Width;
        bmi.Header.Height = -size.Height;
        bmi.Header.Planes = 1;
        bmi.Header.BitCount = 32;
        bmi.Header.Compression = 0;

        var bits = IntPtr.Zero;
        var handle = CreateDIBSection(hdc, ref bmi, 0, out bits, IntPtr.Zero, 0);
        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Failed to create DIB section: {Marshal.GetLastWin32Error()}");
        }

        return handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeRect(int left, int top, int right, int bottom)
    {
        public readonly int Left = left;
        public readonly int Top = top;
        public readonly int Right = right;
        public readonly int Bottom = bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct UpdateLayeredWindowInfo
    {
        public uint Size;
        public IntPtr DestinationDc;
        public Point* DestinationPoint;
        public Size* WindowSize;
        public IntPtr SourceDc;
        public Point* SourcePoint;
        public int ColorKey;
        public NativeMethods.BlendFunction* Blend;
        public int Flags;
        public NativeRect* Dirty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(
        IntPtr hdc,
        ref BitmapInfo pbmi,
        uint usage,
        out IntPtr ppvBits,
        IntPtr hSection,
        uint offset);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindowIndirect(
        IntPtr hwnd,
        ref UpdateLayeredWindowInfo updateInfo);
}
