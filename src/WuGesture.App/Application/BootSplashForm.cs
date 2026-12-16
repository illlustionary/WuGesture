using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WuGesture.App;

/// <summary>
/// 无边框、逐像素透明的启动动画窗口：WebView2 需要重建时浮在主窗口中央播放 WuGesture 图标的入场动画，
/// 界面真正画好之后淡出关闭。
/// </summary>
/// <remarks>
/// 窗口带 <c>WS_EX_LAYERED</c>，内容通过 <c>UpdateLayeredWindow</c> 直接推送到屏幕，
/// 因此可以做出真正的圆角透明边缘，而不是 <c>TransparencyKey</c> 那种锯齿色键。
/// 同时带 <c>WS_EX_NOACTIVATE</c>/<c>WS_EX_TOOLWINDOW</c>/<c>WS_EX_TRANSPARENT</c>：不抢焦点、不吃鼠标、
/// 不进任务栏和 Alt+Tab。播放动画期间主窗口是隐藏的，所以这里不设 Owner 而是自己置顶（<see cref="Form.TopMost"/>），
/// 否则挂在隐藏的父窗口下会跟着一起看不见。
/// </remarks>
internal sealed class BootSplashForm : Form
{
    private const float LogoSizeDip = 172f;
    private const float PaddingDip = 20f;
    private const double RingStartMs = 100;
    private const double RingDurationMs = 620;
    private const double LetterStartMs = 300;
    private const double LetterDurationMs = 640;
    private const double AccentStartMs = 760;
    private const double AccentStaggerMs = 60;
    private const double AccentDurationMs = 300;
    private const double IdleSweepPeriodMs = 1800;
    private const int FrameIntervalMs = 15;

    private readonly Form ownerForm;
    private readonly float dipScale;
    private readonly Bitmap canvas;
    private readonly System.Windows.Forms.Timer frameTimer;
    private readonly Stopwatch clock = new();
    private readonly TaskCompletionSource introCompletion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource closedCompletion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private double fadeStartedAtMs = -1;
    private bool dismissRequested;
    private bool isClosing;

    public BootSplashForm(Form ownerForm)
    {
        this.ownerForm = ownerForm;
        dipScale = ownerForm.DeviceDpi / 96f;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = AppIdentity.DisplayName;
        // 动画期间主窗口是隐藏的，这个窗口必须自己保持在其它窗口之上，否则会被已经打开的程序盖住。
        TopMost = true;

        var side = Math.Max(1, (int)Math.Round((LogoSizeDip + (PaddingDip * 2)) * dipScale));
        canvas = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        Size = new Size(side, side);
        UpdatePlacement();

        frameTimer = new System.Windows.Forms.Timer
        {
            Interval = FrameIntervalMs
        };
        frameTimer.Tick += OnFrameTick;
    }

    /// <summary>入场动画播完（或窗口提前关闭）后完成，调用方据此再切换到主窗口。</summary>
    public Task IntroCompleted => introCompletion.Task;

    /// <summary>淡出结束、窗口真正关闭后完成。</summary>
    public Task ClosedCompleted => closedCompletion.Task;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            // WsExTransparent 让点击直接穿透动画：它只是盖在屏幕上的一层画面，不该吃掉任何输入。
            parameters.ExStyle |= NativeMethods.WsExLayered |
                NativeMethods.WsExToolWindow |
                NativeMethods.WsExNoActivate |
                NativeMethods.WsExTransparent;
            return parameters;
        }
    }

    /// <summary>等入场动画播完再淡出，不会把动画从中间切断。</summary>
    public void BeginDismiss()
    {
        if (isClosing || IsDisposed)
        {
            return;
        }

        dismissRequested = true;
    }

    /// <summary>立刻关闭，用于窗口被收进托盘或程序退出这类不需要收尾动画的场景。</summary>
    public void CloseImmediately()
    {
        if (isClosing || IsDisposed)
        {
            return;
        }

        isClosing = true;
        frameTimer.Stop();
        Close();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // 时钟从窗口真正出现时开始，保证入场动画不会被 Show 之前的初始化吃掉一截。
        clock.Restart();
        frameTimer.Start();
        Render();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        isClosing = true;
        frameTimer.Stop();
        // 提前关闭（收进托盘、程序退出）时也要放行等待方，避免收尾逻辑永远挂着。
        introCompletion.TrySetResult();
        closedCompletion.TrySetResult();
        base.OnFormClosed(e);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // 分层窗口的内容完全由 UpdateLayeredWindow 提供，不需要 WinForms 绘制背景。
    }

    private void OnFrameTick(object? sender, EventArgs e) => Render();

    private void Render()
    {
        if (isClosing || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        var elapsed = clock.Elapsed.TotalMilliseconds;
        if (elapsed >= BootSplashAnimation.IntroDurationMs)
        {
            introCompletion.TrySetResult();
        }

        if (dismissRequested && fadeStartedAtMs < 0 && elapsed >= BootSplashAnimation.IntroDurationMs)
        {
            fadeStartedAtMs = elapsed;
        }

        var fade = BootSplashAnimation.FadeProgress(elapsed, fadeStartedAtMs);
        var easedFade = BootSplashAnimation.EaseInOutCubic(fade);
        var opacity = 1 - easedFade;
        var scale = 1 + (BootSplashAnimation.FadeScaleGrowth * easedFade);

        UpdatePlacement();
        using (var graphics = Graphics.FromImage(canvas))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(Color.Transparent);
            DrawLogo(graphics, elapsed, opacity, scale);
        }

        if (!PushToWindow())
        {
            // 系统拒绝分层窗口更新时直接关掉，避免留下一个看不见的空窗。
            CloseImmediately();
            return;
        }

        if (fade >= 1)
        {
            CloseImmediately();
        }
    }

    private void DrawLogo(Graphics graphics, double elapsed, double opacity, double scale)
    {
        var idle = elapsed - BootSplashAnimation.IntroDurationMs;
        // 入场结束后有一层极轻微的呼吸，幅度小到任何时刻淡出都不会显得被"切断"。
        if (idle > 0)
        {
            scale *= 1 + (0.008 * Math.Sin(idle / 900 * Math.PI * 2));
        }

        var pixelsPerUnit = (float)(LogoSizeDip * dipScale / BootSplashLogo.ViewBoxSize * scale);
        var alpha = (float)Math.Clamp(opacity, 0, 1);
        graphics.TranslateTransform(canvas.Width / 2f, canvas.Height / 2f);
        graphics.ScaleTransform(pixelsPerUnit, pixelsPerUnit);
        graphics.TranslateTransform(-BootSplashLogo.CircleCenter, -BootSplashLogo.CircleCenter);

        var radius = BootSplashLogo.CircleRadius;
        var discBounds = new RectangleF(
            BootSplashLogo.CircleCenter - radius,
            BootSplashLogo.CircleCenter - radius,
            radius * 2,
            radius * 2);

        // 1. 白色圆盘淡入。
        var discAlpha = alpha * (float)BootSplashAnimation.EaseOutCubic(
            BootSplashAnimation.Progress(elapsed, 0, 300));
        if (discAlpha > 0.01f)
        {
            using var discBrush = new SolidBrush(WithAlpha(Color.White, discAlpha));
            graphics.FillEllipse(discBrush, discBounds);
        }

        // 2. 圆环从 12 点方向顺时针"画"出来。
        var ringSweep = 360f * (float)BootSplashAnimation.EaseInOutCubic(
            BootSplashAnimation.Progress(elapsed, RingStartMs, RingDurationMs));
        if (ringSweep > 0.2f && alpha > 0.01f)
        {
            using var ringPen = new Pen(WithAlpha(BootSplashLogo.Ink, alpha), BootSplashLogo.CircleStrokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            graphics.DrawArc(ringPen, discBounds, -90f, ringSweep);
        }

        // 3. Wu 字母从左到右被"写"出来，笔尖带一点金色。
        var letterProgress = BootSplashAnimation.EaseInOutCubic(
            BootSplashAnimation.Progress(elapsed, LetterStartMs, LetterDurationMs));
        if (letterProgress > 0 && alpha > 0.01f)
        {
            var letterBounds = BootSplashLogo.LetterBounds;
            var writeEdge = letterBounds.Left + (letterBounds.Width * (float)letterProgress);
            var clip = new RectangleF(0, letterBounds.Top - 20, writeEdge, letterBounds.Height + 40);
            var state = graphics.Save();
            graphics.SetClip(clip);
            using (var inkBrush = new SolidBrush(WithAlpha(BootSplashLogo.Ink, alpha)))
            {
                graphics.FillPath(inkBrush, BootSplashLogo.Letter);
            }

            graphics.Restore(state);

            if (letterProgress < 0.999)
            {
                var nibAlpha = alpha * 0.65f * (float)Math.Sin(Math.PI * letterProgress);
                using var nibBrush = new SolidBrush(WithAlpha(BootSplashLogo.Accent, nibAlpha));
                graphics.FillRectangle(nibBrush, writeEdge - 3, letterBounds.Top, 6, letterBounds.Height);
            }
        }

        // 4. 三个金色三角错峰弹出。
        for (var index = 0; index < BootSplashLogo.Accents.Length; index++)
        {
            var start = AccentStartMs + (index * AccentStaggerMs);
            var progress = BootSplashAnimation.Progress(elapsed, start, AccentDurationMs);
            if (progress <= 0 || alpha <= 0.01f)
            {
                continue;
            }

            var grow = (float)BootSplashAnimation.EaseOutBack(progress);
            var accentAlpha = alpha * (float)BootSplashAnimation.EaseOutCubic(Math.Min(1, progress * 1.6));
            var center = BootSplashLogo.AccentCenters[index];
            var state = graphics.Save();
            graphics.TranslateTransform(center.X, center.Y);
            graphics.ScaleTransform(grow, grow);
            graphics.TranslateTransform(-center.X, -center.Y);
            using (var accentBrush = new SolidBrush(WithAlpha(BootSplashLogo.Accent, accentAlpha)))
            {
                graphics.FillPath(accentBrush, BootSplashLogo.Accents[index]);
            }

            graphics.Restore(state);
        }

        // 5. 等待期间沿圆环慢慢扫过的金色高光，提示还在加载但不会打断入场动画。
        if (idle > 0 && alpha > 0.01f)
        {
            var sweep = (float)(idle / IdleSweepPeriodMs % 1) * 360f;
            using var sweepPen = new Pen(WithAlpha(BootSplashLogo.Accent, alpha * 0.9f), BootSplashLogo.CircleStrokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            graphics.DrawArc(sweepPen, discBounds, -90f + sweep, 34f);
        }
    }

    /// <summary>把动画窗口对齐到主窗口中央；窗口太小或跑到屏幕外时夹回工作区。</summary>
    private void UpdatePlacement()
    {
        if (ownerForm.IsDisposed || !ownerForm.IsHandleCreated)
        {
            return;
        }

        var screen = Screen.FromControl(ownerForm);
        var anchor = ownerForm.WindowState == FormWindowState.Minimized ? screen.WorkingArea : ownerForm.Bounds;
        var workArea = screen.WorkingArea;
        var x = anchor.Left + ((anchor.Width - Width) / 2);
        var y = anchor.Top + ((anchor.Height - Height) / 2);
        x = Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - Width));
        y = Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Height));
        var location = new Point(x, y);
        if (Location != location)
        {
            Location = location;
        }
    }

    private bool PushToWindow()
    {
        var screenDc = NativeMethods.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            return false;
        }

        var memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
        if (memoryDc == IntPtr.Zero)
        {
            _ = NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            return false;
        }

        var bitmapHandle = IntPtr.Zero;
        var previousObject = IntPtr.Zero;
        try
        {
            bitmapHandle = canvas.GetHbitmap(Color.FromArgb(0));
            previousObject = NativeMethods.SelectObject(memoryDc, bitmapHandle);
            var size = new Size(canvas.Width, canvas.Height);
            var source = new Point(0, 0);
            var destination = new Point(Left, Top);
            var blend = new NativeMethods.BlendFunction
            {
                BlendOp = NativeMethods.AcSrcOver,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AcSrcAlpha
            };

            var updated = NativeMethods.UpdateLayeredWindow(
                Handle,
                screenDc,
                ref destination,
                ref size,
                memoryDc,
                ref source,
                0,
                ref blend,
                NativeMethods.UlwAlpha);
            if (!updated)
            {
                AppLogger.Warning(
                    "BootSplash",
                    "layered-update-failed",
                    $"Unable to paint the startup animation (error {Marshal.GetLastWin32Error()}).");
            }

            return updated;
        }
        finally
        {
            if (previousObject != IntPtr.Zero)
            {
                NativeMethods.SelectObject(memoryDc, previousObject);
            }

            if (bitmapHandle != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(bitmapHandle);
            }

            NativeMethods.DeleteDC(memoryDc);
            _ = NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static Color WithAlpha(Color color, float alpha) =>
        Color.FromArgb((int)Math.Clamp(alpha * 255f, 0f, 255f), color);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            frameTimer.Tick -= OnFrameTick;
            frameTimer.Dispose();
            canvas.Dispose();
        }

        base.Dispose(disposing);
    }

    private static class NativeMethods
    {
        public const int WsExLayered = 0x80000;
        public const int WsExToolWindow = 0x80;
        public const int WsExTransparent = 0x20;
        public const int WsExNoActivate = 0x8000000;
        public const int UlwAlpha = 0x2;
        public const byte AcSrcOver = 0x00;
        public const byte AcSrcAlpha = 0x01;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref Point pptDst,
            ref Size psize,
            IntPtr hdcSrc,
            ref Point pptSrc,
            int crKey,
            ref BlendFunction pblend,
            int dwFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BlendFunction
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }
    }
}
