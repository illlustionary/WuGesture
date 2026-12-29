using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class MouseTrailForm : Form
{
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const int GwlExStyle = -20;
    private const int WmNcHitTest = 0x0084;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmCaptureChanged = 0x0215;
    private const int HtTransparent = -1;
    private const int HtClient = 1;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const int SurfaceIdleReleaseTimeoutMilliseconds = 60_000;
    private static readonly IntPtr HwndTopMost = new(-1);

    private readonly Size bufferSize;
    private readonly MouseTrailRenderer trailRenderer;
    private readonly GestureHintRenderer hintRenderer;
    private readonly LevelOsdRenderer levelOsdRenderer;
    private readonly System.Windows.Forms.Timer surfaceIdleTimer;
    private LayeredOverlaySurface? surface;
    private Rectangle screenBounds;
    private bool presentationFailureReported;
    private bool topMostFailureReported;
    private OverlayPositioningSession? positioningSession;
    private OverlayPositioningInputHook? positioningInputHook;

    public event EventHandler? PresentationFailed;

    /// <summary>
    /// 拖拽定位的阶段变化（开始/移动/完成/取消），由宿主转发给 WebView 并决定是否落盘。
    /// </summary>
    internal event EventHandler<OverlayPositioningChangedEventArgs>? PositioningChanged;

    /// <summary>
    /// Raised when Windows reports a new DPI for the overlay. The cached back buffer and the cached
    /// virtual-screen origin no longer match the desktop at that point; the owner rebuilds the overlay
    /// instead of trying to resize a layered surface in place.
    /// </summary>
    public event EventHandler? ScreenGeometryChanged;

    public MouseTrailForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Location = SystemInformation.VirtualScreen.Location;
        Bounds = SystemInformation.VirtualScreen;
        screenBounds = SystemInformation.VirtualScreen;
        bufferSize = screenBounds.Size;

        var dpiFactor = Math.Max(1f, DeviceDpi / 96f);
        trailRenderer = new MouseTrailRenderer(dpiFactor);
        hintRenderer = new GestureHintRenderer(() => _ = RedrawGestureHint(), ExpireGestureHint, dpiFactor);
        levelOsdRenderer = new LevelOsdRenderer(() => _ = RedrawLevelOsd(), ExpireLevelOsd, dpiFactor);

        // 全屏 DIB 缓冲不在构造时创建，改由 EnsureSurface() 在首次真正需要绘制/测量/显示时按需分配。
        surfaceIdleTimer = new System.Windows.Forms.Timer();
        surfaceIdleTimer.Tick += OnSurfaceIdleTimerTick;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var createParams = base.CreateParams;
            createParams.ExStyle |= WsExNoActivate | WsExToolWindow | WsExTransparent | WsExLayered;
            return createParams;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ScreenGeometryChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmNcHitTest)
        {
            if (positioningSession is { IsActive: true } session)
            {
                m.Result = new IntPtr(session.Contains(ParseScreenPoint(m.LParam)) ? HtClient : HtTransparent);
                return;
            }

            m.Result = new IntPtr(HtTransparent);
            return;
        }

        if (positioningSession is { IsActive: true })
        {
            switch (m.Msg)
            {
                case WmLButtonDown:
                    HandlePositioningLeftButtonDown(ParseClientToScreenPoint(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;
                case WmMouseMove:
                    ApplyPositioningDrag(ParseClientToScreenPoint(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;
                case WmLButtonUp:
                    HandlePositioningLeftButtonUp(ParseClientToScreenPoint(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;
                case WmRButtonDown:
                    HandlePositioningRightButtonDown(ParseClientToScreenPoint(m.LParam));
                    m.Result = IntPtr.Zero;
                    return;
                case WmCaptureChanged:
                    HandlePositioningCaptureChanged();
                    break;
            }
        }

        base.WndProc(ref m);
    }

    public void Preload()
    {
        if (IsDisposed)
        {
            return;
        }

        _ = Handle;
    }

    /// <summary>手势开始时预热覆盖层缓冲：缓冲已被空闲释放时重新创建，未释放时为空操作。</summary>
    internal void WarmUpSurface()
    {
        if (IsDisposed || surface is not null)
        {
            return;
        }

        _ = EnsureSurface();
    }

    public void ApplySettings(MouseTrailUiSettings? settings)
    {
        hintRenderer.ResetOpacity();
        trailRenderer.ApplySettings(settings, Math.Max(1f, DeviceDpi / 96f));
        if (Visible)
        {
            RedrawOverlay();
        }
    }

    public void ApplyOverlayAppearance(AppearanceUiSettings? settings)
    {
        hintRenderer.ApplyAppearance(settings);
        levelOsdRenderer.ApplyAppearance(settings);
        if (Visible)
        {
            RedrawOverlay();
        }
    }

    public void ApplyHintSettings(GestureHintUiSettings? settings)
    {
        hintRenderer.ApplySettings(settings);
        if (Visible)
        {
            RedrawOverlay();
        }
    }

    public void ApplyLevelOsdSettings(LevelOsdUiSettings? settings)
    {
        levelOsdRenderer.ApplySettings(settings);
        if (Visible)
        {
            RedrawOverlay();
            HideOverlayIfEmpty();
        }
    }

    internal bool IsOverlayPositioningActive => positioningSession is { IsActive: true };

    /// <summary>
    /// 进入全屏拖拽定位模式：在工作区内显示目标浮层的预览，仅预览卡片接收鼠标输入，
    /// 其他区域与平时一样保持点击穿透；松手提交、Esc 取消、点击其它浮层入口时由宿主结束。
    /// </summary>
    internal bool BeginOverlayPositioning(OverlayPositionTarget target, int offsetX, int offsetY, out string error)
    {
        error = "";
        if (IsDisposed)
        {
            error = "覆盖层已释放。";
            return false;
        }

        Preload();
        if (!IsHandleCreated)
        {
            error = "覆盖层尚未创建。";
            return false;
        }

        if (positioningSession is not null)
        {
            EndOverlayPositioning(OverlayPositioningEndKind.Canceled);
        }

        try
        {
            var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            var currentSurface = EnsureSurface();
            var overlaySize = target switch
            {
                OverlayPositionTarget.Volume =>
                    levelOsdRenderer.ComputePreviewBounds(
                        screenBounds,
                        workArea,
                        offsetX,
                        offsetY,
                        LevelOsdKind.Volume).Size,
                OverlayPositionTarget.Brightness =>
                    levelOsdRenderer.ComputePreviewBounds(
                        screenBounds,
                        workArea,
                        offsetX,
                        offsetY,
                        LevelOsdKind.Brightness).Size,
                _ => hintRenderer.ResolvePreviewBounds(currentSurface.Graphics, screenBounds, workArea, offsetX, offsetY).Size
            };
            var session = OverlayPositioningSession.Begin(target, workArea, overlaySize, offsetX, offsetY);
            positioningSession = session;
            SetTransparentStyle(transparent: false);
            InstallInputHook();
            ShowOverlay();
            RedrawOverlay(GetPositioningDirtyRect(session.Bounds));
            RaisePositioningChanged(new OverlayPositioningUpdate(
                target,
                OverlayPositioningPhase.Started,
                session.OffsetX,
                session.OffsetY));
            return true;
        }
        catch (Exception exception)
        {
            positioningSession = null;
            UninstallInputHook();
            SetTransparentStyle(transparent: true);
            error = exception.Message;
            AppLogger.Warning("MouseTrailForm", "overlay-positioning-start-failed", "Unable to start overlay positioning.", exception);
            return false;
        }
    }

    /// <summary>结束定位并保留当前偏移（松手、设置页“完成定位”）。</summary>
    internal void CompleteOverlayPositioning()
    {
        EndOverlayPositioning(OverlayPositioningEndKind.Completed);
    }

    /// <summary>取消定位并还原到开始时的偏移（Esc、右键、捕获意外丢失）。</summary>
    internal void CancelOverlayPositioning()
    {
        EndOverlayPositioning(OverlayPositioningEndKind.Canceled);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (trailRenderer.SetHighlighted(highlighted) && Visible)
        {
            RedrawOverlay();
        }
    }

    public void ShowGestureHint(string ruleName, Point anchor, bool autoHide, string? gesturePath = null)
    {
        if (IsDisposed)
        {
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = hintRenderer.GetBounds(currentSurface.Graphics, screenBounds);
        hintRenderer.Show(ruleName, anchor, autoHide, gesturePath);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
        if (!Visible)
        {
            ShowOverlay();
        }

        RedrawOverlay(dirtyRect);
    }

    public void ShowDirectionGestureHint(string directionSymbols, Point anchor)
    {
        ShowUnmatchedGestureHint(new UnmatchedGestureHintContent(directionSymbols, IsEasterEggPhrase: false), anchor);
    }

    /// <summary>显示未匹配方向预览：方向数 ≤ 20 为方向箭头，超过 20 为内部彩蛋短语。</summary>
    internal void ShowUnmatchedGestureHint(UnmatchedGestureHintContent content, Point anchor)
    {
        if (IsDisposed || string.IsNullOrEmpty(content.Text))
        {
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = hintRenderer.GetBounds(currentSurface.Graphics, screenBounds);
        hintRenderer.ShowUnmatchedHint(content, anchor);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
        if (!Visible)
        {
            ShowOverlay();
        }

        RedrawOverlay(dirtyRect);
    }

    public bool TryExtendGestureHint()
    {
        if (IsDisposed)
        {
            return false;
        }

        return hintRenderer.TryExtendAutoHide();
    }

    internal OverlayRenderTiming CompletePathWithHint(string ruleName, Point anchor, string? gesturePath = null)
    {
        if (IsDisposed)
        {
            return OverlayRenderTiming.Empty;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = trailRenderer.GetBounds(bufferSize);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
        trailRenderer.Reset();
        hintRenderer.Show(ruleName, anchor, autoHide: true, gesturePath);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
        if (!Visible)
        {
            ShowOverlay();
        }

        return RedrawOverlay(dirtyRect);
    }

    public void ClearGestureHint()
    {
        if (IsDisposed || !hintRenderer.HasHint)
        {
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = hintRenderer.GetBounds(currentSurface.Graphics, screenBounds);
        if (!hintRenderer.Clear())
        {
            return;
        }

        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
    }

    public void EndPath()
    {
        if (IsDisposed)
        {
            return;
        }

        if (!trailRenderer.IsTracking && !hintRenderer.HasHint)
        {
            HideOverlayIfEmpty();
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = trailRenderer.GetBounds(bufferSize);
        // 未匹配方向预览在松手/取消时立即清除，不等待提示的显示/淡出时长；其他提示（边缘点击、滚轮命中）
        // 仍按原有逻辑进入自动隐藏，由调用方后续的完成/识别流程接管。
        if (hintRenderer.IsDirectionSymbolsHint)
        {
            dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
            hintRenderer.Clear();
        }

        trailRenderer.Reset();
        RedrawOverlay(dirtyRect);
        if (hintRenderer.HasHint)
        {
            hintRenderer.ScheduleAutoHide();
            return;
        }

        HideOverlayIfEmpty();
    }

    internal TrailFrameTiming ShowPath(IReadOnlyList<Point> points, GestureMouseButton button)
    {
        if (IsDisposed || points.Count < 2)
        {
            HideTrail();
            return TrailFrameTiming.Empty;
        }

        var startedAt = Stopwatch.GetTimestamp();
        var currentSurface = EnsureSurface();
        Rectangle? dirtyRect = null;
        if (hintRenderer.IsTiming)
        {
            dirtyRect = hintRenderer.GetBounds(currentSurface.Graphics, screenBounds);
            hintRenderer.Clear();
        }

        var isNewPath = !trailRenderer.IsTracking;
        if (isNewPath || !Visible)
        {
            ShowOverlay();
        }
        var preparedAt = Stopwatch.GetTimestamp();

        if (isNewPath)
        {
            trailRenderer.StartPath();
        }

        var startIndex = isNewPath ? 0 : points.Count - 1;
        for (var index = startIndex; index < points.Count; index++)
        {
            var nextDirtyRect = trailRenderer.AppendPoint(currentSurface.Graphics, ToLocalPoint(points[index]), bufferSize);
            if (nextDirtyRect is not null)
            {
                dirtyRect = dirtyRect is null ? nextDirtyRect : Union(dirtyRect.Value, nextDirtyRect.Value);
            }
        }

        var drawnAt = Stopwatch.GetTimestamp();
        var overlayTiming = OverlayRenderTiming.Empty;
        if (dirtyRect is not null)
        {
            overlayTiming = RedrawOverlay(dirtyRect.Value);
        }

        return new TrailFrameTiming(
            Stopwatch.GetElapsedTime(startedAt, preparedAt).TotalMilliseconds,
            Stopwatch.GetElapsedTime(preparedAt, drawnAt).TotalMilliseconds + overlayTiming.DrawMilliseconds,
            overlayTiming.PresentMilliseconds,
            overlayTiming.IsPresented);
    }

    public void HideTrail()
    {
        if (IsDisposed)
        {
            return;
        }

        if (!trailRenderer.IsTracking && !hintRenderer.HasHint)
        {
            HideOverlayIfEmpty();
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = Union(
            trailRenderer.GetBounds(bufferSize),
            hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
        hintRenderer.Clear();
        trailRenderer.Reset();
        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
    }

    internal void ShowLevelOsd(LevelOsdRequest request)
    {
        if (IsDisposed)
        {
            return;
        }

        var dirtyRect = levelOsdRenderer.GetDirtyBounds(screenBounds);
        if (!levelOsdRenderer.Show(request))
        {
            HideOverlayIfEmpty();
            return;
        }

        dirtyRect = Union(dirtyRect, levelOsdRenderer.GetDirtyBounds(screenBounds));

        if (!Visible)
        {
            ShowOverlay();
        }

        RedrawOverlay(dirtyRect);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            surfaceIdleTimer.Stop();
            surfaceIdleTimer.Tick -= OnSurfaceIdleTimerTick;
            surfaceIdleTimer.Dispose();
            positioningSession = null;
            UninstallInputHook();
            hintRenderer.Dispose();
            levelOsdRenderer.Dispose();
            trailRenderer.Dispose();
            surface?.Dispose();
            surface = null;
        }

        base.Dispose(disposing);
    }

    private void HandlePositioningLeftButtonDown(Point screenPoint)
    {
        if (positioningSession is not { IsActive: true } session)
        {
            return;
        }

        if (session.TryBeginDrag(screenPoint))
        {
            Capture = true;
        }
    }

    private void HandlePositioningLeftButtonUp(Point screenPoint)
    {
        if (positioningSession is not { IsActive: true } session || !session.IsDragging)
        {
            return;
        }

        ApplyPositioningDrag(screenPoint);
        // 结束路径会先清空会话再释放捕获，避免 WM_CAPTURECHANGED 把本次完成当成取消。
        CompleteOverlayPositioning();
    }

    private void HandlePositioningRightButtonDown(Point screenPoint)
    {
        if (positioningSession is { IsActive: true } session && session.Contains(screenPoint))
        {
            EndOverlayPositioning(OverlayPositioningEndKind.Canceled);
        }
    }

    private void HandlePositioningCaptureChanged()
    {
        if (positioningSession is { IsActive: true, IsDragging: true })
        {
            EndOverlayPositioning(OverlayPositioningEndKind.Canceled);
        }
    }

    private void ApplyPositioningDrag(Point screenPoint)
    {
        if (positioningSession is not { IsActive: true, IsDragging: true } session)
        {
            return;
        }

        var previousDirty = GetPositioningDirtyRect(session.Bounds);
        if (!session.DragTo(screenPoint))
        {
            return;
        }

        var dirtyRect = Union(previousDirty, GetPositioningDirtyRect(session.Bounds));
        RedrawOverlay(dirtyRect);
        RaisePositioningChanged(new OverlayPositioningUpdate(
            session.Target,
            OverlayPositioningPhase.Moved,
            session.OffsetX,
            session.OffsetY));
    }

    private void EndOverlayPositioning(OverlayPositioningEndKind kind)
    {
        if (positioningSession is not { IsActive: true } session)
        {
            return;
        }

        var dirtyRect = GetPositioningDirtyRect(session.Bounds);
        var result = kind == OverlayPositioningEndKind.Canceled ? session.Cancel() : session.Complete();
        positioningSession = null;
        if (Capture)
        {
            Capture = false;
        }

        UninstallInputHook();
        SetTransparentStyle(transparent: true);
        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
        RaisePositioningChanged(new OverlayPositioningUpdate(
            result.Target,
            kind == OverlayPositioningEndKind.Canceled ? OverlayPositioningPhase.Canceled : OverlayPositioningPhase.Ended,
            result.OffsetX,
            result.OffsetY));
    }

    private void DrawPositioningPreview(Graphics graphics)
    {
        if (positioningSession is not { IsActive: true } session)
        {
            return;
        }

        var localBounds = session.Bounds;
        localBounds.Offset(-screenBounds.Left, -screenBounds.Top);
        switch (session.Target)
        {
            case OverlayPositionTarget.Volume:
                levelOsdRenderer.RenderPreview(graphics, localBounds, LevelOsdKind.Volume, 72);
                break;
            case OverlayPositionTarget.Brightness:
                levelOsdRenderer.RenderPreview(graphics, localBounds, LevelOsdKind.Brightness, 62);
                break;
            default:
                hintRenderer.RenderPreview(graphics, localBounds);
                break;
        }
    }

    private Rectangle GetPositioningDirtyRect(Rectangle screenRect)
    {
        var local = screenRect;
        local.Offset(-screenBounds.Left, -screenBounds.Top);
        var padding = 2;
        if (positioningSession is { } session)
        {
            padding = session.Target switch
            {
                OverlayPositionTarget.Volume => Math.Max(padding, levelOsdRenderer.GetShadowPadding(LevelOsdKind.Volume)),
                OverlayPositionTarget.Brightness => Math.Max(padding, levelOsdRenderer.GetShadowPadding(LevelOsdKind.Brightness)),
                _ => padding
            };
        }

        return Rectangle.Inflate(local, padding, padding);
    }

    private static Point ParseScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(unchecked((short)(value & 0xFFFF)), unchecked((short)((value >> 16) & 0xFFFF)));
    }

    private Point ParseClientToScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        var x = unchecked((short)(value & 0xFFFF));
        var y = unchecked((short)((value >> 16) & 0xFFFF));
        return new Point(screenBounds.Left + x, screenBounds.Top + y);
    }

    private void SetTransparentStyle(bool transparent)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        var style = GetWindowLongPtr(Handle, GwlExStyle).ToInt64();
        var updated = transparent
            ? style | WsExTransparent
            : style & ~WsExTransparent;
        if (updated != style)
        {
            _ = SetWindowLongPtr(Handle, GwlExStyle, new IntPtr(updated));
        }
    }

    private void InstallInputHook()
    {
        if (positioningInputHook is not null)
        {
            return;
        }

        try
        {
            var hook = new OverlayPositioningInputHook();
            hook.Start(
                () => PostInputAction(CancelOverlayPositioning),
                point => positioningSession is { IsActive: true } session && session.Contains(point),
                () => PostInputAction(CancelOverlayPositioning));
            positioningInputHook = hook;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "MouseTrailForm",
                "overlay-positioning-hook-failed",
                "Unable to install the overlay positioning input hook.",
                exception);
        }
    }

    private void PostInputAction(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            // 钩子回调里只投递通知；结束定位会卸载钩子和释放捕获，放到消息队列里执行更安全。
            BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // 覆盖层正在销毁，忽略这一次输入。
        }
    }

    private void UninstallInputHook()
    {
        positioningInputHook?.Dispose();
        positioningInputHook = null;
    }

    private void RaisePositioningChanged(OverlayPositioningUpdate update)
    {
        PositioningChanged?.Invoke(this, new OverlayPositioningChangedEventArgs(update));
    }

    private OverlayRenderTiming RedrawOverlay(Rectangle? dirtyRect = null)
    {
        if (IsDisposed)
        {
            return OverlayRenderTiming.Empty;
        }

        var startedAt = Stopwatch.GetTimestamp();
        if (dirtyRect is { } dirty)
        {
            dirty.Intersect(new Rectangle(Point.Empty, bufferSize));
            if (dirty.Width <= 0 || dirty.Height <= 0)
            {
                return OverlayRenderTiming.Empty;
            }

            var currentSurface = EnsureSurface();
            var graphics = currentSurface.Graphics;
            var previousMode = graphics.CompositingMode;
            graphics.CompositingMode = CompositingMode.SourceCopy;
            using (var clearBrush = new SolidBrush(Color.Transparent))
            {
                graphics.FillRectangle(clearBrush, dirty);
            }

            graphics.CompositingMode = previousMode;
            var state = graphics.Save();
            graphics.SetClip(dirty);
            trailRenderer.Draw(graphics);
            hintRenderer.Draw(graphics, screenBounds);
            levelOsdRenderer.Draw(graphics, screenBounds);
            DrawPositioningPreview(graphics);
            graphics.Restore(state);
            var drawnAt = Stopwatch.GetTimestamp();
            var isPresented = Present(currentSurface, dirty);
            var presentedAt = Stopwatch.GetTimestamp();
            return new OverlayRenderTiming(
                Stopwatch.GetElapsedTime(startedAt, drawnAt).TotalMilliseconds,
                Stopwatch.GetElapsedTime(drawnAt, presentedAt).TotalMilliseconds,
                dirty,
                isPresented);
        }

        var fullSurface = EnsureSurface();
        var fullGraphics = fullSurface.Graphics;
        fullGraphics.Clear(Color.Transparent);
        trailRenderer.Draw(fullGraphics);
        hintRenderer.Draw(fullGraphics, screenBounds);
        levelOsdRenderer.Draw(fullGraphics, screenBounds);
        DrawPositioningPreview(fullGraphics);
        var fullDrawnAt = Stopwatch.GetTimestamp();

        if (Visible)
        {
            var isPresented = Present(fullSurface, new Rectangle(Point.Empty, bufferSize), fullWindow: true);
            return new OverlayRenderTiming(
                Stopwatch.GetElapsedTime(startedAt, fullDrawnAt).TotalMilliseconds,
                Stopwatch.GetElapsedTime(fullDrawnAt).TotalMilliseconds,
                new Rectangle(Point.Empty, bufferSize),
                isPresented);
        }

        return new OverlayRenderTiming(
            Stopwatch.GetElapsedTime(startedAt, fullDrawnAt).TotalMilliseconds,
            Stopwatch.GetElapsedTime(fullDrawnAt).TotalMilliseconds,
            new Rectangle(Point.Empty, bufferSize),
            false);
    }

    private static Rectangle? Union(Rectangle? first, Rectangle? second)
    {
        if (first is null)
        {
            return second;
        }

        if (second is null)
        {
            return first;
        }

        return Rectangle.Union(first.Value, second.Value);
    }

    private bool Present(LayeredOverlaySurface currentSurface, Rectangle dirtyRect, bool fullWindow = false)
    {
        var succeeded = currentSurface.TryPresent(Handle, dirtyRect, fullWindow, out var errorCode, out var operation);
        return ReportPresentationResult(succeeded, errorCode, operation, dirtyRect);
    }

    private bool ReportPresentationResult(bool succeeded, int errorCode, string operation, Rectangle dirtyRect)
    {
        if (succeeded)
        {
            presentationFailureReported = false;
            return true;
        }

        if (!presentationFailureReported)
        {
            presentationFailureReported = true;
            AppLogger.Warning(
                "MouseTrailForm",
                "layered-window-present-failed",
                $"{operation} failed. Error: {errorCode}; handle: 0x{Handle.ToInt64():X}; visible: {Visible}; cachedScreen: {screenBounds}; currentScreen: {SystemInformation.VirtualScreen}; dirty: {dirtyRect}.");
            PresentationFailed?.Invoke(this, EventArgs.Empty);
        }

        return false;
    }

    private PointF ToLocalPoint(Point point)
    {
        return new PointF(point.X - screenBounds.Left, point.Y - screenBounds.Top);
    }

    private void ExpireGestureHint()
    {
        if (IsDisposed || !hintRenderer.HasHint)
        {
            return;
        }

        var currentSurface = EnsureSurface();
        var dirtyRect = hintRenderer.GetBounds(currentSurface.Graphics, screenBounds);
        if (!hintRenderer.Clear())
        {
            return;
        }

        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
    }

    private void ExpireLevelOsd()
    {
        if (IsDisposed)
        {
            return;
        }

        var dirtyRect = levelOsdRenderer.GetDirtyBounds(screenBounds);
        if (!levelOsdRenderer.Clear())
        {
            return;
        }

        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
    }

    private OverlayRenderTiming RedrawGestureHint()
    {
        if (IsDisposed || !hintRenderer.HasHint)
        {
            return OverlayRenderTiming.Empty;
        }

        var currentSurface = EnsureSurface();
        return RedrawOverlay(hintRenderer.GetBounds(currentSurface.Graphics, screenBounds));
    }

    private OverlayRenderTiming RedrawLevelOsd()
    {
        if (IsDisposed || !levelOsdRenderer.HasOsd)
        {
            return OverlayRenderTiming.Empty;
        }

        return RedrawOverlay(levelOsdRenderer.GetDirtyBounds(screenBounds));
    }

    /// <summary>
    /// Shows the overlay for new content and re-inserts it at the top of the topmost band.
    /// A window that becomes topmost after ours was created (for example an app launched right
    /// after an update) would otherwise cover the overlay until the window is recreated: the
    /// overlay is never activated, so it cannot float back up on its own.
    /// </summary>
    private void ShowOverlay()
    {
        if (IsDisposed)
        {
            return;
        }

        surfaceIdleTimer.Stop();
        if (!Visible)
        {
            Show();
        }

        EnsureTopMost();
    }

    private void EnsureTopMost()
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        // One cheap z-order change per gesture start; no move, resize, activation or repaint.
        if (NativeMethods.SetWindowPos(
                Handle,
                HwndTopMost,
                0,
                0,
                0,
                0,
                SwpNoSize | SwpNoMove | SwpNoActivate | SwpNoOwnerZOrder))
        {
            topMostFailureReported = false;
            return;
        }

        if (!topMostFailureReported)
        {
            topMostFailureReported = true;
            AppLogger.Warning(
                "MouseTrailForm",
                "overlay-topmost-failed",
                $"SetWindowPos(HWND_TOPMOST) failed. Error: {Marshal.GetLastWin32Error()}; handle: 0x{Handle.ToInt64():X}; visible: {Visible}.");
        }
    }

    private void HideOverlayIfEmpty()
    {
        if (IsDisposed || positioningSession is { IsActive: true } || trailRenderer.HasPath || hintRenderer.HasHint || levelOsdRenderer.HasOsd)
        {
            return;
        }

        if (Visible)
        {
            Hide();
        }

        ArmSurfaceIdleRelease();
    }

    /// <summary>
    /// 首次真正需要绘制/测量/显示时创建全屏 DIB 缓冲；当前不可见时同时开始空闲释放计时。
    /// </summary>
    private LayeredOverlaySurface EnsureSurface()
    {
        if (surface is { } existing)
        {
            return existing;
        }

        var created = new LayeredOverlaySurface(bufferSize, screenBounds);
        surface = created;
        if (!Visible)
        {
            ArmSurfaceIdleRelease();
        }

        return created;
    }

    /// <summary>覆盖层隐藏且 60 秒内没有任何显示内容时释放全屏 DIB 缓冲，下次使用时由 EnsureSurface 重建。</summary>
    private void ArmSurfaceIdleRelease()
    {
        if (IsDisposed || surface is null)
        {
            surfaceIdleTimer.Stop();
            return;
        }

        surfaceIdleTimer.Stop();
        surfaceIdleTimer.Interval = SurfaceIdleReleaseTimeoutMilliseconds;
        surfaceIdleTimer.Start();
    }

    private void OnSurfaceIdleTimerTick(object? sender, EventArgs e)
    {
        if (surface is null)
        {
            surfaceIdleTimer.Stop();
            return;
        }

        if (Visible)
        {
            // 隐藏时会重新 arm，等待隐藏后再计时。
            surfaceIdleTimer.Stop();
            return;
        }

        if (positioningSession is { IsActive: true } || trailRenderer.HasPath || hintRenderer.HasHint || levelOsdRenderer.HasOsd)
        {
            ArmSurfaceIdleRelease();
            return;
        }

        ReleaseSurface();
        surfaceIdleTimer.Stop();
    }

    private void ReleaseSurface()
    {
        if (surface is not { } currentSurface || Visible || positioningSession is { IsActive: true })
        {
            return;
        }

        surface = null;
        currentSurface.Dispose();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}

internal readonly record struct OverlayRenderTiming(
    double DrawMilliseconds,
    double PresentMilliseconds,
    Rectangle DirtyRect,
    bool IsPresented)
{
    public static OverlayRenderTiming Empty { get; } = new(0, 0, Rectangle.Empty, false);
}

internal readonly record struct TrailFrameTiming(
    double PrepareMilliseconds,
    double DrawMilliseconds,
    double PresentMilliseconds,
    bool IsPresented)
{
    public static TrailFrameTiming Empty { get; } = new(0, 0, 0, false);
}
