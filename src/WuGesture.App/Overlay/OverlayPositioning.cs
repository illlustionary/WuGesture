namespace WuGesture.App;

/// <summary>可通过全屏拖拽定位的外部浮层。</summary>
internal enum OverlayPositionTarget
{
    Volume,
    Brightness,
    GestureHint
}

internal enum OverlayPositioningPhase
{
    Started,
    Moved,
    Ended,
    Canceled
}

internal enum OverlayPositioningEndKind
{
    Completed,
    Canceled
}

/// <summary>宿主向 WebView 回传的定位进度（目标、阶段与当前偏移）。</summary>
internal readonly record struct OverlayPositioningUpdate(
    OverlayPositionTarget Target,
    OverlayPositioningPhase Phase,
    int OffsetX,
    int OffsetY);

internal sealed class OverlayPositioningChangedEventArgs(OverlayPositioningUpdate update) : EventArgs
{
    public OverlayPositioningUpdate Update { get; } = update;
}

internal readonly record struct OverlayPositioningResult(
    OverlayPositionTarget Target,
    int OffsetX,
    int OffsetY,
    bool Changed);

/// <summary>定位目标与 WebView 消息、配置字段之间的映射。</summary>
internal static class OverlayPositioningTargets
{
    public const string Volume = "volume";
    public const string Brightness = "brightness";
    public const string GestureHint = "gestureHint";

    public static bool TryParse(string? value, out OverlayPositionTarget target)
    {
        switch ((value ?? "").Trim().ToLowerInvariant())
        {
            case Volume:
                target = OverlayPositionTarget.Volume;
                return true;
            case Brightness:
                target = OverlayPositionTarget.Brightness;
                return true;
            case "gesturehint":
            case "gesture-hint":
                target = OverlayPositionTarget.GestureHint;
                return true;
            default:
                target = default;
                return false;
        }
    }

    public static string ToWire(OverlayPositionTarget target)
    {
        return target switch
        {
            OverlayPositionTarget.Volume => Volume,
            OverlayPositionTarget.Brightness => Brightness,
            _ => GestureHint
        };
    }

    public static (int OffsetX, int OffsetY) GetOffsets(GestureUiSettings uiSettings, OverlayPositionTarget target)
    {
        if (target == OverlayPositionTarget.Brightness && uiSettings.LevelOsd.ShareConfig != false)
        {
            target = OverlayPositionTarget.Volume;
        }

        return target switch
        {
            OverlayPositionTarget.Volume => (uiSettings.LevelOsd.Volume.OffsetX, uiSettings.LevelOsd.Volume.OffsetY),
            OverlayPositionTarget.Brightness => (uiSettings.LevelOsd.Brightness.OffsetX, uiSettings.LevelOsd.Brightness.OffsetY),
            _ => (uiSettings.GestureHint.OffsetX, uiSettings.GestureHint.OffsetY)
        };
    }

    public static void SetOffsets(GestureUiSettings uiSettings, OverlayPositionTarget target, int offsetX, int offsetY)
    {
        if (target == OverlayPositionTarget.Brightness && uiSettings.LevelOsd.ShareConfig != false)
        {
            target = OverlayPositionTarget.Volume;
        }

        switch (target)
        {
            case OverlayPositionTarget.Volume:
                uiSettings.LevelOsd.Volume.OffsetX = offsetX;
                uiSettings.LevelOsd.Volume.OffsetY = offsetY;
                break;
            case OverlayPositionTarget.Brightness:
                uiSettings.LevelOsd.Brightness.OffsetX = offsetX;
                uiSettings.LevelOsd.Brightness.OffsetY = offsetY;
                break;
            default:
                uiSettings.GestureHint.OffsetX = offsetX;
                uiSettings.GestureHint.OffsetY = offsetY;
                break;
        }
    }
}

internal static class OverlayPositioningPhases
{
    public const string Started = "started";
    public const string Moved = "moved";
    public const string Ended = "ended";
    public const string Canceled = "canceled";

    public static string ToWire(OverlayPositioningPhase phase)
    {
        return phase switch
        {
            OverlayPositioningPhase.Started => Started,
            OverlayPositioningPhase.Moved => Moved,
            OverlayPositioningPhase.Ended => Ended,
            _ => Canceled
        };
    }
}

/// <summary>
/// 浮层位置换算：偏移以工作区中心为原点，位置最终夹紧在工作区内。
/// 与 <see cref="LevelOsdRenderer"/> / <see cref="GestureHintRenderer"/> 的正常绘制公式保持一致。
/// </summary>
internal static class OverlayPositionGeometry
{
    public const int MinOffset = -2000;
    public const int MaxOffset = 2000;

    public static Rectangle ResolveBounds(Rectangle workArea, Size overlaySize, int offsetX, int offsetY)
    {
        var width = Math.Max(0, overlaySize.Width);
        var height = Math.Max(0, overlaySize.Height);
        var x = workArea.Left + ((workArea.Width - width) / 2) + offsetX;
        var y = workArea.Top + ((workArea.Height - height) / 2) + offsetY;
        var maxX = Math.Max(workArea.Left, workArea.Right - width);
        var maxY = Math.Max(workArea.Top, workArea.Bottom - height);
        x = Math.Clamp(x, workArea.Left, maxX);
        y = Math.Clamp(y, workArea.Top, maxY);
        return new Rectangle(x, y, width, height);
    }

    public static (int OffsetX, int OffsetY) ResolveOffset(Rectangle workArea, Size overlaySize, Point topLeft)
    {
        var width = Math.Max(0, overlaySize.Width);
        var height = Math.Max(0, overlaySize.Height);
        var centeredLeft = workArea.Left + ((workArea.Width - width) / 2);
        var centeredTop = workArea.Top + ((workArea.Height - height) / 2);
        var offsetX = Math.Clamp(topLeft.X - centeredLeft, MinOffset, MaxOffset);
        var offsetY = Math.Clamp(topLeft.Y - centeredTop, MinOffset, MaxOffset);
        return (offsetX, offsetY);
    }
}

/// <summary>
/// 单次拖拽定位会话的纯状态机：开始 →（按下进入拖动 → 移动更新偏移 → 松手完成 / Esc 取消）。
/// 不依赖窗口句柄，便于单元测试；窗口交互与绘制由 <see cref="MouseTrailForm"/> 驱动。
/// </summary>
internal sealed class OverlayPositioningSession
{
    private Point grabOffset;

    private OverlayPositioningSession(
        OverlayPositionTarget target,
        Rectangle workArea,
        Size overlaySize,
        int offsetX,
        int offsetY)
    {
        Target = target;
        WorkArea = workArea;
        OverlaySize = overlaySize;
        StartOffsetX = Math.Clamp(offsetX, OverlayPositionGeometry.MinOffset, OverlayPositionGeometry.MaxOffset);
        StartOffsetY = Math.Clamp(offsetY, OverlayPositionGeometry.MinOffset, OverlayPositionGeometry.MaxOffset);
        OffsetX = StartOffsetX;
        OffsetY = StartOffsetY;
        Bounds = OverlayPositionGeometry.ResolveBounds(workArea, overlaySize, OffsetX, OffsetY);
    }

    public OverlayPositionTarget Target { get; }

    public Rectangle WorkArea { get; }

    public Size OverlaySize { get; }

    public int StartOffsetX { get; }

    public int StartOffsetY { get; }

    public int OffsetX { get; private set; }

    public int OffsetY { get; private set; }

    /// <summary>预览在屏幕坐标系中的矩形，始终位于工作区内。</summary>
    public Rectangle Bounds { get; private set; }

    public bool IsActive { get; private set; } = true;

    public bool IsDragging { get; private set; }

    public static OverlayPositioningSession Begin(
        OverlayPositionTarget target,
        Rectangle workArea,
        Size overlaySize,
        int offsetX,
        int offsetY)
    {
        return new OverlayPositioningSession(target, workArea, overlaySize, offsetX, offsetY);
    }

    public bool Contains(Point screenPoint)
    {
        return Bounds.Contains(screenPoint);
    }

    public bool TryBeginDrag(Point pointerScreen)
    {
        if (!IsActive || IsDragging || !Bounds.Contains(pointerScreen))
        {
            return false;
        }

        grabOffset = new Point(pointerScreen.X - Bounds.X, pointerScreen.Y - Bounds.Y);
        IsDragging = true;
        return true;
    }

    /// <summary>按指针位置移动预览，夹紧在工作区与偏移范围内；返回偏移是否变化。</summary>
    public bool DragTo(Point pointerScreen)
    {
        if (!IsActive || !IsDragging)
        {
            return false;
        }

        var topLeft = new Point(pointerScreen.X - grabOffset.X, pointerScreen.Y - grabOffset.Y);
        var (offsetX, offsetY) = OverlayPositionGeometry.ResolveOffset(WorkArea, OverlaySize, topLeft);
        if (offsetX == OffsetX && offsetY == OffsetY)
        {
            return false;
        }

        OffsetX = offsetX;
        OffsetY = offsetY;
        Bounds = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, OffsetX, OffsetY);
        return true;
    }

    /// <summary>松手完成：保留当前偏移并结束会话。</summary>
    public OverlayPositioningResult Complete()
    {
        IsDragging = false;
        IsActive = false;
        return new OverlayPositioningResult(
            Target,
            OffsetX,
            OffsetY,
            OffsetX != StartOffsetX || OffsetY != StartOffsetY);
    }

    /// <summary>Esc / 捕获丢失：还原到开始时的偏移并结束会话。</summary>
    public OverlayPositioningResult Cancel()
    {
        IsDragging = false;
        IsActive = false;
        OffsetX = StartOffsetX;
        OffsetY = StartOffsetY;
        Bounds = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, OffsetX, OffsetY);
        return new OverlayPositioningResult(Target, OffsetX, OffsetY, false);
    }
}
