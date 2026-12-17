using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WuGesture.App;

/// <summary>
/// <see cref="MainForm"/> 的自绘标题栏控制器。配置窗口需要让 <c>uiSettings.appearance</c> 的标题栏颜色在
/// Windows 10/11 上一致，而系统只在 build 22000 起提供 <c>DWMWA_CAPTION_COLOR</c>，所以标题栏直接画在
/// 客户区里。
///
/// 窗口保留原生缩放边框：<c>WM_NCCALCSIZE</c> 只把客户区向上扩展到标题栏，左右下边框、缩放热区、
/// 阴影和贴靠动画都不动。标题栏不是子控件，命中测试仍由窗体负责，因此拖动、Aero Snap、双击最大化、
/// 系统菜单和 Windows 11 的最大化按钮贴靠面板都保持原生行为。
///
/// 控制器持有标题栏颜色、字体、悬停/按下状态和鼠标捕获，窗体只转发绘制与窗口消息。
/// </summary>
internal sealed class TitleBarController
{
    private const int WmNcHitTest = 0x0084;
    private const int WmNcActivate = 0x0086;
    private const int WmNcMouseMove = 0x00A0;
    private const int WmNcLButtonDown = 0x00A1;
    private const int WmNcLButtonUp = 0x00A2;
    private const int WmNcLButtonDblClk = 0x00A3;
    private const int WmNcMouseLeave = 0x02A2;
    private const int WmLButtonUp = 0x0202;
    private const int WmCaptureChanged = 0x0215;
    private const int HtCaption = 2;
    private const int HtMinButton = 8;
    private const int HtMaxButton = 9;
    private const int HtTop = 12;
    private const int HtClose = 20;
    private const int SystemMetricCyCaption = 4;
    private const int SystemMetricCySizeFrame = 33;
    private const int SystemMetricCxPaddedBorder = 92;
    private const uint TrackMouseEventLeaf = 0x00000002;
    private const uint TrackMouseEventNonClient = 0x00000010;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    /// <summary>
    /// <c>DWMWA_COLOR_NONE</c> (0xFFFFFFFE) tells DWM to suppress the Windows 11 window border.
    /// </summary>
    private const int DwmwaColorNone = unchecked((int)0xFFFFFFFE);
    private const string GlyphFontFamily = "Segoe MDL2 Assets";
    private const string MinimizeGlyph = "\uE921";
    private const string MaximizeGlyph = "\uE922";
    private const string RestoreGlyph = "\uE923";
    private const string CloseGlyph = "\uE8BB";

    private static readonly Color CloseButtonHoverColor = Color.FromArgb(196, 43, 28);
    private static readonly Color FallbackTitleBarColor = Color.FromArgb(27, 34, 43);
    private static readonly Color FallbackTitleBarTextColor = Color.FromArgb(237, 242, 247);

    private readonly MainForm owner;
    private Panel? contentHost;
    private Color titleBarColor = FallbackTitleBarColor;
    private Color titleBarTextColor = FallbackTitleBarTextColor;
    private bool useDarkTitleBar = true;
    private bool isTitleBarActive = true;
    private bool isHidden;
    private TitleBarButton hoveredTitleBarButton = TitleBarButton.None;
    private TitleBarButton pressedTitleBarButton = TitleBarButton.None;
    private Font? titleBarFont;
    private Font? titleBarGlyphFont;

    public TitleBarController(MainForm owner)
    {
        this.owner = owner;
    }

    /// <summary>当前标题栏底色；内容宿主创建时用它做首次绘制，避免露出白底。</summary>
    public Color CaptionColor => titleBarColor;

    private int TitleBarHeight => TitleBarLayout.Scale(TitleBarLayout.LogicalHeight, owner.DeviceDpi);

    /// <summary>标题栏当前是否被隐藏；隐藏时客户区从窗口顶部铺满，不响应任何标题栏交互。</summary>
    public bool IsHidden => isHidden;

    /// <summary>内容宿主顶部需要让出的高度；隐藏时为 0，让 WebView 页面铺满窗口。</summary>
    private int EffectiveHeight => isHidden ? 0 : TitleBarHeight;

    /// <summary>记录 WebView 宿主面板，让标题栏配色变化时同步其底色。</summary>
    public void AttachContentHost(Panel host)
    {
        contentHost = host;
        host.BackColor = titleBarColor;
    }

    public void ApplyTheme(Color captionColor, Color textColor, bool useDarkPalette)
    {
        titleBarColor = captionColor;
        titleBarTextColor = textColor;
        useDarkTitleBar = useDarkPalette;
        if (contentHost is not null)
        {
            contentHost.BackColor = captionColor;
        }

        ApplyDwmBorderColor(captionColor, textColor);
        Invalidate();
    }

    /// <summary>
    /// 切换标题栏的隐藏状态。隐藏后整条标题栏消失、不保留拖动区或窗口按钮，由页面铺满整个客户区；
    /// 切换时清理悬停/按下状态、刷新顶部内边距（布局）并重绘。
    /// </summary>
    public void ApplyHidden(bool hidden)
    {
        if (isHidden == hidden)
        {
            return;
        }

        isHidden = hidden;
        hoveredTitleBarButton = TitleBarButton.None;
        if (pressedTitleBarButton != TitleBarButton.None)
        {
            pressedTitleBarButton = TitleBarButton.None;
            _ = ReleaseCapture();
        }

        ApplyMetrics();
        owner.PerformLayout();
    }

    public void ApplyMetrics()
    {
        var height = EffectiveHeight;
        if (owner.Padding.Top != height)
        {
            owner.Padding = new Padding(owner.Padding.Left, height, owner.Padding.Right, owner.Padding.Bottom);
        }

        var fontFamily = owner.Font?.FontFamily ?? SystemFonts.MessageBoxFont?.FontFamily;
        titleBarFont?.Dispose();
        titleBarFont = fontFamily is null ? null : new Font(fontFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);
        titleBarGlyphFont?.Dispose();
        titleBarGlyphFont = CreateGlyphFont();
        Invalidate();
    }

    /// <summary>重绘标题栏整条区域；窗口尚未创建或正在销毁时忽略。</summary>
    public void Invalidate()
    {
        if (isHidden || EffectiveHeight <= 0 || owner.IsDisposed || owner.Disposing || !owner.IsHandleCreated)
        {
            return;
        }

        owner.Invalidate(new Rectangle(0, 0, owner.ClientSize.Width, EffectiveHeight));
    }

    /// <summary>把整条标题栏画进离屏缓冲，避免悬停切换时背景与图标分帧合成导致闪烁。</summary>
    public void Paint(Graphics graphics)
    {
        if (isHidden)
        {
            return;
        }

        var width = owner.ClientSize.Width;
        var height = EffectiveHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var textColor = EffectiveTextColor;
        using (var background = new SolidBrush(titleBarColor))
        {
            graphics.FillRectangle(background, 0, 0, width, height);
        }

        var dpi = owner.DeviceDpi;
        var iconBounds = TitleBarLayout.GetIconBounds(height, dpi);
        if (owner.Icon is not null && iconBounds.Width > 0)
        {
            var previousMode = graphics.InterpolationMode;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawIcon(owner.Icon, iconBounds);
            graphics.InterpolationMode = previousMode;
        }

        if (titleBarFont is not null)
        {
            TextRenderer.DrawText(
                graphics,
                owner.Text,
                titleBarFont,
                TitleBarLayout.GetTextBounds(width, height, dpi),
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        PaintButton(graphics, TitleBarButton.Minimize, MinimizeGlyph);
        PaintButton(graphics, TitleBarButton.Maximize, NativeMethods.IsZoomed(owner.Handle) ? RestoreGlyph : MaximizeGlyph);
        PaintButton(graphics, TitleBarButton.Close, CloseGlyph);
    }

    /// <summary>
    /// 在窗体已经跑完标准 <c>WM_NCCALCSIZE</c> 处理后，把客户区顶边扩展到标题栏下沿。
    /// 最大化窗口已经外扩到边框之外，只需去掉标题栏高度；普通窗口还要吞掉顶部边框。
    /// </summary>
    public void AdjustClientArea(ref Message message)
    {
        var parameters = Marshal.PtrToStructure<NCCALCSIZE_PARAMS>(message.LParam);
        var dpi = GetDpiForWindow(owner.Handle);
        var captionHeight = GetSystemMetricsForDpi(SystemMetricCyCaption, dpi);
        var topFrame = GetSystemMetricsForDpi(SystemMetricCySizeFrame, dpi) +
            GetSystemMetricsForDpi(SystemMetricCxPaddedBorder, dpi);

        parameters.rgrc0.Top -= NativeMethods.IsZoomed(owner.Handle) ? captionHeight : captionHeight + topFrame;
        Marshal.StructureToPtr(parameters, message.LParam, false);
        message.Result = IntPtr.Zero;
    }

    /// <summary>
    /// 处理标题栏相关的窗口消息。返回 false 表示消息未消费，窗体应继续交给 <c>base.WndProc</c>。
    /// </summary>
    public bool TryHandleMessage(ref Message message)
    {
        if (isHidden)
        {
            // Hidden title bar: do not intercept hit testing or caption mouse messages. The base form
            // handles the client area and the native resize borders; Alt+Space, Alt+F4 and Win+Arrow
            // still work because the window keeps its normal style.
            return false;
        }

        switch (message.Msg)
        {
            case WmNcHitTest:
                var hitCode = HitTestTitleBar(ref message);
                if (hitCode != 0)
                {
                    message.Result = hitCode;
                    return true;
                }

                return false;
            case WmNcMouseMove:
                TrackNonClientMouseLeave();
                UpdateHover(owner.PointToClient(GetScreenPoint(message.LParam)));
                return false;
            case WmNcMouseLeave:
                SetHover(TitleBarButton.None);
                return false;
            case WmNcLButtonDown:
            case WmNcLButtonDblClk:
                // Pressing a caption button only arms it; the action runs on the matching button release.
                return BeginButtonPress(owner.PointToClient(GetScreenPoint(message.LParam)));
            case WmNcLButtonUp:
                return CompleteButtonPress(owner.PointToClient(GetScreenPoint(message.LParam)));
            case WmLButtonUp:
                // With the mouse captured, a release that drifted off the title bar arrives as a client message.
                // Its coordinates are client based, so they need no conversion.
                return CompleteButtonPress(GetScreenPoint(message.LParam));
            case WmCaptureChanged:
                pressedTitleBarButton = TitleBarButton.None;
                return false;
            case WmNcActivate:
                var isActive = message.WParam != IntPtr.Zero;
                if (isTitleBarActive != isActive)
                {
                    isTitleBarActive = isActive;
                    Invalidate();
                }

                return false;
        }

        return false;
    }

    public void Dispose()
    {
        titleBarFont?.Dispose();
        titleBarFont = null;
        titleBarGlyphFont?.Dispose();
        titleBarGlyphFont = null;
    }

    /// <summary>
    /// Removes the Windows 11 one pixel window border (<c>DWMWA_BORDER_COLOR = DWMWA_COLOR_NONE</c>) so the
    /// custom title bar and the web page reach the window edge cleanly; Windows 10 ignores the attribute.
    /// Caption/text colours are still set for compatibility with the native caption toolbar.
    /// </summary>
    private void ApplyDwmBorderColor(Color captionColor, Color textColor)
    {
        if (!owner.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            return;
        }

        var noBorder = DwmwaColorNone;
        var nativeCaptionColor = ColorTranslator.ToWin32(captionColor);
        var nativeTextColor = ColorTranslator.ToWin32(textColor);
        _ = DwmSetWindowAttribute(owner.Handle, DwmwaBorderColor, ref noBorder, sizeof(int));
        _ = DwmSetWindowAttribute(owner.Handle, DwmwaCaptionColor, ref nativeCaptionColor, sizeof(int));
        _ = DwmSetWindowAttribute(owner.Handle, DwmwaTextColor, ref nativeTextColor, sizeof(int));
    }

    private static Font? CreateGlyphFont()
    {
        try
        {
            return new Font(GlyphFontFamily, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void PaintButton(Graphics graphics, TitleBarButton button, string glyph)
    {
        var bounds = TitleBarLayout.GetButtonBounds(owner.ClientSize.Width, TitleBarHeight, owner.DeviceDpi, button);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var isHovered = isTitleBarActive && hoveredTitleBarButton == button;
        if (isHovered)
        {
            using var hover = new SolidBrush(
                button == TitleBarButton.Close
                    ? CloseButtonHoverColor
                    : Blend(titleBarColor, titleBarTextColor, useDarkTitleBar ? 0.16f : 0.1f));
            graphics.FillRectangle(hover, bounds);
        }

        if (titleBarGlyphFont is null)
        {
            return;
        }

        var glyphColor = isHovered && button == TitleBarButton.Close ? Color.White : EffectiveTextColor;
        TextRenderer.DrawText(
            graphics,
            glyph,
            titleBarGlyphFont,
            bounds,
            glyphColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPadding);
    }

    private Color EffectiveTextColor =>
        isTitleBarActive ? titleBarTextColor : Blend(titleBarColor, titleBarTextColor, 0.55f);

    private static Color Blend(Color background, Color foreground, float amount)
    {
        var ratio = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            background.A,
            (int)Math.Round(background.R + (foreground.R - background.R) * ratio),
            (int)Math.Round(background.G + (foreground.G - background.G) * ratio),
            (int)Math.Round(background.B + (foreground.B - background.B) * ratio));
    }

    private void UpdateHover(Point clientPoint)
    {
        SetHover(TitleBarLayout.HitTestButton(owner.ClientSize.Width, TitleBarHeight, owner.DeviceDpi, clientPoint));
    }

    private void SetHover(TitleBarButton button)
    {
        if (hoveredTitleBarButton == button)
        {
            return;
        }

        var previous = hoveredTitleBarButton;
        hoveredTitleBarButton = button;

        // Only the two buttons whose highlight changed need a repaint. Invalidating the whole strip on every
        // crossing made the caption redraw while the pointer moved across the window buttons.
        InvalidateButtons(previous, button);
    }

    private void InvalidateButtons(TitleBarButton first, TitleBarButton second)
    {
        if (owner.IsDisposed || owner.Disposing || !owner.IsHandleCreated)
        {
            return;
        }

        var region = GetButtonBounds(first);
        var secondBounds = GetButtonBounds(second);
        if (!secondBounds.IsEmpty)
        {
            region = region.IsEmpty ? secondBounds : Rectangle.Union(region, secondBounds);
        }

        if (region.IsEmpty)
        {
            return;
        }

        owner.Invalidate(Rectangle.Inflate(region, 1, 1));
    }

    private Rectangle GetButtonBounds(TitleBarButton button)
    {
        if (button == TitleBarButton.None)
        {
            return Rectangle.Empty;
        }

        var bounds = TitleBarLayout.GetButtonBounds(owner.ClientSize.Width, TitleBarHeight, owner.DeviceDpi, button);
        return bounds.Width <= 0 || bounds.Height <= 0 ? Rectangle.Empty : bounds;
    }

    /// <summary>
    /// <c>WM_NCMOUSELEAVE</c> is only posted after an explicit <c>TrackMouseEvent</c> request, so ask for it on
    /// every non-client move; otherwise a hovered button stays highlighted after the pointer leaves the window.
    /// </summary>
    private void TrackNonClientMouseLeave()
    {
        var track = new TrackMouseEventData
        {
            Size = Marshal.SizeOf<TrackMouseEventData>(),
            Flags = TrackMouseEventLeaf | TrackMouseEventNonClient,
            Window = owner.Handle
        };
        _ = TrackMouseEvent(ref track);
    }

    private int HitTestTitleBar(ref Message message)
    {
        var clientPoint = owner.PointToClient(GetScreenPoint(message.LParam));
        var height = TitleBarHeight;
        if (clientPoint.X < 0 || clientPoint.Y < 0 ||
            clientPoint.X >= owner.ClientSize.Width || clientPoint.Y >= height)
        {
            return 0;
        }

        var button = TitleBarLayout.HitTestButton(owner.ClientSize.Width, height, owner.DeviceDpi, clientPoint);
        if (button != TitleBarButton.None)
        {
            return button switch
            {
                TitleBarButton.Minimize => HtMinButton,
                TitleBarButton.Maximize => HtMaxButton,
                _ => HtClose
            };
        }

        // The native top frame is gone after WM_NCCALCSIZE, so the top edge keeps its own resize strip.
        if (!NativeMethods.IsZoomed(owner.Handle) &&
            clientPoint.Y < TitleBarLayout.Scale(TitleBarLayout.LogicalResizeEdge, owner.DeviceDpi))
        {
            return HtTop;
        }

        return HtCaption;
    }

    /// <summary>
    /// Remembers which title-bar button the pointer went down on. Nothing happens on press: the caption
    /// buttons only fire when the pointer is released while still over the same button, like native ones.
    /// </summary>
    private bool BeginButtonPress(Point clientPoint)
    {
        var button = HitTestButton(clientPoint);
        if (button == TitleBarButton.None)
        {
            return false;
        }

        pressedTitleBarButton = button;
        _ = SetCapture(owner.Handle);
        return true;
    }

    private bool CompleteButtonPress(Point clientPoint)
    {
        var pressed = pressedTitleBarButton;
        if (pressed == TitleBarButton.None)
        {
            return false;
        }

        pressedTitleBarButton = TitleBarButton.None;
        _ = ReleaseCapture();
        if (HitTestButton(clientPoint) != pressed)
        {
            return true;
        }

        SetHover(TitleBarButton.None);
        switch (pressed)
        {
            case TitleBarButton.Minimize:
                owner.MinimizeWindow();
                break;
            case TitleBarButton.Maximize:
                owner.WindowState = owner.WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal
                    : FormWindowState.Maximized;
                break;
            case TitleBarButton.Close:
                owner.Close();
                break;
        }

        return true;
    }

    private TitleBarButton HitTestButton(Point clientPoint)
    {
        return TitleBarLayout.HitTestButton(owner.ClientSize.Width, TitleBarHeight, owner.DeviceDpi, clientPoint);
    }

    private static Point GetScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(
            unchecked((short)(value & 0xFFFF)),
            unchecked((short)((value >> 16) & 0xFFFF)));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NCCALCSIZE_PARAMS
    {
        public NativeRectangle rgrc0;
        public NativeRectangle rgrc1;
        public NativeRectangle rgrc2;
        public IntPtr lppos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouseEventData
    {
        public int Size;
        public uint Flags;
        public IntPtr Window;
        public uint HoverTime;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool TrackMouseEvent(ref TrackMouseEventData track);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCapture(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);
}
