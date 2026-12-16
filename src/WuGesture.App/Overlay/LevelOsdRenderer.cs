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
            () => settings.FadeDurationMs,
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
        fadeController.ScheduleAutoHide(settings.DisplayDurationMs);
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
            settings,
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

        var style = ResolveCardStyle();
        var surfaceBounds = Rectangle.Inflate(bounds, 2, 2);
        fadeSurface.Draw(graphics, surfaceBounds, opacity, surfaceGraphics =>
        {
            using var backgroundPath = OverlayGeometry.RoundedRect(bounds, ResolveCornerRadius(bounds, style));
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

    internal OverlayCardStyle ResolveCardStyle()
    {
        return OverlayThemePalette.ResolveCardStyle(settings.AppearanceTheme, appearance.UiStyle);
    }

    internal (int Width, int Height) GetEffectiveSize()
    {
        if (!settings.AutoSize)
        {
            return (Math.Clamp(settings.Width, 120, 480), Math.Clamp(settings.Height, 100, 420));
        }

        var preset = OverlayMetrics.GetLevelOsdPreset(ResolveCardStyle());
        return (
            Math.Max(1, (int)Math.Round(preset.Width * dpiScale)),
            Math.Max(1, (int)Math.Round(preset.Height * dpiScale)));
    }

    internal float ResolveCornerRadius(Rectangle bounds, OverlayCardStyle style)
    {
        if (settings.CornerRadius > 0)
        {
            return Math.Min(settings.CornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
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

        var (width, height) = GetEffectiveSize();
        var offsetX = kind == LevelOsdKind.Volume ? settings.VolumeOffsetX : settings.BrightnessOffsetX;
        var offsetY = kind == LevelOsdKind.Volume ? settings.VolumeOffsetY : settings.BrightnessOffsetY;
        return ComputeBoundsCore(screenBounds, workArea, width, height, offsetX, offsetY);
    }

    /// <summary>定位预览的屏幕局部矩形：与正式显示使用同一尺寸和夹紧公式，但使用预览偏移。</summary>
    internal Rectangle ComputePreviewBounds(Rectangle screenBounds, Rectangle workArea, int offsetX, int offsetY)
    {
        var (width, height) = GetEffectiveSize();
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
            settings,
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

    private void DrawClassic(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var u = GetUnit(bounds, OverlayCardStyle.Classic);
        var padding = 20f * u;
        var iconSize = 28f * u;
        var rowCenterY = bounds.Top + (42f * u);
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(rowCenterY - (iconSize / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var labelLeft = iconBounds.Right + (10f * u);
        var readingWidth = 96f * u;
        var readingLeft = Math.Max(labelLeft, bounds.Right - padding - readingWidth);
        var labelColor = visual.Colors.OnSurfaceVariant;
        using (var labelFont = CreateFont("Segoe UI", Math.Max(8f, 13f * u), FontStyle.Bold))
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
            30f * u,
            StringAlignment.Far);

        var trackHeight = Math.Max(2f, 4f * u);
        var track = new RectangleF(
            bounds.Left + padding,
            bounds.Bottom - (24f * u) - trackHeight,
            Math.Max(1f, bounds.Width - (padding * 2f)),
            trackHeight);
        DrawTrack(graphics, visual, track);
    }

    private void DrawExpressive(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var u = GetUnit(bounds, OverlayCardStyle.Expressive);
        var circleSize = 56f * u;
        var circle = new RectangleF(
            bounds.Left + ((bounds.Width - circleSize) / 2f),
            bounds.Top + (28f * u),
            circleSize,
            circleSize);
        using (var circleBrush = new SolidBrush(visual.Colors.AccentContainer))
        {
            graphics.FillEllipse(circleBrush, circle);
        }

        var iconInset = circleSize * 0.26f;
        var iconBounds = Rectangle.Round(RectangleF.Inflate(circle, -iconInset, -iconInset));
        DrawIcon(graphics, iconBounds, visual.Colors.OnAccentContainer, visual.Kind, visual.Value, visual.Muted);

        DrawReading(
            graphics,
            visual,
            new RectangleF(bounds.Left + (16f * u), bounds.Top + (92f * u), bounds.Width - (32f * u), 72f * u),
            visual.Muted ? 32f * u : 48f * u,
            StringAlignment.Center);

        var padding = 24f * u;
        var trackHeight = Math.Max(4f, 12f * u);
        var track = new RectangleF(
            bounds.Left + padding,
            bounds.Bottom - (24f * u) - trackHeight,
            Math.Max(1f, bounds.Width - (padding * 2f)),
            trackHeight);
        DrawTrack(graphics, visual, track);
    }

    private void DrawMinimal(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var u = GetUnit(bounds, OverlayCardStyle.Minimal);
        var padding = 20f * u;
        var iconSize = 24f * u;
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(bounds.Top + ((bounds.Height - iconSize) / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var readingWidth = 68f * u;
        var readingRect = new RectangleF(
            bounds.Right - padding - readingWidth,
            bounds.Top,
            readingWidth,
            bounds.Height);
        DrawReading(graphics, visual, readingRect, 20f * u, StringAlignment.Far);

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
        var u = GetUnit(bounds, OverlayCardStyle.Fluent);
        var centerY = bounds.Top + (bounds.Height / 2f);
        var padding = 16f * u;
        var iconSize = 24f * u;
        var iconBounds = new Rectangle(
            (int)Math.Round(bounds.Left + padding),
            (int)Math.Round(centerY - (iconSize / 2f)),
            Math.Max(1, (int)Math.Round(iconSize)),
            Math.Max(1, (int)Math.Round(iconSize)));
        DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);

        var readingWidth = 60f * u;
        var readingRect = new RectangleF(
            bounds.Right - padding - readingWidth,
            bounds.Top,
            readingWidth,
            bounds.Height);
        DrawReading(graphics, visual, readingRect, 18f * u, StringAlignment.Far);

        var middleLeft = iconBounds.Right + (12f * u);
        var middleRight = readingRect.Left - (10f * u);
        var middleWidth = middleRight - middleLeft;
        if (middleWidth <= 1f)
        {
            return;
        }

        using (var labelFont = CreateFont("Segoe UI", Math.Max(8f, 12f * u), FontStyle.Bold))
        using (var labelBrush = new SolidBrush(visual.Colors.OnSurfaceVariant))
        using (var format = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            var labelRect = new RectangleF(middleLeft, centerY - (17f * u), middleWidth, 18f * u);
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
        var autoSize = value.AutoSize;
        var width = Math.Clamp(value.Width, 120, 480);
        var height = Math.Clamp(value.Height, 100, 420);
        return new LevelOsdUiSettings
        {
            Enabled = value.Enabled ?? true,
            DisplayDurationMs = Math.Clamp(value.DisplayDurationMs, 0, 10000),
            FadeDurationMs = Math.Clamp(value.FadeDurationMs, 0, 1000),
            BackgroundColor = value.BackgroundColor,
            BackgroundOpacity = Math.Clamp(value.BackgroundOpacity, 0, 100),
            TextColor = value.TextColor,
            TrackColor = value.TrackColor,
            VolumeColor = value.VolumeColor,
            BrightnessColor = value.BrightnessColor,
            Width = width,
            Height = height,
            CornerRadius = Math.Clamp(value.CornerRadius, 0, 210),
            AutoSize = autoSize,
            AppearanceTheme = OverlayThemePalette.NormalizeTheme(value.AppearanceTheme),
            VolumeOffsetX = Math.Clamp(value.VolumeOffsetX, -2000, 2000),
            VolumeOffsetY = Math.Clamp(value.VolumeOffsetY, -2000, 2000),
            BrightnessOffsetX = Math.Clamp(value.BrightnessOffsetX, -2000, 2000),
            BrightnessOffsetY = Math.Clamp(value.BrightnessOffsetY, -2000, 2000)
        };
    }

    private readonly record struct OsdVisual(LevelOsdKind Kind, int Value, bool Muted, OverlayCardColors Colors);

    private static bool IsFeatureEnabled(bool? enabled) => enabled != false;
}
