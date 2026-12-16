using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

public sealed class MouseTrailForm : Form
{
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const int WmNcHitTest = 0x0084;
    private const int HtTransparent = -1;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private static readonly IntPtr HwndTopMost = new(-1);

    private readonly Size bufferSize;
    private readonly LayeredOverlaySurface surface;
    private readonly MouseTrailRenderer trailRenderer;
    private readonly GestureHintRenderer hintRenderer;
    private readonly LevelOsdRenderer levelOsdRenderer;
    private Rectangle screenBounds;
    private bool presentationFailureReported;
    private bool topMostFailureReported;

    public event EventHandler? PresentationFailed;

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
        hintRenderer = new GestureHintRenderer(() => _ = RedrawGestureHint(), ExpireGestureHint);
        levelOsdRenderer = new LevelOsdRenderer(() => _ = RedrawLevelOsd(), ExpireLevelOsd);

        surface = new LayeredOverlaySurface(bufferSize, screenBounds);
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
            m.Result = new IntPtr(HtTransparent);
            return;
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

    public void ApplySettings(MouseTrailUiSettings? settings)
    {
        hintRenderer.ResetOpacity();
        trailRenderer.ApplySettings(settings, Math.Max(1f, DeviceDpi / 96f));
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

    public void SetHighlighted(bool highlighted)
    {
        if (trailRenderer.SetHighlighted(highlighted))
        {
            RedrawOverlay();
        }
    }

    public void ShowGestureHint(string ruleName, Point anchor, bool autoHide)
    {
        if (IsDisposed)
        {
            return;
        }

        var dirtyRect = hintRenderer.GetBounds(surface.Graphics, screenBounds);
        hintRenderer.Show(ruleName, anchor, autoHide);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(surface.Graphics, screenBounds));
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

    internal OverlayRenderTiming CompletePathWithHint(string ruleName, Point anchor)
    {
        if (IsDisposed)
        {
            return OverlayRenderTiming.Empty;
        }

        var dirtyRect = trailRenderer.GetBounds(bufferSize);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(surface.Graphics, screenBounds));
        trailRenderer.Reset();
        hintRenderer.Show(ruleName, anchor, autoHide: true);
        dirtyRect = Union(dirtyRect, hintRenderer.GetBounds(surface.Graphics, screenBounds));
        if (!Visible)
        {
            ShowOverlay();
        }

        return RedrawOverlay(dirtyRect);
    }

    public void ClearGestureHint()
    {
        if (IsDisposed)
        {
            return;
        }

        var dirtyRect = hintRenderer.GetBounds(surface.Graphics, screenBounds);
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

        var dirtyRect = trailRenderer.GetBounds(bufferSize);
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
        Rectangle? dirtyRect = null;
        if (hintRenderer.IsTiming)
        {
            dirtyRect = hintRenderer.GetBounds(surface.Graphics, screenBounds);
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
            var nextDirtyRect = trailRenderer.AppendPoint(surface.Graphics, ToLocalPoint(points[index]), bufferSize);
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

        var dirtyRect = Union(
            trailRenderer.GetBounds(bufferSize),
            hintRenderer.GetBounds(surface.Graphics, screenBounds));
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

        var dirtyRect = levelOsdRenderer.GetBounds(screenBounds);
        if (!levelOsdRenderer.Show(request))
        {
            HideOverlayIfEmpty();
            return;
        }

        dirtyRect = Union(dirtyRect, levelOsdRenderer.GetBounds(screenBounds));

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
            hintRenderer.Dispose();
            levelOsdRenderer.Dispose();
            trailRenderer.Dispose();
            surface.Dispose();
        }

        base.Dispose(disposing);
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

            var previousMode = surface.Graphics.CompositingMode;
            surface.Graphics.CompositingMode = CompositingMode.SourceCopy;
            using (var clearBrush = new SolidBrush(Color.Transparent))
            {
                surface.Graphics.FillRectangle(clearBrush, dirty);
            }

            surface.Graphics.CompositingMode = previousMode;
            var state = surface.Graphics.Save();
            surface.Graphics.SetClip(dirty);
            trailRenderer.Draw(surface.Graphics);
            hintRenderer.Draw(surface.Graphics, screenBounds);
            levelOsdRenderer.Draw(surface.Graphics, screenBounds);
            surface.Graphics.Restore(state);
            var drawnAt = Stopwatch.GetTimestamp();
            var isPresented = Present(dirty);
            var presentedAt = Stopwatch.GetTimestamp();
            return new OverlayRenderTiming(
                Stopwatch.GetElapsedTime(startedAt, drawnAt).TotalMilliseconds,
                Stopwatch.GetElapsedTime(drawnAt, presentedAt).TotalMilliseconds,
                dirty,
                isPresented);
        }

        surface.Graphics.Clear(Color.Transparent);
        trailRenderer.Draw(surface.Graphics);
        hintRenderer.Draw(surface.Graphics, screenBounds);
        levelOsdRenderer.Draw(surface.Graphics, screenBounds);
        var fullDrawnAt = Stopwatch.GetTimestamp();

        if (Visible)
        {
            var isPresented = Present(new Rectangle(Point.Empty, bufferSize), fullWindow: true);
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

    private bool Present(Rectangle dirtyRect, bool fullWindow = false)
    {
        var succeeded = surface.TryPresent(Handle, dirtyRect, fullWindow, out var errorCode, out var operation);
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
        if (IsDisposed)
        {
            return;
        }

        var dirtyRect = hintRenderer.GetBounds(surface.Graphics, screenBounds);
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

        var dirtyRect = levelOsdRenderer.GetBounds(screenBounds);
        if (!levelOsdRenderer.Clear())
        {
            return;
        }

        RedrawOverlay(dirtyRect);
        HideOverlayIfEmpty();
    }

    private OverlayRenderTiming RedrawGestureHint()
    {
        return RedrawOverlay(hintRenderer.GetBounds(surface.Graphics, screenBounds));
    }

    private OverlayRenderTiming RedrawLevelOsd()
    {
        return RedrawOverlay(levelOsdRenderer.GetBounds(screenBounds));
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
        if (IsDisposed || trailRenderer.HasPath || hintRenderer.HasHint || levelOsdRenderer.HasOsd)
        {
            return;
        }

        if (Visible)
        {
            Hide();
        }
    }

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
