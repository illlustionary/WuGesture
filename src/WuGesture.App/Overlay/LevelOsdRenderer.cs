using System.Drawing.Drawing2D;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class LevelOsdRenderer : IDisposable
{
    private readonly OverlayFadeController fadeController;
    private readonly FadeOverlaySurface fadeSurface = new();
    private readonly float dpiScale;
    private LevelOsdUiSettings settings = new();
    private AppearanceUiSettings appearance = new();
    private OverlayCardColors colors;
    private LevelOsdKind kind = LevelOsdKind.Volume;
    private Point anchor;
    private int value;
    private bool muted;

    public LevelOsdRenderer(Action requestRedraw, Action requestHide, float dpiScale = 1f)
    {
        this.dpiScale = Math.Max(1f, dpiScale);
        fadeController = new OverlayFadeController(
            () => HasOsd,
            () => GetCard(kind).FadeDurationMs,
            opacity => Opacity = opacity,
            requestRedraw,
            requestHide);
        ApplySettings(settings);
    }

    public bool HasOsd { get; private set; }

    public byte Opacity { get; private set; } = 255;

    public void ApplySettings(LevelOsdUiSettings? value)
    {
        settings = NormalizeSettings(value);
        RefreshColors();
        if (!IsFeatureEnabled(settings.Enabled))
        {
            Clear();
        }
    }

    public void ApplyAppearance(AppearanceUiSettings? value)
    {
        appearance = value ?? new AppearanceUiSettings();
        RefreshColors();
    }

    public bool Show(LevelOsdRequest request)
    {
        return ShowCore(request, Cursor.Position);
    }

    internal bool ShowAt(LevelOsdRequest request, Point anchorPoint)
    {
        return ShowCore(request, anchorPoint);
    }

    private bool ShowCore(LevelOsdRequest request, Point anchorPoint)
    {
        if (!request.ForceShow && !IsFeatureEnabled(settings.Enabled))
        {
            Clear();
            return false;
        }

        fadeController.Stop();
        kind = request.Kind;
        // 只保证非负；音量读数理论上可能超过 100%，此时仍按高音量图标显示并保留真实数值。
        value = Math.Max(0, request.Value);
        muted = request.Muted;
        anchor = anchorPoint;
        RefreshColors();
        Opacity = 255;
        HasOsd = true;
        fadeController.ScheduleAutoHide(GetCard(kind).DisplayDurationMs);
        return true;
    }

    public bool Clear()
    {
        if (!HasOsd)
        {
            return false;
        }

        fadeController.Stop();
        HasOsd = false;
        Opacity = 255;
        return true;
    }

    public void Draw(Graphics graphics, Rectangle screenBounds)
    {
        if (!HasOsd)
        {
            return;
        }

        var bounds = GetBounds(screenBounds);
        if (bounds is not { } value)
        {
            return;
        }

        Render(graphics, value);
    }

    internal void Render(Graphics graphics, Rectangle bounds)
    {
        RenderCore(graphics, bounds, new OsdVisual(kind, value, muted, colors), Opacity);
    }

    /// <summary>
    /// 全屏定位模式下的预览绘制：始终不透明，造型/颜色/尺寸与正式显示一致，
    /// 但不影响正在计时的正式 OSD 状态。
    /// </summary>
    internal void RenderPreview(Graphics graphics, Rectangle bounds, LevelOsdKind previewKind, int previewValue, bool previewMuted = false)
    {
        var previewColors = OverlayThemePalette.ResolveLevelOsdColors(
            GetCard(previewKind),
            appearance,
            OverlayThemePalette.ResolveUseDark(appearance),
            previewKind);
        RenderCore(graphics, bounds, new OsdVisual(previewKind, previewValue, previewMuted, previewColors), byte.MaxValue);
    }

    private void RenderCore(Graphics graphics, Rectangle bounds, OsdVisual visual, byte opacity)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var style = ResolveCardStyle(visual.Kind);
        var surfaceBounds = Rectangle.Inflate(bounds, 2, 2);
        fadeSurface.Draw(graphics, surfaceBounds, opacity, surfaceGraphics =>
        {
            using var backgroundPath = OverlayGeometry.RoundedRect(bounds, ResolveCornerRadius(bounds, style, visual.Kind));
            using var backgroundBrush = new SolidBrush(visual.Colors.Surface);
            surfaceGraphics.FillPath(backgroundBrush, backgroundPath);

            switch (style)
            {
                case OverlayCardStyle.Expressive:
                    DrawExpressive(surfaceGraphics, bounds, visual);
                    break;
                case OverlayCardStyle.Fluent:
                    DrawFluent(surfaceGraphics, bounds, visual);
                    break;
                case OverlayCardStyle.Minimal:
                    DrawMinimal(surfaceGraphics, bounds, visual);
                    break;
                default:
                    DrawClassic(surfaceGraphics, bounds, visual);
                    break;
            }
        });
    }

    public void Dispose()
    {
        fadeController.Dispose();
        fadeSurface.Dispose();
    }

    private LevelOsdCardUiSettings GetCard(LevelOsdKind value)
    {
        return value == LevelOsdKind.Volume ? settings.Volume : settings.Brightness;
    }

    internal OverlayCardStyle ResolveCardStyle()
    {
        return ResolveCardStyle(kind);
    }

    internal OverlayCardStyle ResolveCardStyle(LevelOsdKind value)
    {
        var card = GetCard(value);
        return OverlayThemePalette.ResolveCardStyle(card.AppearanceTheme, appearance.UiStyle);
    }

    internal (int Width, int Height) GetEffectiveSize()
    {
        return GetEffectiveSize(kind);
    }

    internal (int Width, int Height) GetEffectiveSize(LevelOsdKind value)
    {
        var card = GetCard(value);
        var preset = OverlayMetrics.GetLevelOsdPreset(ResolveCardStyle(value));
        var width = card.AutoWidth == false
            ? Math.Clamp(card.Width, 120, 480)
            : Math.Max(1, (int)Math.Round(preset.Width * dpiScale));
        var heightPercent = Math.Clamp(card.HeightPercent, 50, 200);
        var height = Math.Max(1, (int)Math.Round(preset.Height * dpiScale * heightPercent / 100d));
        return (width, height);
    }

    internal float ResolveCornerRadius(Rectangle bounds, OverlayCardStyle style)
    {
        return ResolveCornerRadius(bounds, style, kind);
    }

    internal float ResolveCornerRadius(Rectangle bounds, OverlayCardStyle style, LevelOsdKind value)
    {
        var card = GetCard(value);
        if (card.CornerRadiusFollowPreset == false)
        {
            // 自定义圆角（允许 0 直角），仍按短边一半夹取避免路径自交。
            return Math.Min(card.CornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
        }

        if (style == OverlayCardStyle.Minimal)
        {
            // 极简胶囊始终是全圆角单行。
            return bounds.Height / 2f;
        }

        return OverlayMetrics.GetLevelOsdPresetCornerRadius(style) * dpiScale;
    }

    internal Rectangle? GetBounds(Rectangle screenBounds)
    {
        if (!HasOsd)
        {
            return null;
        }

        var area = Screen.FromPoint(anchor).WorkingArea;
        return ComputeBounds(screenBounds, area);
    }

    internal Rectangle? ComputeBounds(Rectangle screenBounds, Rectangle workArea)
    {
        if (!HasOsd)
        {
            return null;
        }

        var (width, height) = GetEffectiveSize(kind);
        var card = GetCard(kind);
        return ComputeBoundsCore(screenBounds, workArea, width, height, card.OffsetX, card.OffsetY);
    }

    /// <summary>定位预览的屏幕局部矩形：与正式显示使用同一尺寸和夹紧公式，但使用预览偏移。</summary>
    internal Rectangle ComputePreviewBounds(
        Rectangle screenBounds,
        Rectangle workArea,
        int offsetX,
        int offsetY,
        LevelOsdKind previewKind = LevelOsdKind.Volume)
    {
        var (width, height) = GetEffectiveSize(previewKind);
        return ComputeBoundsCore(screenBounds, workArea, width, height, offsetX, offsetY);
    }

    private static Rectangle ComputeBoundsCore(
        Rectangle screenBounds,
        Rectangle workArea,
        int width,
        int height,
        int offsetX,
        int offsetY)
    {
        var x = workArea.Left + ((workArea.Width - width) / 2) + offsetX;
        var y = workArea.Top + ((workArea.Height - height) / 2) + offsetY;
        var maxX = Math.Max(workArea.Left, workArea.Right - width);
        var maxY = Math.Max(workArea.Top, workArea.Bottom - height);
        x = Math.Clamp(x, workArea.Left, maxX);
        y = Math.Clamp(y, workArea.Top, maxY);
        return new Rectangle(x - screenBounds.Left, y - screenBounds.Top, width, height);
    }

    private void RefreshColors()
    {
        colors = OverlayThemePalette.ResolveLevelOsdColors(
            GetCard(kind),
            appearance,
            OverlayThemePalette.ResolveUseDark(appearance),
            kind);
    }

    private float GetUnit(Rectangle bounds, OverlayCardStyle style)
    {
        var preset = OverlayMetrics.GetLevelOsdPreset(style);
        var ratio = Math.Min(
            bounds.Width / (preset.Width * dpiScale),
            bounds.Height / (preset.Height * dpiScale));
        return (float)(dpiScale * Math.Clamp(ratio, 0.55d, 1.6d));
    }

    /// <summary>
    /// 配置与滑块保留 25–400%，渲染时实际生效因子收敛到 25–150%，避免极端放大导致溢出/严重重叠。
    /// </summary>
    private static float ResolveRenderScaleFactor(int scalePercent)
    {
        return Math.Clamp(scalePercent, OverlayMetrics.LevelOsdTextScaleMin, OverlayMetrics.LevelOsdRenderScaleMax) / 100f;
    }

    private void DrawClassic(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Classic);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var padding = 20f * u;
        var iconSize = 28f * iconFactor * u;
        var rowCenterY = bounds.Top + (42f * u);
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(rowCenterY - (iconSize / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var labelLeft = iconBounds.Right + (10f * u);
        // 文字放大时同步扩宽读数预留区，避免「100%」读数挤占标签；文字缩小时保持原预留宽度。
        var readingWidth = 96f * Math.Max(1f, textFactor) * u;
        var readingLeft = Math.Max(labelLeft, bounds.Right - padding - readingWidth);
        var labelColor = visual.Colors.OnSurfaceVariant;
        using (var labelFont = CreateFont("Segoe UI", Math.Max(8f, 13f * textFactor * u), FontStyle.Bold))
        using (var labelBrush = new SolidBrush(labelColor))
        using (var format = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
        {
            var labelRect = new RectangleF(labelLeft, bounds.Top + (18f * u), Math.Max(1f, readingLeft - labelLeft - (6f * u)), 48f * u);
            graphics.DrawString(GetKindLabel(visual.Kind), labelFont, labelBrush, labelRect, format);
        }

        DrawReading(
            graphics,
            visual,
            new RectangleF(bounds.Left + padding, bounds.Top + (16f * u), bounds.Width - (padding * 2f), 52f * u),
            Math.Max(8f, 30f * textFactor * u),
            StringAlignment.Far);

        var rowGap = ComputeClassicRowGap(bounds, u, card.ClassicRowGap);
        var trackHeight = Math.Max(2f, 4f * u);
        var track = new RectangleF(
            bounds.Left + padding,
            bounds.Top + ((OverlayMetrics.ClassicRowTop + OverlayMetrics.ClassicRowHeight + rowGap) * u),
            Math.Max(1f, bounds.Width - (padding * 2f)),
            trackHeight);
        DrawTrack(graphics, visual, track);
    }

    /// <summary>
    /// classic 顶部内容行与底部进度条行之间的实际行间距（单位 u，对应 DIP 数值）：
    /// 在 0–48 内取值并按卡片高度收敛，保证进度条下方至少保留 8u 底边距、不溢出卡片。
    /// </summary>
    internal static float ComputeClassicRowGap(Rectangle bounds, float unit, int classicRowGap)
    {
        if (unit <= 0f)
        {
            return 0f;
        }

        var requested = Math.Clamp(
            classicRowGap,
            OverlayMetrics.ClassicRowGapMin,
            OverlayMetrics.ClassicRowGapMax);
        var cardHeightUnits = bounds.Height / unit;
        var reserved = OverlayMetrics.ClassicRowTop +
            OverlayMetrics.ClassicRowHeight +
            OverlayMetrics.ClassicTrackHeight +
            OverlayMetrics.ClassicBottomMinMargin;
        var maxGap = Math.Max(0f, cardHeightUnits - reserved);
        return Math.Min(requested, maxGap);
    }

    private void DrawExpressive(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Expressive);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var circleTop = bounds.Top + (28f * u);
        var trackHeight = Math.Max(4f, 12f * u);
        var trackTop = bounds.Bottom - (24f * u) - trackHeight;
        var readingHeight = 72f * u;
        var maxReadingTop = trackTop - readingHeight - (1f * u);
        // 圆形图标放大后按可用纵向空间收敛（顶部距 28u，底部与读数保留 4u 间距、读数与进度条保留 1u），小卡片不重叠、不溢出。
        var desiredCircleSize = 56f * iconFactor * u;
        var maxCircleSize = Math.Max(0f, maxReadingTop - (4f * u) - circleTop);
        var maxCircleByWidth = Math.Max(1f, bounds.Width - (32f * u));
        var circleSize = Math.Max(1f, Math.Min(desiredCircleSize, Math.Min(maxCircleSize, maxCircleByWidth)));
        var circle = new RectangleF(
            bounds.Left + ((bounds.Width - circleSize) / 2f),
            circleTop,
            circleSize,
            circleSize);
        using (var circleBrush = new SolidBrush(visual.Colors.AccentContainer))
        {
            graphics.FillEllipse(circleBrush, circle);
        }

        var iconInset = circleSize * 0.26f;
        var iconBounds = Rectangle.Round(RectangleF.Inflate(circle, -iconInset, -iconInset));
        DrawIcon(graphics, iconBounds, visual.Colors.OnAccentContainer, visual.Kind, visual.Value, visual.Muted);

        // 图标放大后下移读数，避免与圆形图标重叠；同时限制在进度条上方（保留 1u 安全间距）。
        var readingTop = Math.Min(Math.Max(92f * u, circleTop + circleSize + (4f * u)), maxReadingTop);

        DrawReading(
            graphics,
            visual,
            new RectangleF(bounds.Left + (16f * u), readingTop, bounds.Width - (32f * u), readingHeight),
            (visual.Muted ? 32f : 48f) * textFactor * u,
            StringAlignment.Center);

        var padding = 24f * u;
        var track = new RectangleF(
            bounds.Left + padding,
            trackTop,
            Math.Max(1f, bounds.Width - (padding * 2f)),
            trackHeight);
        DrawTrack(graphics, visual, track);
    }

    private void DrawMinimal(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Minimal);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var padding = 20f * u;
        var iconSize = 24f * iconFactor * u;
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(bounds.Top + ((bounds.Height - iconSize) / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var readingWidth = 68f * Math.Max(1f, textFactor) * u;
        var readingRect = new RectangleF(
            bounds.Right - padding - readingWidth,
            bounds.Top,
            readingWidth,
            bounds.Height);
        DrawReading(graphics, visual, readingRect, Math.Max(8f, 20f * textFactor * u), StringAlignment.Far);

        var trackLeft = iconBounds.Right + (12f * u);
        var trackRight = readingRect.Left - (10f * u);
        var trackHeight = Math.Max(2f, 6f * u);
        if (trackRight - trackLeft > trackHeight)
        {
            var track = new RectangleF(
                trackLeft,
                bounds.Top + ((bounds.Height - trackHeight) / 2f),
                trackRight - trackLeft,
                trackHeight);
            DrawTrack(graphics, visual, track);
        }
    }

    /// <summary>
    /// Fluent 轻量横排：紧凑单行卡片（预设 300×56、8px 圆角），左侧图标、中间标签 + 2–3 DIP 细进度条、
    /// 右侧读数；静音时仍显示「静音」且进度条填充为 0。
    /// </summary>
    private void DrawFluent(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Fluent);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var centerY = bounds.Top + (bounds.Height / 2f);
        var padding = 16f * u;
        var iconSize = 24f * iconFactor * u;
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(centerY - (iconSize / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var readingWidth = 60f * Math.Max(1f, textFactor) * u;
        var readingRect = new RectangleF(
            bounds.Right - padding - readingWidth,
            bounds.Top,
            readingWidth,
            bounds.Height);
        DrawReading(graphics, visual, readingRect, Math.Max(8f, 18f * textFactor * u), StringAlignment.Far);

        var middleLeft = iconBounds.Right + (12f * u);
        var middleRight = readingRect.Left - (10f * u);
        var middleWidth = middleRight - middleLeft;
        if (middleWidth <= 1f)
        {
            return;
        }

        using (var labelFont = CreateFont("Segoe UI", Math.Max(8f, 12f * textFactor * u), FontStyle.Bold))
        using (var labelBrush = new SolidBrush(visual.Colors.OnSurfaceVariant))
        using (var format = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            var labelCenterY = centerY - (8f * u);
            var labelHeight = Math.Max(18f, 16f * textFactor) * u;
            var labelRect = new RectangleF(middleLeft, labelCenterY - (labelHeight / 2f), middleWidth, labelHeight);
            graphics.DrawString(GetKindLabel(visual.Kind), labelFont, labelBrush, labelRect, format);
        }

        var trackHeight = Math.Max(2f, 3f * u);
        if (middleWidth > trackHeight)
        {
            var track = new RectangleF(
                middleLeft,
                centerY + (8f * u) - (trackHeight / 2f),
                middleWidth,
                trackHeight);
            DrawTrack(graphics, visual, track);
        }
    }

    private void DrawReading(Graphics graphics, OsdVisual visual, RectangleF rect, float fontSize, StringAlignment alignment)
    {
        using var font = CreateFont("Segoe UI", Math.Max(8f, fontSize), FontStyle.Bold);
        using var brush = new SolidBrush(visual.Colors.OnSurface);
        using var format = new StringFormat
        {
            Alignment = alignment,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        graphics.DrawString(visual.Muted ? "静音" : $"{visual.Value}%", font, brush, rect, format);
    }

    private void DrawTrack(Graphics graphics, OsdVisual visual, RectangleF track)
    {
        var radius = track.Height / 2f;
        using (var trackPath = OverlayGeometry.RoundedRect(track, radius))
        using (var trackBrush = new SolidBrush(visual.Colors.Track))
        {
            graphics.FillPath(trackBrush, trackPath);
        }

        var fillWidth = visual.Muted ? 0f : (float)(track.Width * Math.Clamp(visual.Value / 100d, 0d, 1d));
        if (fillWidth <= 0f)
        {
            return;
        }

        fillWidth = Math.Max(track.Height, Math.Min(track.Width, fillWidth));
        var fill = new RectangleF(track.Left, track.Top, fillWidth, track.Height);
        using var fillPath = OverlayGeometry.RoundedRect(fill, radius);
        using var fillBrush = new SolidBrush(visual.Colors.Accent);
        graphics.FillPath(fillBrush, fillPath);
    }

    private static string GetKindLabel(LevelOsdKind value)
    {
        return value == LevelOsdKind.Volume ? "音量" : "亮度";
    }

    private void DrawIcon(Graphics graphics, Rectangle bounds, Color color, LevelOsdKind valueKind, int value, bool muted)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var scale = bounds.Width / 24f;
        var previousSmoothingMode = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            if (valueKind == LevelOsdKind.Volume)
            {
                // 优先使用嵌入的 SVG 图标；解析失败时回退到手绘喇叭，保证 OSD 不会空白。
                if (OsdIconLibrary.TryDraw(
                        graphics,
                        bounds,
                        color,
                        OsdIconLibrary.GetVolumeIconName(value, muted)))
                {
                    return;
                }

                DrawFallbackVolumeIcon(graphics, bounds, scale, color);
            }
            else
            {
                DrawBrightnessIcon(graphics, bounds, scale, color);
            }
        }
        finally
        {
            graphics.SmoothingMode = previousSmoothingMode;
        }
    }

    private static void DrawFallbackVolumeIcon(Graphics graphics, Rectangle bounds, float scale, Color color)
    {
        using var brush = new SolidBrush(color);
        var speaker = new[]
        {
            Map(bounds, scale, 3f, 9f),
            Map(bounds, scale, 7f, 9f),
            Map(bounds, scale, 12f, 4f),
            Map(bounds, scale, 12f, 20f),
            Map(bounds, scale, 7f, 15f),
            Map(bounds, scale, 3f, 15f)
        };
        graphics.FillPolygon(brush, speaker);

        using var arcPen = new Pen(color, Math.Max(1f, 1.8f * scale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        DrawVolumeArc(graphics, arcPen, bounds, scale, 4.5f);
        DrawVolumeArc(graphics, arcPen, bounds, scale, 7.5f);
    }

    private static void DrawVolumeArc(Graphics graphics, Pen pen, Rectangle bounds, float scale, float radius)
    {
        var centerX = 13f;
        var centerY = 12f;
        var arcBounds = new RectangleF(
            bounds.Left + ((centerX - radius) * scale),
            bounds.Top + ((centerY - radius) * scale),
            radius * 2f * scale,
            radius * 2f * scale);
        graphics.DrawArc(pen, arcBounds, -50f, 100f);
    }

    private static void DrawBrightnessIcon(Graphics graphics, Rectangle bounds, float scale, Color color)
    {
        using var brush = new SolidBrush(color);
        const float centerX = 12f;
        const float centerY = 12f;
        const float coreRadius = 4.4f;
        graphics.FillEllipse(
            brush,
            bounds.Left + ((centerX - coreRadius) * scale),
            bounds.Top + ((centerY - coreRadius) * scale),
            coreRadius * 2f * scale,
            coreRadius * 2f * scale);

        const float innerRadius = 7.4f;
        const float outerRadius = 10.4f;
        const float halfWidth = 0.9f;
        for (var i = 0; i < 8; i++)
        {
            var angle = i * Math.PI / 4d;
            var directionX = (float)Math.Cos(angle);
            var directionY = (float)Math.Sin(angle);
            var normalX = -directionY;
            var normalY = directionX;
            var ray = new[]
            {
                Map(bounds, scale, centerX + (directionX * innerRadius) + (normalX * halfWidth), centerY + (directionY * innerRadius) + (normalY * halfWidth)),
                Map(bounds, scale, centerX + (directionX * outerRadius) + (normalX * halfWidth), centerY + (directionY * outerRadius) + (normalY * halfWidth)),
                Map(bounds, scale, centerX + (directionX * outerRadius) - (normalX * halfWidth), centerY + (directionY * outerRadius) - (normalY * halfWidth)),
                Map(bounds, scale, centerX + (directionX * innerRadius) - (normalX * halfWidth), centerY + (directionY * innerRadius) - (normalY * halfWidth))
            };
            graphics.FillPolygon(brush, ray);
        }
    }

    private static PointF Map(Rectangle bounds, float scale, float x, float y)
    {
        return new PointF(
            bounds.Left + (x * scale),
            bounds.Top + (y * scale));
    }

    private static Font CreateFont(string familyName, float pixelSize, FontStyle style)
    {
        try
        {
            return new Font(familyName, pixelSize, style, GraphicsUnit.Pixel);
        }
        catch
        {
            return new Font("Segoe UI", pixelSize, style, GraphicsUnit.Pixel);
        }
    }

    private static LevelOsdUiSettings NormalizeSettings(LevelOsdUiSettings? value)
    {
        value ??= new LevelOsdUiSettings();
        return new LevelOsdUiSettings
        {
            Enabled = value.Enabled ?? true,
            Volume = NormalizeCard(value.Volume, brightness: false),
            Brightness = NormalizeCard(value.Brightness, brightness: true)
        };
    }

    private static LevelOsdCardUiSettings NormalizeCard(LevelOsdCardUiSettings? value, bool brightness)
    {
        value ??= new LevelOsdCardUiSettings { AccentColor = brightness ? "#FFC828" : "#64C8FF" };
        var followPreset = value.CornerRadiusFollowPreset;
        var cornerRadius = value.CornerRadius;
        if (followPreset is null)
        {
            if (cornerRadius <= 0 || cornerRadius == LevelOsdCardUiSettings.DefaultCornerRadius)
            {
                followPreset = true;
                if (cornerRadius <= 0)
                {
                    cornerRadius = LevelOsdCardUiSettings.DefaultCornerRadius;
                }
            }
            else
            {
                followPreset = false;
            }
        }

        cornerRadius = Math.Clamp(cornerRadius, 0, 210);
        if (followPreset.Value && cornerRadius <= 0)
        {
            cornerRadius = LevelOsdCardUiSettings.DefaultCornerRadius;
        }

        var autoWidth = value.AutoWidth ?? value.LegacyAutoSize ?? true;
        return new LevelOsdCardUiSettings
        {
            DisplayDurationMs = Math.Clamp(value.DisplayDurationMs, 0, 10000),
            FadeDurationMs = Math.Clamp(value.FadeDurationMs, 0, 1000),
            BackgroundColor = value.BackgroundColor,
            BackgroundOpacity = Math.Clamp(value.BackgroundOpacity, 0, 100),
            TextColor = value.TextColor,
            TrackColor = value.TrackColor,
            AccentColor = string.IsNullOrWhiteSpace(value.AccentColor)
                ? (brightness ? "#FFC828" : "#64C8FF")
                : value.AccentColor,
            Width = Math.Clamp(value.Width, 120, 480),
            AutoWidth = autoWidth,
            HeightPercent = Math.Clamp(value.HeightPercent, 50, 200),
            CornerRadiusFollowPreset = followPreset,
            CornerRadius = cornerRadius,
            AppearanceTheme = OverlayThemePalette.NormalizeTheme(value.AppearanceTheme),
            ClassicRowGap = Math.Clamp(
                value.ClassicRowGap,
                OverlayMetrics.ClassicRowGapMin,
                OverlayMetrics.ClassicRowGapMax),
            TextScale = Math.Clamp(
                value.TextScale,
                OverlayMetrics.LevelOsdTextScaleMin,
                OverlayMetrics.LevelOsdTextScaleMax),
            IconScale = Math.Clamp(
                value.IconScale,
                OverlayMetrics.LevelOsdIconScaleMin,
                OverlayMetrics.LevelOsdIconScaleMax),
            OffsetX = Math.Clamp(value.OffsetX, -2000, 2000),
            OffsetY = Math.Clamp(value.OffsetY, -2000, 2000),
            LegacyAutoSize = null
        };
    }

    private readonly record struct OsdVisual(LevelOsdKind Kind, int Value, bool Muted, OverlayCardColors Colors);

    private static bool IsFeatureEnabled(bool? enabled) => enabled != false;
}
