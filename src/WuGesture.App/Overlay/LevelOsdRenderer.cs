using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class LevelOsdRenderer : IDisposable
{
    private const int SegmentedSegmentCount = 16;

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
        var previewColors = ResolveColors(previewKind);
        RenderCore(graphics, bounds, new OsdVisual(previewKind, previewValue, previewMuted, previewColors), byte.MaxValue);
    }

    private void RenderCore(Graphics graphics, Rectangle bounds, OsdVisual visual, byte opacity)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var style = ResolveCardStyle(visual.Kind);
        var radius = ResolveCornerRadius(bounds, style, visual.Kind);
        var card = GetCard(visual.Kind);
        var shadowPadding = GetShadowPadding(visual.Kind);
        var shadow = ResolveShadow(card);
        var surfaceBounds = Rectangle.Inflate(bounds, shadowPadding, shadowPadding);
        fadeSurface.Draw(graphics, surfaceBounds, opacity, surfaceGraphics =>
        {
            DrawShadow(surfaceGraphics, bounds, radius, shadowPadding, shadow);
            if (style == OverlayCardStyle.Minimal)
            {
                DrawMinimal(surfaceGraphics, bounds, radius, visual);
                return;
            }

            using var backgroundPath = OverlayGeometry.RoundedRect(bounds, radius);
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
                case OverlayCardStyle.Segmented:
                    DrawSegmented(surfaceGraphics, bounds, visual);
                    break;
                case OverlayCardStyle.Ring:
                    DrawRing(surfaceGraphics, bounds, visual);
                    break;
                default:
                    DrawClassic(surfaceGraphics, bounds, visual);
                    break;
            }
        });
    }

    /// <summary>OSD 卡片外统一柔和阴影的绘制边距（物理像素），供脏矩形与离屏画布扩展尺寸使用。</summary>
    internal int GetShadowPadding(LevelOsdKind value)
    {
        var shadow = ResolveShadow(GetCard(value));
        if (!shadow.Visible)
        {
            return 2;
        }

        // 对称覆盖阴影偏移、扩散与三次盒式模糊的支持范围（约 1.5 倍模糊半径），额外留 2px 抗锯齿余量。
        var extent = Math.Max(Math.Abs(shadow.OffsetX), Math.Abs(shadow.OffsetY))
            + shadow.Spread
            + (float)Math.Ceiling(shadow.Blur * 1.5f)
            + 2f;
        return Math.Max(2, (int)Math.Ceiling(extent));
    }

    private ShadowStyle ResolveShadow(LevelOsdCardUiSettings card)
    {
        var spread = Math.Clamp(
            card.ShadowSpread,
            OverlayMetrics.LevelOsdShadowSpreadMin,
            OverlayMetrics.LevelOsdShadowSpreadMax) * dpiScale;
        var blur = Math.Clamp(
            card.ShadowBlur,
            OverlayMetrics.LevelOsdShadowBlurMin,
            OverlayMetrics.LevelOsdShadowBlurMax) * dpiScale;
        var offsetX = Math.Clamp(
            card.ShadowOffsetX,
            OverlayMetrics.LevelOsdShadowOffsetMin,
            OverlayMetrics.LevelOsdShadowOffsetMax) * dpiScale;
        var offsetY = Math.Clamp(
            card.ShadowOffsetY,
            OverlayMetrics.LevelOsdShadowOffsetMin,
            OverlayMetrics.LevelOsdShadowOffsetMax) * dpiScale;
        var opacity = Math.Clamp(
            card.ShadowOpacity,
            OverlayMetrics.LevelOsdShadowOpacityMin,
            OverlayMetrics.LevelOsdShadowOpacityMax);
        var color = GestureColorParser.Parse(
            card.ShadowColor,
            GestureColorParser.Parse(LevelOsdCardUiSettings.DefaultShadowColor, Color.FromArgb(100, 100, 111)));
        var alpha = (int)Math.Round(color.A * opacity / 100d);
        var visible = alpha > 0 && (blur > 0f || spread > 0f);
        return new ShadowStyle(visible, offsetX, offsetY, spread, blur, alpha, color);
    }

    public void Dispose()
    {
        fadeController.Dispose();
        fadeSurface.Dispose();
    }

    private LevelOsdCardUiSettings GetCard(LevelOsdKind value)
    {
        if (value == LevelOsdKind.Brightness && settings.ShareConfig != false)
        {
            return settings.Volume;
        }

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
        return OverlayMetrics.ResolveCornerRadius(
            bounds,
            style,
            card.CornerRadiusFollowPreset != false,
            card.CornerRadius,
            OverlayMetrics.GetLevelOsdPresetCornerRadius(style),
            dpiScale);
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

    /// <summary>正式 OSD 的脏矩形：卡片外框再扩上统一阴影绘制边距，避免阴影被裁切或残留。</summary>
    internal Rectangle? GetDirtyBounds(Rectangle screenBounds)
    {
        if (GetBounds(screenBounds) is not { } bounds)
        {
            return null;
        }

        var padding = GetShadowPadding(kind);
        return Rectangle.Inflate(bounds, padding, padding);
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
        return OverlayMetrics.ComputeCenteredBounds(screenBounds, workArea, width, height, offsetX, offsetY);
    }

    private void RefreshColors()
    {
        colors = ResolveColors(kind);
    }

    private OverlayCardColors ResolveColors(LevelOsdKind targetKind)
    {
        var accentOverride = targetKind == LevelOsdKind.Brightness && settings.ShareConfig != false
            ? settings.Brightness.AccentColor
            : null;
        return OverlayThemePalette.ResolveLevelOsdColors(
            GetCard(targetKind),
            appearance,
            OverlayThemePalette.ResolveUseDark(appearance),
            targetKind,
            accentOverride);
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
        var hideIcon = card.HideIcon;
        var hideText = card.HideText;
        if (!hideIcon && !hideText)
        {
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
            using (var labelFont = OverlayMetrics.CreateOverlayFont("Segoe UI", Math.Max(8f, 13f * textFactor * u), FontStyle.Bold))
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
        }
        else
        {
            if (!hideIcon)
            {
                var iconBounds = new Rectangle(
                    (int)Math.Round(bounds.Left + ((bounds.Width - iconSize) / 2f)),
                    (int)Math.Round(rowCenterY - (iconSize / 2f)),
                    Math.Max(1, (int)Math.Round(iconSize)),
                    Math.Max(1, (int)Math.Round(iconSize)));
                DrawIcon(graphics, iconBounds, visual.Colors.Accent, visual.Kind, visual.Value, visual.Muted);
            }

            if (!hideText)
            {
                DrawClassicCenteredText(graphics, bounds, visual, rowCenterY, u, textFactor, padding);
            }
        }

        var rowGap = ComputeClassicRowGap(bounds, u, card.ClassicRowGap);
        var trackHeight = Math.Max(2f, 4f * u);
        var track = new RectangleF(
            bounds.Left + padding,
            bounds.Top + ((OverlayMetrics.ClassicRowTop + OverlayMetrics.ClassicRowHeight + rowGap) * u),
            Math.Max(1f, bounds.Width - (padding * 2f)),
            trackHeight);
        DrawTrack(graphics, visual, track);
    }

    /// <summary>隐藏图标后 classic 顶行的标签与读数作为一组水平居中绘制。</summary>
    private static void DrawClassicCenteredText(
        Graphics graphics,
        Rectangle bounds,
        OsdVisual visual,
        float rowCenterY,
        float u,
        float textFactor,
        float padding)
    {
        var labelText = GetKindLabel(visual.Kind);
        var readingText = visual.Muted ? "静音" : $"{visual.Value}%";
        var labelSize = Math.Max(8f, 13f * textFactor * u);
        var readingSize = Math.Max(8f, 30f * textFactor * u);
        using var labelFont = OverlayMetrics.CreateOverlayFont("Segoe UI", labelSize, FontStyle.Bold);
        using var readingFont = OverlayMetrics.CreateOverlayFont("Segoe UI", readingSize, FontStyle.Bold);
        using var measureFormat = CreateTypographicFormat(StringAlignment.Near);
        var labelWidth = graphics.MeasureString(labelText, labelFont, PointF.Empty, measureFormat).Width;
        var readingWidth = graphics.MeasureString(readingText, readingFont, PointF.Empty, measureFormat).Width;
        var gap = 12f * u;
        var total = labelWidth + gap + readingWidth;
        var startX = bounds.Left + Math.Max(padding, (bounds.Width - total) / 2f);
        var rowHeight = Math.Max(48f * u, 60f * u);
        using var labelBrush = new SolidBrush(visual.Colors.OnSurfaceVariant);
        using var readingBrush = new SolidBrush(visual.Colors.OnSurface);
        using var drawFormat = CreateTypographicFormat(StringAlignment.Near);
        graphics.DrawString(
            labelText,
            labelFont,
            labelBrush,
            new RectangleF(startX, rowCenterY - (rowHeight / 2f), Math.Max(1f, labelWidth + 2f), rowHeight),
            drawFormat);
        graphics.DrawString(
            readingText,
            readingFont,
            readingBrush,
            new RectangleF(startX + labelWidth + gap, rowCenterY - (rowHeight / 2f), Math.Max(1f, readingWidth + 2f), rowHeight),
            drawFormat);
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

    /// <summary>
    /// Material 3 Expressive 粗轨：大号读数与图标分居左右两侧，下方 16px 粗轨道 + 44px 高条形手柄与端点圆点。
    /// 圆角 28；静音时进度归零、手柄/读数变灰并显示「静音」。
    /// </summary>
    private void DrawExpressive(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Expressive);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var paddingX = 24f * u;
        var paddingTop = 20f * u;
        var paddingBottom = 22f * u;
        var trackHeight = 44f * u;
        var trackRect = new RectangleF(
            bounds.Left + paddingX,
            bounds.Bottom - paddingBottom - trackHeight,
            Math.Max(1f, bounds.Width - (paddingX * 2f)),
            trackHeight);
        var railInset = 8f * u;
        var railTop = trackRect.Top + (14f * u);
        var railHeight = 16f * u;
        var railRadius = railHeight / 2f;
        var railLeft = trackRect.Left + railInset;
        var railRight = trackRect.Right - railInset;
        var railWidth = Math.Max(1f, railRight - railLeft);
        var ratio = visual.Muted ? 0d : Math.Clamp(visual.Value / 100d, 0d, 1d);

        // 轨道底色取强调色 22% 混入卡片表面；填充为强调色。
        var railBackground = OverlayColor.Mix(visual.Colors.Surface, visual.Colors.Accent, 0.22d);
        FillRoundedRect(graphics, new RectangleF(railLeft, railTop, railWidth, railHeight), railRadius, railBackground);
        var fillWidth = (float)(railWidth * ratio);
        if (fillWidth > 0f)
        {
            FillRoundedRect(graphics, new RectangleF(railLeft, railTop, fillWidth, railHeight), railRadius, visual.Colors.Accent);
        }

        // 端点圆点（文本色 38%）。
        var stopSize = 4f * u;
        var stopColor = OverlayColor.WithAlphaRatio(visual.Colors.OnSurface, 0.38d);
        using (var stopBrush = new SolidBrush(stopColor))
        {
            graphics.FillEllipse(
                stopBrush,
                trackRect.Right - (11f * u) - (stopSize / 2f),
                trackRect.Top + (23f * u) - (stopSize / 2f),
                stopSize,
                stopSize);
        }

        // 16u 宽竖向切口 + 4u 宽手柄，随比例移动。
        var handleCenterX = railLeft + (float)(railWidth * ratio);
        var slotWidth = 16f * u;
        var slotRect = new RectangleF(handleCenterX - (slotWidth / 2f), trackRect.Top, slotWidth, trackHeight);
        using (var slotBrush = new SolidBrush(visual.Colors.Surface))
        {
            graphics.FillRectangle(slotBrush, slotRect);
        }

        var handleWidth = 4f * u;
        var handleRect = new RectangleF(handleCenterX - (handleWidth / 2f), trackRect.Top, handleWidth, trackHeight);
        FillRoundedRect(
            graphics,
            handleRect,
            Math.Min(handleWidth / 2f, 2f * u),
            visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent);

        // 顶部：图标在左、数字在右，分居两侧；隐藏任一侧时剩余内容水平居中。
        var hideIcon = card.HideIcon;
        var hideText = card.HideText;
        var headTop = bounds.Top + paddingTop;
        var headHeight = 44f * u;
        var headCenterY = headTop + (headHeight / 2f);
        var iconSize = 28f * iconFactor * u;
        var iconLeft = hideText
            ? bounds.Left + ((bounds.Width - iconSize) / 2f)
            : bounds.Left + paddingX;
        var iconRect = new RectangleF(iconLeft, headCenterY - (iconSize / 2f), iconSize, iconSize);
        if (!hideIcon)
        {
            DrawIcon(
                graphics,
                Rectangle.Round(iconRect),
                visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent,
                visual.Kind,
                visual.Value,
                visual.Muted);
        }

        if (!hideText)
        {
            var centered = hideIcon;
            var readingLeft = centered ? bounds.Left + paddingX : iconRect.Right + (12f * u);
            var readingRight = bounds.Right - paddingX;
            var readingHeight = Math.Max(headHeight, 44f * u * Math.Max(1f, textFactor));
            var readingRect = new RectangleF(
                readingLeft,
                headCenterY - (readingHeight / 2f),
                Math.Max(1f, readingRight - readingLeft),
                readingHeight);
            DrawExpressiveReading(
                graphics,
                visual,
                readingRect,
                textFactor * u,
                centered ? StringAlignment.Center : StringAlignment.Far);
        }
    }

    /// <summary>Expressive 读数：数字细字重 + 小号 % 单位，静音时缩小为「静音」。</summary>
    private static void DrawExpressiveReading(
        Graphics graphics,
        OsdVisual visual,
        RectangleF rect,
        float scale,
        StringAlignment alignment = StringAlignment.Far)
    {
        if (visual.Muted)
        {
            using var mutedFont = OverlayMetrics.CreateOverlayFont("Segoe UI", Math.Max(8f, 24f * scale), FontStyle.Regular);
            using var mutedBrush = new SolidBrush(visual.Colors.OnSurfaceVariant);
            using var mutedFormat = CreateTypographicFormat(alignment);
            graphics.DrawString("静音", mutedFont, mutedBrush, rect, mutedFormat);
            return;
        }

        var numberSize = Math.Max(8f, 40f * scale);
        var unitSize = Math.Max(8f, 18f * scale);
        var numberText = visual.Value.ToString(CultureInfo.InvariantCulture);
        const string unitText = "%";
        using var measureFormat = CreateTypographicFormat(StringAlignment.Near);

        float numberWidth;
        float unitWidth;
        using (var measureNumberFont = OverlayMetrics.CreateOverlayFont("Segoe UI", numberSize, FontStyle.Regular))
        using (var measureUnitFont = OverlayMetrics.CreateOverlayFont("Segoe UI", unitSize, FontStyle.Regular))
        {
            numberWidth = graphics.MeasureString(numberText, measureNumberFont, PointF.Empty, measureFormat).Width;
            unitWidth = graphics.MeasureString(unitText, measureUnitFont, PointF.Empty, measureFormat).Width;
            var baseGap = Math.Max(1f, 2f * scale);
            var baseTotal = numberWidth + baseGap + unitWidth;
            if (baseTotal > rect.Width && baseTotal > 0f)
            {
                var factor = Math.Max(0.1f, rect.Width / baseTotal);
                numberSize = Math.Max(8f, numberSize * factor);
                unitSize = Math.Max(8f, unitSize * factor);
            }
        }

        // 字体缩放后按实际字号重新测量，避免 hinting/字距差异让读数偏移或挤进单位。
        using var numberFont = OverlayMetrics.CreateOverlayFont("Segoe UI", numberSize, FontStyle.Regular);
        using var unitFont = OverlayMetrics.CreateOverlayFont("Segoe UI", unitSize, FontStyle.Regular);
        numberWidth = graphics.MeasureString(numberText, numberFont, PointF.Empty, measureFormat).Width;
        unitWidth = graphics.MeasureString(unitText, unitFont, PointF.Empty, measureFormat).Width;

        var gap = Math.Max(1f, 2f * scale);
        var total = numberWidth + gap + unitWidth;
        if (total > rect.Width && rect.Width > numberWidth + unitWidth)
        {
            gap = Math.Max(0.5f, rect.Width - numberWidth - unitWidth);
            total = numberWidth + gap + unitWidth;
        }

        var startX = alignment switch
        {
            StringAlignment.Center => rect.Left + Math.Max(0f, (rect.Width - total) / 2f),
            StringAlignment.Near => rect.Left,
            _ => Math.Max(rect.Left, rect.Right - total)
        };
        using var numberBrush = new SolidBrush(visual.Colors.OnSurface);
        using var unitBrush = new SolidBrush(visual.Colors.OnSurfaceVariant);
        // 必须沿用 GenericTypographic：默认 StringFormat 会额外加约 1/6 em 的内边距并裁掉窄矩形里的数字。
        using var drawFormat = CreateTypographicFormat(StringAlignment.Near);
        var numberLeft = startX;
        var unitLeft = startX + numberWidth + gap;
        graphics.DrawString(
            numberText,
            numberFont,
            numberBrush,
            new RectangleF(numberLeft, rect.Top, Math.Max(1f, rect.Right - numberLeft), rect.Height),
            drawFormat);
        graphics.DrawString(
            unitText,
            unitFont,
            unitBrush,
            new RectangleF(unitLeft, rect.Top, Math.Max(1f, rect.Right - unitLeft), rect.Height),
            drawFormat);
    }

    private static StringFormat CreateTypographicFormat(StringAlignment alignment)
    {
        var format = (StringFormat)StringFormat.GenericTypographic.Clone();
        format.Alignment = alignment;
        format.LineAlignment = StringAlignment.Center;
        format.Trimming = StringTrimming.None;
        format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        return format;
    }

    /// <summary>
    /// Liquid Glass 胶囊：上下渐变玻璃表面 + 圆形渐变徽章 + 渐变进度条，无描边/内高光/发光。
    /// 静音时徽章变灰、进度归零显示「静音」。
    /// </summary>
    private void DrawMinimal(Graphics graphics, Rectangle bounds, float radius, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Minimal);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);

        var surface = visual.Colors.Surface;
        var light = IsLightSurface(surface);
        var top = MixWithAlpha(surface, Color.White, light ? 0.35d : 0.16d, surface.A);
        var bottom = MixWithAlpha(surface, Color.Black, light ? 0.06d : 0.12d, surface.A);
        using (var surfacePath = OverlayGeometry.RoundedRect(bounds, radius))
        using (var surfaceBrush = new LinearGradientBrush(
            new RectangleF(bounds.Left, bounds.Top, Math.Max(1f, bounds.Width), Math.Max(1f, bounds.Height)),
            top,
            bottom,
            LinearGradientMode.Vertical))
        {
            graphics.FillPath(surfaceBrush, surfacePath);
        }

        var paddingLeft = 10f * u;
        var paddingRight = 16f * u;
        var centerY = bounds.Top + (bounds.Height / 2f);
        var badgeSize = 34f * u;
        var iconSize = 18f * iconFactor * u;
        var readingSize = Math.Max(8f, (visual.Muted ? 14f : 16f) * textFactor * u);
        var trackHeight = Math.Max(2f, 6f * u);
        var hideIcon = card.HideIcon;
        var hideText = card.HideText;
        if (!hideIcon && !hideText)
        {
            var badgeRect = new RectangleF(bounds.Left + paddingLeft, centerY - (badgeSize / 2f), badgeSize, badgeSize);
            DrawMinimalBadge(graphics, badgeRect, iconSize, visual);

            var readingWidth = 48f * Math.Max(1f, textFactor) * u;
            var readingRect = new RectangleF(bounds.Right - paddingRight - readingWidth, bounds.Top, readingWidth, bounds.Height);
            DrawMinimalReading(graphics, visual, readingRect, readingSize, StringAlignment.Far);

            var trackLeft = badgeRect.Right + (12f * u);
            var trackRight = readingRect.Left - (12f * u);
            if (trackRight - trackLeft > trackHeight)
            {
                var track = new RectangleF(trackLeft, centerY - (trackHeight / 2f), trackRight - trackLeft, trackHeight);
                DrawLiquidTrack(graphics, visual, track);
            }

            return;
        }

        var trackInset = paddingRight;
        var trackWidth = Math.Max(1f, bounds.Width - (trackInset * 2f));
        if (hideIcon && hideText)
        {
            var centeredTrack = new RectangleF(bounds.Left + trackInset, centerY - (trackHeight / 2f), trackWidth, trackHeight);
            DrawLiquidTrack(graphics, visual, centeredTrack);
            return;
        }

        // 隐藏任一侧后剩余内容居中，进度条保留为底部细条。
        var bottomTrackTop = bounds.Bottom - (8f * u) - trackHeight;
        if (trackWidth > trackHeight)
        {
            DrawLiquidTrack(
                graphics,
                visual,
                new RectangleF(bounds.Left + trackInset, bottomTrackTop, trackWidth, trackHeight));
        }

        var contentBottom = bottomTrackTop - (4f * u);
        var contentHeight = Math.Max(1f, contentBottom - bounds.Top);
        var contentCenterY = bounds.Top + (contentHeight / 2f);
        if (!hideIcon)
        {
            var badgeRect = new RectangleF(
                bounds.Left + ((bounds.Width - badgeSize) / 2f),
                contentCenterY - (badgeSize / 2f),
                badgeSize,
                badgeSize);
            DrawMinimalBadge(graphics, badgeRect, iconSize, visual);
        }

        if (!hideText)
        {
            var readingRect = new RectangleF(
                bounds.Left + paddingRight,
                bounds.Top,
                Math.Max(1f, bounds.Width - (paddingRight * 2f)),
                contentHeight);
            DrawMinimalReading(graphics, visual, readingRect, readingSize, StringAlignment.Center);
        }
    }

    private void DrawMinimalBadge(Graphics graphics, RectangleF badgeRect, float iconSize, OsdVisual visual)
    {
        var accent = visual.Colors.Accent;
        var badgeStart = visual.Muted ? Color.FromArgb(0x8F, 0x92, 0x9C) : OverlayColor.Mix(accent, Color.White, 0.32d);
        var badgeEnd = visual.Muted ? Color.FromArgb(0x66, 0x6A, 0x75) : accent;
        using (var badgeBrush = new LinearGradientBrush(
            new RectangleF(badgeRect.X - 1f, badgeRect.Y - 1f, badgeRect.Width + 2f, badgeRect.Height + 2f),
            badgeStart,
            badgeEnd,
            LinearGradientMode.ForwardDiagonal))
        {
            graphics.FillEllipse(badgeBrush, badgeRect);
        }

        var iconRect = new RectangleF(
            badgeRect.X + ((badgeRect.Width - iconSize) / 2f),
            badgeRect.Y + ((badgeRect.Height - iconSize) / 2f),
            iconSize,
            iconSize);
        var iconColor = visual.Muted
            ? Color.White
            : visual.Kind == LevelOsdKind.Brightness
                ? Color.FromArgb(0x3A, 0x2B, 0x00)
                : Color.White;
        DrawIcon(graphics, Rectangle.Round(iconRect), iconColor, visual.Kind, visual.Value, visual.Muted);
    }

    private void DrawMinimalReading(
        Graphics graphics,
        OsdVisual visual,
        RectangleF rect,
        float fontSize,
        StringAlignment alignment)
    {
        DrawReading(
            graphics,
            visual,
            rect,
            fontSize,
            alignment,
            FontStyle.Regular,
            visual.Muted ? visual.Colors.OnSurfaceVariant : (Color?)null,
            "Segoe UI Semibold");
    }

    /// <summary>极简分段：上方 44px 大图标、下方 16 段圆角分段条，无文字无数字。</summary>
    private void DrawSegmented(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Segmented);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var iconSize = 44f * iconFactor * u;
        var segmentWidth = 6f * u;
        var segmentHeight = 7f * u;
        var gap = 4f * u;
        var segmentsWidth = (SegmentedSegmentCount * segmentWidth) + ((SegmentedSegmentCount - 1) * gap);
        var iconGap = 16f * u;
        var active = visual.Muted
            ? 0
            : Math.Clamp(
                (int)Math.Round(Math.Clamp(visual.Value / 100d, 0d, 1d) * SegmentedSegmentCount, MidpointRounding.AwayFromZero),
                0,
                SegmentedSegmentCount);
        var segmentsLeft = bounds.Left + ((bounds.Width - segmentsWidth) / 2f);
        float segmentsTop;
        if (card.HideIcon)
        {
            segmentsTop = bounds.Top + ((bounds.Height - segmentHeight) / 2f);
        }
        else
        {
            var contentHeight = iconSize + iconGap + segmentHeight;
            var contentTop = bounds.Top + ((bounds.Height - contentHeight) / 2f);
            var iconRect = new RectangleF(bounds.Left + ((bounds.Width - iconSize) / 2f), contentTop, iconSize, iconSize);
            DrawIcon(
                graphics,
                Rectangle.Round(iconRect),
                visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent,
                visual.Kind,
                visual.Value,
                visual.Muted);
            segmentsTop = iconRect.Bottom + iconGap;
        }
        for (var index = 0; index < SegmentedSegmentCount; index++)
        {
            var x = segmentsLeft + (index * (segmentWidth + gap));
            FillRoundedRect(
                graphics,
                new RectangleF(x, segmentsTop, segmentWidth, segmentHeight),
                segmentHeight / 2f,
                index < active ? visual.Colors.Accent : visual.Colors.Track);
        }
    }

    /// <summary>环形进度：圆环从 12 点方向顺时针显示当前值，中心为图标 + 小字读数；静音时隐藏进度环。</summary>
    private void DrawRing(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Ring);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var centerX = bounds.Left + (bounds.Width / 2f);
        var centerY = bounds.Top + (bounds.Height / 2f);
        var ringRadius = 64f * u;
        var strokeWidth = Math.Max(2f, 9f * u);
        var ringRect = new RectangleF(centerX - ringRadius, centerY - ringRadius, ringRadius * 2f, ringRadius * 2f);
        using (var trackPen = new Pen(visual.Colors.Track, strokeWidth))
        {
            graphics.DrawEllipse(trackPen, ringRect);
        }

        var ratio = visual.Muted ? 0d : Math.Clamp(visual.Value / 100d, 0d, 1d);
        if (ratio > 0d)
        {
            using var fillPen = new Pen(visual.Colors.Accent, strokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            if (ratio >= 0.999d)
            {
                graphics.DrawEllipse(fillPen, ringRect);
            }
            else
            {
                graphics.DrawArc(fillPen, ringRect, -90f, (float)(360d * ratio));
            }
        }

        var iconSize = 46f * iconFactor * u;
        var readingSize = Math.Max(8f, (visual.Muted ? 12f : 13f) * textFactor * u);
        var readingHeight = Math.Max(readingSize * 1.35f, 16f * u);
        var hideIcon = card.HideIcon;
        var hideText = card.HideText;
        if (!hideIcon && !hideText)
        {
            var contentHeight = iconSize + (6f * u) + readingHeight;
            var contentTop = centerY - (contentHeight / 2f);
            var iconRect = new RectangleF(centerX - (iconSize / 2f), contentTop, iconSize, iconSize);
            DrawIcon(
                graphics,
                Rectangle.Round(iconRect),
                visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent,
                visual.Kind,
                visual.Value,
                visual.Muted);

            var readingRect = new RectangleF(bounds.Left, iconRect.Bottom + (6f * u), bounds.Width, readingHeight);
            DrawRingReading(graphics, visual, readingRect, readingSize);
            return;
        }

        if (!hideIcon)
        {
            var iconRect = new RectangleF(centerX - (iconSize / 2f), centerY - (iconSize / 2f), iconSize, iconSize);
            DrawIcon(
                graphics,
                Rectangle.Round(iconRect),
                visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent,
                visual.Kind,
                visual.Value,
                visual.Muted);
        }

        if (!hideText)
        {
            var readingRect = new RectangleF(
                bounds.Left,
                centerY - (readingHeight / 2f),
                bounds.Width,
                readingHeight);
            DrawRingReading(graphics, visual, readingRect, readingSize);
        }
    }

    private void DrawRingReading(Graphics graphics, OsdVisual visual, RectangleF rect, float readingSize)
    {
        DrawReading(
            graphics,
            visual,
            rect,
            readingSize,
            StringAlignment.Center,
            FontStyle.Regular,
            visual.Colors.OnSurfaceVariant,
            "Segoe UI Semibold");
    }

    /// <summary>
    /// Fluent 2 原生卡片：320×64、圆角 14；去掉文字标签与描边/内高光，只保留左侧图标、
    /// 6px 圆角进度条与右侧读数；静音时显示「静音」且进度为 0。
    /// </summary>
    private void DrawFluent(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        var card = GetCard(visual.Kind);
        var u = GetUnit(bounds, OverlayCardStyle.Fluent);
        var textFactor = ResolveRenderScaleFactor(card.TextScale);
        var iconFactor = ResolveRenderScaleFactor(card.IconScale);
        var centerY = bounds.Top + (bounds.Height / 2f);
        var padding = 18f * u;
        var iconSize = 24f * iconFactor * u;
        var readingSize = Math.Max(8f, (visual.Muted ? 16f : 19f) * textFactor * u);
        var trackHeight = Math.Max(2f, 6f * u);
        var hideIcon = card.HideIcon;
        var hideText = card.HideText;
        if (!hideIcon && !hideText)
        {
            var iconBounds = new Rectangle(
                (int)Math.Round(bounds.Left + padding),
                (int)Math.Round(centerY - (iconSize / 2f)),
                Math.Max(1, (int)Math.Round(iconSize)),
                Math.Max(1, (int)Math.Round(iconSize)));
            DrawFluentIcon(graphics, iconBounds, visual);

            var readingWidth = 52f * Math.Max(1f, textFactor) * u;
            var readingRect = new RectangleF(bounds.Right - padding - readingWidth, bounds.Top, readingWidth, bounds.Height);
            DrawFluentReading(graphics, visual, readingRect, readingSize, StringAlignment.Far);

            var trackLeft = iconBounds.Right + (14f * u);
            var trackRight = readingRect.Left - (14f * u);
            if (trackRight - trackLeft > trackHeight)
            {
                var track = new RectangleF(trackLeft, centerY - (trackHeight / 2f), trackRight - trackLeft, trackHeight);
                DrawProgressTrack(graphics, visual, track);
            }

            return;
        }

        var trackWidth = Math.Max(1f, bounds.Width - (padding * 2f));
        if (hideIcon && hideText)
        {
            var centeredTrack = new RectangleF(bounds.Left + padding, centerY - (trackHeight / 2f), trackWidth, trackHeight);
            DrawProgressTrack(graphics, visual, centeredTrack);
            return;
        }

        // 隐藏任一侧后剩余内容居中，进度条保留为底部细条。
        var bottomTrackTop = bounds.Bottom - (10f * u) - trackHeight;
        if (trackWidth > trackHeight)
        {
            DrawProgressTrack(
                graphics,
                visual,
                new RectangleF(bounds.Left + padding, bottomTrackTop, trackWidth, trackHeight));
        }

        var contentBottom = bottomTrackTop - (4f * u);
        var contentHeight = Math.Max(1f, contentBottom - bounds.Top);
        var contentCenterY = bounds.Top + (contentHeight / 2f);
        if (!hideIcon)
        {
            var iconBounds = new Rectangle(
                (int)Math.Round(bounds.Left + ((bounds.Width - iconSize) / 2f)),
                (int)Math.Round(contentCenterY - (iconSize / 2f)),
                Math.Max(1, (int)Math.Round(iconSize)),
                Math.Max(1, (int)Math.Round(iconSize)));
            DrawFluentIcon(graphics, iconBounds, visual);
        }

        if (!hideText)
        {
            var readingRect = new RectangleF(
                bounds.Left + padding,
                bounds.Top,
                Math.Max(1f, bounds.Width - (padding * 2f)),
                contentHeight);
            DrawFluentReading(graphics, visual, readingRect, readingSize, StringAlignment.Center);
        }
    }

    private void DrawFluentIcon(Graphics graphics, Rectangle bounds, OsdVisual visual)
    {
        DrawIcon(
            graphics,
            bounds,
            visual.Muted ? visual.Colors.OnSurfaceVariant : visual.Colors.Accent,
            visual.Kind,
            visual.Value,
            visual.Muted);
    }

    private void DrawFluentReading(
        Graphics graphics,
        OsdVisual visual,
        RectangleF rect,
        float fontSize,
        StringAlignment alignment)
    {
        DrawReading(
            graphics,
            visual,
            rect,
            fontSize,
            alignment,
            FontStyle.Regular,
            visual.Muted ? visual.Colors.OnSurfaceVariant : (Color?)null,
            "Segoe UI Semibold");
    }

    private static void DrawProgressTrack(Graphics graphics, OsdVisual visual, RectangleF track)
    {
        var radius = track.Height / 2f;
        FillRoundedRect(graphics, track, radius, visual.Colors.Track);
        var fillWidth = visual.Muted ? 0f : (float)(track.Width * Math.Clamp(visual.Value / 100d, 0d, 1d));
        if (fillWidth <= 0f)
        {
            return;
        }

        fillWidth = Math.Max(track.Height, Math.Min(track.Width, fillWidth));
        FillRoundedRect(graphics, new RectangleF(track.Left, track.Top, fillWidth, track.Height), radius, visual.Colors.Accent);
    }

    private static void DrawLiquidTrack(Graphics graphics, OsdVisual visual, RectangleF track)
    {
        var radius = track.Height / 2f;
        FillRoundedRect(graphics, track, radius, visual.Colors.Track);
        var fillWidth = visual.Muted ? 0f : (float)(track.Width * Math.Clamp(visual.Value / 100d, 0d, 1d));
        if (fillWidth <= 0f)
        {
            return;
        }

        fillWidth = Math.Max(track.Height, Math.Min(track.Width, fillWidth));
        var fill = new RectangleF(track.Left, track.Top, fillWidth, track.Height);
        var end = OverlayColor.Mix(visual.Colors.Accent, Color.White, 0.38d);
        using var fillPath = OverlayGeometry.RoundedRect(fill, radius);
        using var fillBrush = new LinearGradientBrush(
            new RectangleF(fill.X, fill.Y, Math.Max(1f, fill.Width), Math.Max(1f, fill.Height)),
            visual.Colors.Accent,
            end,
            LinearGradientMode.Horizontal);
        graphics.FillPath(fillBrush, fillPath);
    }

    /// <summary>
    /// 所有 OSD 造型统一的一层外阴影：按 CSS box-shadow 语义绘制偏移、扩散、模糊与不透明度；
    /// 先绘制阴影形状到临时位图，再做三次盒式模糊近似高斯（σ ≈ blur / 2），仅绘制在卡片轮廓之外。
    /// </summary>
    private static void DrawShadow(
        Graphics graphics,
        Rectangle bounds,
        float radius,
        int shadowPadding,
        ShadowStyle shadow)
    {
        if (!shadow.Visible)
        {
            return;
        }

        var surfaceBounds = Rectangle.Inflate(bounds, shadowPadding, shadowPadding);
        if (surfaceBounds.Width <= 0 || surfaceBounds.Height <= 0)
        {
            return;
        }

        using var shadowBitmap = new Bitmap(surfaceBounds.Width, surfaceBounds.Height, PixelFormat.Format32bppArgb);
        using (var shadowGraphics = Graphics.FromImage(shadowBitmap))
        {
            shadowGraphics.Clear(Color.Transparent);
            shadowGraphics.SmoothingMode = SmoothingMode.AntiAlias;
            shadowGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var shadowRect = RectangleF.Inflate(bounds, shadow.Spread, shadow.Spread);
            shadowRect.Offset(shadow.OffsetX - surfaceBounds.Left, shadow.OffsetY - surfaceBounds.Top);
            using var path = OverlayGeometry.RoundedRect(shadowRect, radius + shadow.Spread);
            using var brush = new SolidBrush(Color.FromArgb(shadow.Alpha, shadow.Color.R, shadow.Color.G, shadow.Color.B));
            shadowGraphics.FillPath(brush, path);
        }

        if (shadow.Blur > 0f)
        {
            BoxBlurAlpha(shadowBitmap, shadow.Blur, shadow.Color);
        }

        var state = graphics.Save();
        try
        {
            // 阴影只绘制在卡片轮廓之外，避免半透明卡片下方透出阴影。
            using var cardPath = OverlayGeometry.RoundedRect(bounds, radius);
            graphics.SetClip(cardPath, CombineMode.Exclude);
            graphics.DrawImageUnscaled(shadowBitmap, surfaceBounds.Left, surfaceBounds.Top);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private static void BoxBlurAlpha(Bitmap bitmap, float blurRadius, Color color)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var window = Math.Max(3, (int)Math.Round(blurRadius));
        const int passes = 3;
        var data = bitmap.LockBits(
            new Rectangle(0, 0, width, height),
            ImageLockMode.ReadWrite,
            PixelFormat.Format32bppArgb);
        try
        {
            var stride = Math.Abs(data.Stride);
            var rowInts = stride / 4;
            var pixels = new int[rowInts * height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

            var alpha = new byte[width * height];
            for (var y = 0; y < height; y++)
            {
                var row = y * rowInts;
                for (var x = 0; x < width; x++)
                {
                    alpha[(y * width) + x] = (byte)(pixels[row + x] >>> 24);
                }
            }

            var scratch = new byte[alpha.Length];
            var line = new byte[Math.Max(width, height)];
            var blurred = new byte[line.Length];
            for (var pass = 0; pass < passes; pass++)
            {
                for (var y = 0; y < height; y++)
                {
                    var rowOffset = y * width;
                    Array.Copy(alpha, rowOffset, line, 0, width);
                    BlurLine(line, blurred, width, window);
                    Array.Copy(blurred, 0, scratch, rowOffset, width);
                }

                for (var x = 0; x < width; x++)
                {
                    for (var y = 0; y < height; y++)
                    {
                        line[y] = scratch[(y * width) + x];
                    }

                    BlurLine(line, blurred, height, window);
                    for (var y = 0; y < height; y++)
                    {
                        alpha[(y * width) + x] = blurred[y];
                    }
                }
            }

            // 阴影为单色形状，模糊后原形状外像素的 RGB 仍为 0；统一重写为阴影色，避免扩散出的半透明边缘发黑。
            var rgb = ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
            for (var y = 0; y < height; y++)
            {
                var row = y * rowInts;
                for (var x = 0; x < width; x++)
                {
                    var blurredAlpha = alpha[(y * width) + x];
                    pixels[row + x] = blurredAlpha == 0
                        ? 0
                        : (int)(((uint)blurredAlpha << 24) | rgb);
                }
            }

            Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static void BlurLine(byte[] source, byte[] destination, int length, int window)
    {
        if (length <= 0)
        {
            return;
        }

        var radius = Math.Max(0, (window - 1) / 2);
        if (radius <= 0)
        {
            Array.Copy(source, destination, length);
            return;
        }

        var diameter = (radius * 2) + 1;
        var sum = 0;
        for (var offset = -radius; offset <= radius; offset++)
        {
            sum += source[Math.Clamp(offset, 0, length - 1)];
        }

        for (var index = 0; index < length; index++)
        {
            destination[index] = (byte)((sum + (diameter / 2)) / diameter);
            sum += source[Math.Clamp(index + radius + 1, 0, length - 1)]
                - source[Math.Clamp(index - radius, 0, length - 1)];
        }
    }

    private static void FillRoundedRect(Graphics graphics, RectangleF rect, float radius, Color color)
    {
        if (rect.Width <= 0f || rect.Height <= 0f)
        {
            return;
        }

        using var path = OverlayGeometry.RoundedRect(rect, Math.Max(0f, radius));
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
    }

    private static bool IsLightSurface(Color color)
    {
        return (0.299d * color.R) + (0.587d * color.G) + (0.114d * color.B) >= 150d;
    }

    private static Color MixWithAlpha(Color from, Color to, double amount, int alpha)
    {
        var mixed = OverlayColor.Mix(from, to, amount);
        return Color.FromArgb(Math.Clamp(alpha, 0, 255), mixed.R, mixed.G, mixed.B);
    }

    private void DrawReading(
        Graphics graphics,
        OsdVisual visual,
        RectangleF rect,
        float fontSize,
        StringAlignment alignment,
        FontStyle fontStyle = FontStyle.Bold,
        Color? colorOverride = null,
        string familyName = "Segoe UI")
    {
        using var font = OverlayMetrics.CreateOverlayFont(familyName, Math.Max(8f, fontSize), fontStyle);
        using var brush = new SolidBrush(colorOverride ?? visual.Colors.OnSurface);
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

    private static LevelOsdUiSettings NormalizeSettings(LevelOsdUiSettings? value)
    {
        value ??= new LevelOsdUiSettings();
        return new LevelOsdUiSettings
        {
            Enabled = value.Enabled ?? true,
            ShareConfig = value.ShareConfig ?? true,
            Volume = GestureConfigNormalizer.NormalizeLevelOsdCard(value.Volume, brightness: false),
            Brightness = GestureConfigNormalizer.NormalizeLevelOsdCard(value.Brightness, brightness: true)
        };
    }

    private readonly record struct ShadowStyle(
        bool Visible,
        float OffsetX,
        float OffsetY,
        float Spread,
        float Blur,
        int Alpha,
        Color Color);

    private readonly record struct OsdVisual(LevelOsdKind Kind, int Value, bool Muted, OverlayCardColors Colors);

    private static bool IsFeatureEnabled(bool? enabled) => enabled != false;
}
