using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class GestureHintRenderer : IDisposable
{
    private const int MinimumWidth = 120;
    private const string PreviewTitle = "触发的规则";
    private const string PreviewGesturePath = "↗";
    private const string DirectionSymbolsFontFamily = "Segoe UI Symbol";
    private static readonly string[] CjkFontCandidates =
    [
        "Microsoft YaHei UI",
        "Microsoft YaHei",
        "SimSun",
        "Segoe UI"
    ];
    private static readonly Dictionary<string, bool> CjkFamilySupportCache = new(StringComparer.OrdinalIgnoreCase);
    private static string? cachedCjkFontFamily;

    private readonly OverlayFadeController fadeController;
    private readonly StringFormat textFormat = CreateLayoutFormat();
    private readonly StringFormat measureTextFormat = CreateLayoutFormat();
    private readonly FadeOverlaySurface fadeSurface = new();
    private readonly float dpiScale;
    private GestureHintUiSettings settings = new();
    private AppearanceUiSettings appearance = new();
    private OverlayCardColors colors;
    private string title = "";
    private string gesturePathSymbol = "";
    private GestureHintContentKind contentKind = GestureHintContentKind.Rule;
    private Point anchor;

    public GestureHintRenderer(Action requestRedraw, Action requestHide, float dpiScale = 1f)
    {
        this.dpiScale = Math.Max(1f, dpiScale);
        fadeController = new OverlayFadeController(
            () => HasHint,
            () => settings.FadeDurationMs,
            opacity => Opacity = opacity,
            requestRedraw,
            requestHide);
        ApplySettings(settings);
    }

    public bool HasHint { get; private set; }

    /// <summary>当前提示是否为未匹配预览（方向箭头或彩蛋短语，松手/取消时需立即清除）。</summary>
    public bool IsDirectionSymbolsHint => HasHint && contentKind != GestureHintContentKind.Rule;

    /// <summary>当前未匹配预览是否为超长方向的彩蛋短语。</summary>
    internal bool IsEasterEggPhraseHint => HasHint && contentKind == GestureHintContentKind.EasterEggPhrase;

    /// <summary>当前提示标题实际使用的字体族（便于测试验证箭头/中文短语字体选择）。</summary>
    internal string ActiveTitleFontFamily => ResolveTitleFontFamily(contentKind, title);

    public bool IsTiming => fadeController.IsTiming;

    public byte Opacity { get; private set; } = 255;

    public void ResetOpacity()
    {
        Opacity = 255;
    }

    public void ApplySettings(GestureHintUiSettings? value)
    {
        settings = NormalizeSettings(value);
        RefreshColors();
    }

    public void ApplyAppearance(AppearanceUiSettings? value)
    {
        appearance = value ?? new AppearanceUiSettings();
        RefreshColors();
    }

    public void Show(string ruleName, Point value, bool autoHide, string? gesturePath = null)
    {
        fadeController.Stop();
        Opacity = 255;
        title = string.IsNullOrWhiteSpace(ruleName) ? "已触发" : ruleName;
        gesturePathSymbol = gesturePath ?? "";
        contentKind = GestureHintContentKind.Rule;
        anchor = value;
        HasHint = true;

        if (autoHide)
        {
            ScheduleAutoHide();
        }
    }

    /// <summary>
    /// 显示“仅方向箭头”的未匹配手势预览：主体为绘制路径的 8 方向箭头（如 ↑→），
    /// 不显示规则名，也不在右侧绘制手势路径徽章/文字。
    /// </summary>
    public void ShowDirectionSymbols(string directionSymbols, Point value)
    {
        ShowUnmatched(directionSymbols, value, GestureHintContentKind.DirectionSymbols);
    }

    /// <summary>
    /// 显示超过方向阈值后的内部彩蛋中文短语：与方向预览一样不走自动隐藏、松手立即清除，
    /// 标题改用支持中文的字体，宽高始终按内容自适应并夹紧到工作区。
    /// </summary>
    public void ShowEasterEggPhrase(string phrase, Point value)
    {
        ShowUnmatched(phrase, value, GestureHintContentKind.EasterEggPhrase);
    }

    internal void ShowUnmatchedHint(UnmatchedGestureHintContent content, Point value)
    {
        ShowUnmatched(
            content.Text,
            value,
            content.IsEasterEggPhrase ? GestureHintContentKind.EasterEggPhrase : GestureHintContentKind.DirectionSymbols);
    }

    private void ShowUnmatched(string text, Point value, GestureHintContentKind kind)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        fadeController.Stop();
        Opacity = 255;
        title = text;
        gesturePathSymbol = "";
        contentKind = kind;
        anchor = value;
        HasHint = true;
    }

    public bool TryExtendAutoHide()
    {
        if (!HasHint || !fadeController.IsAutoHideScheduled || fadeController.IsFading)
        {
            return false;
        }

        fadeController.RestartAutoHide(settings.DisplayDurationMs);
        return true;
    }

    public void ScheduleAutoHide()
    {
        if (!HasHint || fadeController.IsTiming)
        {
            return;
        }

        fadeController.ScheduleAutoHide(settings.DisplayDurationMs);
    }

    public bool Clear()
    {
        if (!HasHint)
        {
            return false;
        }

        fadeController.Stop();
        HasHint = false;
        Opacity = 255;
        title = "";
        gesturePathSymbol = "";
        contentKind = GestureHintContentKind.Rule;
        return true;
    }

    public Rectangle? GetBounds(Graphics graphics, Rectangle screenBounds)
    {
        return HasHint
            ? Rectangle.Inflate(ResolveBounds(graphics, screenBounds), 2, 2)
            : null;
    }

    public void Draw(Graphics graphics, Rectangle screenBounds)
    {
        if (!HasHint)
        {
            return;
        }

        var bounds = ResolveBounds(graphics, screenBounds);
        Render(graphics, bounds);
    }

    internal void Render(Graphics graphics, Rectangle bounds)
    {
        RenderCore(graphics, bounds, title, ResolveVisibleGesturePath(gesturePathSymbol), Opacity, contentKind);
    }

    /// <summary>
    /// 全屏定位模式下的预览绘制：使用与正式提示相同的造型/颜色/字体与示例内容，始终不透明，
    /// 但不影响正在计时的正式提示状态。
    /// </summary>
    internal void RenderPreview(Graphics graphics, Rectangle bounds)
    {
        RenderCore(graphics, bounds, PreviewTitle, ResolveVisibleGesturePath(PreviewGesturePath), byte.MaxValue, GestureHintContentKind.Rule);
    }

    /// <summary>关闭「显示手势路径」后返回空串，使量宽、布局与绘制都不预留路径空间、不画路径文字或徽章。</summary>
    private string ResolveVisibleGesturePath(string path)
    {
        return settings.ShowGesturePath ? path : "";
    }

    private void RenderCore(Graphics graphics, Rectangle bounds, string text, string path, byte opacity, GestureHintContentKind kind)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var style = ResolveCardStyle();
        var surfaceBounds = Rectangle.Inflate(bounds, 2, 2);
        fadeSurface.Draw(graphics, surfaceBounds, opacity, surfaceGraphics =>
        {
            using var bubblePath = OverlayGeometry.RoundedRect(bounds, ResolveCornerRadius(bounds, style));
            using var backgroundBrush = new SolidBrush(colors.Surface);
            surfaceGraphics.FillPath(backgroundBrush, bubblePath);

            switch (style)
            {
                case OverlayCardStyle.Expressive:
                    DrawExpressive(surfaceGraphics, bounds, text, path, kind);
                    break;
                case OverlayCardStyle.Fluent:
                    DrawSingleLinePathStyle(surfaceGraphics, bounds, text, path, kind, OverlayCardStyle.Fluent, gapFactor: 8f);
                    break;
                case OverlayCardStyle.Minimal:
                    DrawMinimal(surfaceGraphics, bounds, text, kind);
                    break;
                default:
                    DrawSingleLinePathStyle(surfaceGraphics, bounds, text, path, kind, OverlayCardStyle.Classic, gapFactor: 10f);
                    break;
            }
        });
    }

    public void Dispose()
    {
        fadeController.Dispose();
        textFormat.Dispose();
        measureTextFormat.Dispose();
        fadeSurface.Dispose();
    }

    /// <summary>使用更接近浏览器排印的紧凑 StringFormat，供 DrawString 复用。</summary>
    private static StringFormat CreateLayoutFormat()
    {
        var format = (StringFormat)StringFormat.GenericTypographic.Clone();
        format.Alignment = StringAlignment.Near;
        format.LineAlignment = StringAlignment.Center;
        format.Trimming = StringTrimming.None;
        format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        return format;
    }

    /// <summary>
    /// 用与 DrawString 相同引擎与紧凑 StringFormat 量宽，去掉 GDI+ 默认排版附加的左右留白，
    /// 避免按“测量宽度 + 固定余量”排版时右侧内边距明显大于左侧。
    /// </summary>
    private float MeasureTextWidth(Graphics graphics, string text, Font font)
    {
        return graphics.MeasureString(text, font, PointF.Empty, measureTextFormat).Width;
    }

    private const uint GdiError = 0xFFFFFFFF;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetGlyphIndices(IntPtr hdc, string text, int count, [Out] ushort[] glyphIndices, uint flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    internal OverlayCardStyle ResolveCardStyle()
    {
        return OverlayThemePalette.ResolveCardStyle(settings.AppearanceTheme, appearance.UiStyle);
    }

    internal Rectangle ResolveBounds(Graphics graphics, Rectangle screenBounds, Rectangle? workAreaOverride = null)
    {
        var area = workAreaOverride ?? Screen.FromPoint(anchor).WorkingArea;
        return ResolveBoundsCore(graphics, screenBounds, area, settings.OffsetX, settings.OffsetY, title, ResolveVisibleGesturePath(gesturePathSymbol), contentKind);
    }

    /// <summary>定位预览的屏幕局部矩形：与正式提示使用同一尺寸计算和夹紧公式，但使用预览偏移与示例内容。</summary>
    internal Rectangle ResolvePreviewBounds(Graphics graphics, Rectangle screenBounds, Rectangle workArea, int offsetX, int offsetY)
    {
        return ResolveBoundsCore(graphics, screenBounds, workArea, offsetX, offsetY, PreviewTitle, ResolveVisibleGesturePath(PreviewGesturePath), GestureHintContentKind.Rule);
    }

    private Rectangle ResolveBoundsCore(
        Graphics graphics,
        Rectangle screenBounds,
        Rectangle area,
        int offsetX,
        int offsetY,
        string text,
        string path,
        GestureHintContentKind kind)
    {
        var style = ResolveCardStyle();
        var isUnmatchedPreview = kind != GestureHintContentKind.Rule;
        var minRuleHeight = Math.Min(
            Math.Max(1, (int)Math.Round(24 * dpiScale)),
            Math.Max(1, area.Height));
        // 未匹配预览与规则提示共用同一高度基准，避免未匹配时回落到造型预设高度而被撑高。
        var baseHeight = ResolvePercent(area.Height, settings.HeightPercent, minRuleHeight, Math.Max(1, area.Height));
        var height = isUnmatchedPreview
            ? ResolveUnmatchedHeight(graphics, area, style, baseHeight, text, kind)
            : baseHeight;
        var unit = GetUnit(height, style);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind, text);
        using var smallFont = OverlayMetrics.CreateOverlayFont(settings.FontFamily, Math.Max(8f, settings.FontSize * 0.68f * unit), FontStyle.Regular);
        using var arrowFont = OverlayMetrics.CreateOverlayFont(DirectionSymbolsFontFamily, Math.Max(9f, 13f * unit), FontStyle.Bold);

        var contentWidth = MeasureContentWidth(graphics, style, unit, titleFont, smallFont, arrowFont, text, path);
        var minWidth = style switch
        {
            OverlayCardStyle.Expressive => (int)Math.Round(160 * dpiScale),
            OverlayCardStyle.Fluent => (int)Math.Round(140 * dpiScale),
            _ => (int)Math.Round(MinimumWidth * dpiScale)
        };
        // 宽度始终按内容自适应（含新配置的左右内边距），未匹配预览单行横向展开并夹紧到工作区。
        var maxWidth = isUnmatchedPreview
            ? Math.Max(1, area.Width)
            : Math.Max(minWidth, area.Width - (int)Math.Round(24 * dpiScale));
        var adaptiveMinWidth = Math.Min(minWidth, maxWidth);
        var width = Math.Min(maxWidth, Math.Max(adaptiveMinWidth, (int)Math.Ceiling(contentWidth)));

        return OverlayMetrics.ComputeCenteredBounds(screenBounds, area, width, height, offsetX, offsetY);
    }

    /// <summary>
    /// 未匹配预览的高度自适应：默认与规则提示使用相同高度基准，仅当文案行高超出基准时
    /// 按内容增高并夹紧到工作区高度，不再强制放大到造型预设高度。
    /// </summary>
    private int ResolveUnmatchedHeight(
        Graphics graphics,
        Rectangle area,
        OverlayCardStyle style,
        int baseHeight,
        string text,
        GestureHintContentKind kind)
    {
        var availableHeight = Math.Max(1, area.Height);
        var height = Math.Min(availableHeight, Math.Max(1, baseHeight));
        var unit = GetUnit(height, style);
        using var probeFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind, text);
        var required = (int)Math.Ceiling(probeFont.GetHeight(graphics) + (2f * dpiScale));
        if (required > height)
        {
            height = Math.Min(availableHeight, required);
        }

        return Math.Max(1, height);
    }

    internal float ResolveCornerRadius(Rectangle bounds, OverlayCardStyle style)
    {
        return OverlayMetrics.ResolveCornerRadius(
            bounds,
            style,
            settings.CornerRadiusFollowPreset != false,
            settings.CornerRadius,
            OverlayMetrics.GetGestureHintPreset(style).CornerRadius,
            dpiScale);
    }

    private float HorizontalPadding => settings.HorizontalPadding * dpiScale;

    private void RefreshColors()
    {
        colors = OverlayThemePalette.ResolveGestureHintColors(
            settings,
            appearance,
            OverlayThemePalette.ResolveUseDark(appearance));
    }

    private float GetUnit(int height, OverlayCardStyle style)
    {
        var presetHeight = Math.Max(1, OverlayMetrics.GetGestureHintPreset(style).Height * dpiScale);
        var ratio = height / presetHeight;
        return (float)(dpiScale * Math.Clamp(ratio, 0.75d, 1.5d));
    }

    private float MeasureBadgeWidth(Graphics graphics, float unit, Font arrowFont, string path)
    {
        var textWidth = MeasureTextWidth(graphics, path, arrowFont);
        return Math.Max(26f * unit, textWidth + (14f * unit));
    }

    private float MeasureContentWidth(
        Graphics graphics,
        OverlayCardStyle style,
        float unit,
        Font titleFont,
        Font smallFont,
        Font arrowFont,
        string text,
        string path)
    {
        var titleWidth = MeasureTextWidth(graphics, text, titleFont);
        var hasPath = !string.IsNullOrEmpty(path);
        var horizontalPadding = HorizontalPadding;
        return style switch
        {
            OverlayCardStyle.Expressive =>
                (2f * horizontalPadding) +
                titleWidth +
                (hasPath ? (8f * unit) + MeasureBadgeWidth(graphics, unit, arrowFont, path) : 0f),
            OverlayCardStyle.Fluent =>
                (2f * horizontalPadding) +
                titleWidth +
                (hasPath ? (8f * unit) + MeasureTextWidth(graphics, path, smallFont) : 0f),
            OverlayCardStyle.Minimal =>
                (2f * horizontalPadding) + titleWidth,
            _ =>
                (2f * horizontalPadding) +
                titleWidth +
                (hasPath ? (10f * unit) + MeasureTextWidth(graphics, path, smallFont) : 0f)
        };
    }

    /// <summary>
    /// 经典与 Fluent 共用的单行样式：标题居中偏左，开启「显示手势路径」时在标题右侧以次级色小字
    /// 附上路径；不画徽章与装饰图标，两种样式仅路径间距不同。
    /// </summary>
    private void DrawSingleLinePathStyle(
        Graphics graphics,
        Rectangle bounds,
        string text,
        string path,
        GestureHintContentKind kind,
        OverlayCardStyle style,
        float gapFactor)
    {
        var unit = ResolveDrawUnit(graphics, bounds, style, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind, text);
        using var smallFont = OverlayMetrics.CreateOverlayFont(settings.FontFamily, Math.Max(8f, settings.FontSize * 0.68f * unit), FontStyle.Regular);
        var paddingX = HorizontalPadding;
        var titleWidth = MeasureTextWidth(graphics, text, titleFont);
        var hasPath = !string.IsNullOrEmpty(path);
        var pathWidth = hasPath ? MeasureTextWidth(graphics, path, smallFont) : 0f;
        var gap = hasPath ? gapFactor * unit : 0f;
        var total = titleWidth + gap + pathWidth;
        var startX = bounds.Left + Math.Max(paddingX, (bounds.Width - total) / 2f);
        var availableTitle = Math.Max(1f, bounds.Right - paddingX - startX - gap - pathWidth);
        var titleDrawWidth = ResolveTitleDrawWidth(kind, titleWidth, availableTitle);
        using var titleBrush = new SolidBrush(colors.OnSurface);
        textFormat.Alignment = StringAlignment.Near;
        textFormat.Trimming = ResolveTrimming(kind);
        graphics.DrawString(
            text,
            titleFont,
            titleBrush,
            new RectangleF(startX, bounds.Top, titleDrawWidth, bounds.Height),
            textFormat);

        if (!hasPath)
        {
            return;
        }

        using var pathBrush = new SolidBrush(colors.OnSurfaceVariant);
        var pathLeft = startX + titleWidth + gap;
        if (pathLeft + pathWidth > bounds.Right - paddingX)
        {
            pathLeft = bounds.Right - paddingX - pathWidth;
        }

        if (pathLeft >= startX && pathLeft + pathWidth <= bounds.Right)
        {
            graphics.DrawString(
                path,
                smallFont,
                pathBrush,
                new RectangleF(pathLeft, bounds.Top, pathWidth, bounds.Height),
                textFormat);
        }
    }

    private void DrawExpressive(Graphics graphics, Rectangle bounds, string text, string path, GestureHintContentKind kind)
    {
        var unit = ResolveDrawUnit(graphics, bounds, OverlayCardStyle.Expressive, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Expressive), kind, text);
        using var arrowFont = OverlayMetrics.CreateOverlayFont(DirectionSymbolsFontFamily, Math.Max(9f, 13f * unit), FontStyle.Bold);
        var hasPath = !string.IsNullOrEmpty(path);
        var titleWidth = MeasureTextWidth(graphics, text, titleFont);
        var badgeWidth = hasPath ? MeasureBadgeWidth(graphics, unit, arrowFont, path) : 0f;
        var badgeHeight = 24f * unit;
        var badgeGap = hasPath ? 8f * unit : 0f;
        var paddingLeft = HorizontalPadding;
        var paddingRight = HorizontalPadding;
        var total = titleWidth + (hasPath ? badgeGap + badgeWidth : 0f);
        var titleLeft = bounds.Left + Math.Max(paddingLeft, (bounds.Width - total) / 2f);

        var reservedRight = hasPath ? badgeGap + badgeWidth : 0f;
        var availableTitle = Math.Max(1f, bounds.Right - paddingRight - titleLeft - reservedRight);
        using (var titleBrush = new SolidBrush(colors.OnSurface))
        {
            textFormat.Alignment = StringAlignment.Near;
            textFormat.Trimming = ResolveTrimming(kind);
            graphics.DrawString(
                text,
                titleFont,
                titleBrush,
                new RectangleF(titleLeft, bounds.Top, ResolveTitleDrawWidth(kind, titleWidth, availableTitle), bounds.Height),
                textFormat);
        }

        if (!hasPath)
        {
            return;
        }

        var badgeLeft = Math.Min(titleLeft + titleWidth + badgeGap, bounds.Right - paddingRight - badgeWidth);
        if (badgeLeft < titleLeft)
        {
            return;
        }

        var badge = new RectangleF(
            badgeLeft,
            bounds.Top + ((bounds.Height - badgeHeight) / 2f),
            badgeWidth,
            badgeHeight);
        using (var badgePath = OverlayGeometry.RoundedRect(badge, badgeHeight / 2f))
        using (var badgeBrush = new SolidBrush(colors.BadgeContainer))
        {
            graphics.FillPath(badgeBrush, badgePath);
        }

        using var badgeTextBrush = new SolidBrush(colors.OnBadgeContainer);
        using var badgeFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        };
        graphics.DrawString(path, arrowFont, badgeTextBrush, badge, badgeFormat);
    }

    private void DrawMinimal(Graphics graphics, Rectangle bounds, string text, GestureHintContentKind kind)
    {
        var unit = ResolveDrawUnit(graphics, bounds, OverlayCardStyle.Minimal, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Minimal), kind, text);
        var paddingX = HorizontalPadding;
        var titleWidth = MeasureTextWidth(graphics, text, titleFont);
        var titleLeft = bounds.Left + Math.Max(paddingX, (bounds.Width - titleWidth) / 2f);
        var availableTitle = Math.Max(1f, bounds.Right - paddingX - titleLeft);
        using var titleBrush = new SolidBrush(colors.OnSurface);
        textFormat.Alignment = StringAlignment.Near;
        textFormat.Trimming = ResolveTrimming(kind);
        graphics.DrawString(
            text,
            titleFont,
            titleBrush,
            new RectangleF(titleLeft, bounds.Top, ResolveTitleDrawWidth(kind, titleWidth, availableTitle), bounds.Height),
            textFormat);
    }

    /// <summary>
    /// 未匹配预览在工作区宽度不足时等比缩小字号/内边距，保证单行长文本完整显示而不被省略或裁切；
    /// 规则提示与普通宽度保持原行为。
    /// </summary>
    private float ResolveDrawUnit(Graphics graphics, Rectangle bounds, OverlayCardStyle style, string text, GestureHintContentKind kind)
    {
        var unit = GetUnit(bounds.Height, style);
        if (kind == GestureHintContentKind.Rule || bounds.Width <= 0)
        {
            return unit;
        }

        var contentWidth = MeasureUnmatchedContentWidth(graphics, style, unit, text, kind);
        if (contentWidth <= bounds.Width || contentWidth <= 0f)
        {
            return unit;
        }

        return unit * Math.Max(0.25f, bounds.Width / contentWidth);
    }

    private float MeasureUnmatchedContentWidth(Graphics graphics, OverlayCardStyle style, float unit, string text, GestureHintContentKind kind)
    {
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind, text);
        var titleWidth = MeasureTextWidth(graphics, text, titleFont);
        var padding = 2f * HorizontalPadding;
        return padding + titleWidth;
    }

    private static StringTrimming ResolveTrimming(GestureHintContentKind kind)
    {
        return kind == GestureHintContentKind.Rule ? StringTrimming.EllipsisCharacter : StringTrimming.None;
    }

    private static float ResolveTitleDrawWidth(GestureHintContentKind kind, float titleWidth, float availableTitle)
    {
        return kind == GestureHintContentKind.Rule ? Math.Min(titleWidth, availableTitle) : titleWidth;
    }

    private static FontStyle ResolveTitleFontStyle(OverlayCardStyle style)
    {
        return style == OverlayCardStyle.Fluent ? FontStyle.Regular : FontStyle.Bold;
    }

    private static int ResolvePercent(int size, int percent, int min, int max)
    {
        var value = (int)Math.Round(size * Math.Max(0, percent) / 100d);
        return Math.Max(min, Math.Min(max, value));
    }

    private Font CreateTitleFont(float unit, FontStyle style, GestureHintContentKind kind, string text)
    {
        return OverlayMetrics.CreateOverlayFont(ResolveTitleFontFamily(kind, text), Math.Max(10f, settings.FontSize * unit), style);
    }

    private string ResolveTitleFontFamily(GestureHintContentKind kind, string text)
    {
        return kind switch
        {
            GestureHintContentKind.DirectionSymbols => DirectionSymbolsFontFamily,
            GestureHintContentKind.EasterEggPhrase => ResolveCjkFontFamily(),
            _ => ResolveRuleFontFamily(text)
        };
    }

    /// <summary>
    /// 规则标题若含中文而配置字体不含中文字形（如默认 Segoe UI Semibold），改由系统中文 UI 字体渲染，
    /// 避免 GDI+ 字体回退导致测量宽度与实际着墨宽度不一致、左右内边距失衡。
    /// </summary>
    private string ResolveRuleFontFamily(string text)
    {
        if (string.IsNullOrEmpty(text) || !ContainsCjk(text) || FamilySupportsCjk(settings.FontFamily))
        {
            return settings.FontFamily;
        }

        return ResolveCjkFontFamily();
    }

    private static bool ContainsCjk(string text)
    {
        foreach (var character in text)
        {
            if ((character >= '\u2E80' && character <= '\u9FFF') ||
                (character >= '\uF900' && character <= '\uFAFF') ||
                (character >= '\uFF00' && character <= '\uFFEF'))
            {
                return true;
            }
        }

        return false;
    }

    private static bool FamilySupportsCjk(string familyName)
    {
        lock (CjkFamilySupportCache)
        {
            if (CjkFamilySupportCache.TryGetValue(familyName, out var cached))
            {
                return cached;
            }

            var supported = false;
            try
            {
                using var font = new Font(familyName, 16f, FontStyle.Regular, GraphicsUnit.Pixel);
                using var bitmap = new Bitmap(1, 1);
                using var graphics = Graphics.FromImage(bitmap);
                var hdc = graphics.GetHdc();
                var hfont = IntPtr.Zero;
                var previous = IntPtr.Zero;
                try
                {
                    hfont = font.ToHfont();
                    previous = SelectObject(hdc, hfont);
                    var glyphs = new ushort[1];
                    var glyphResult = GetGlyphIndices(hdc, "测", 1, glyphs, 1);
                    supported = glyphResult != GdiError && glyphResult == 1 && glyphs[0] != 0xFFFF;
                }
                finally
                {
                    if (previous != IntPtr.Zero)
                    {
                        SelectObject(hdc, previous);
                    }

                    if (hfont != IntPtr.Zero)
                    {
                        DeleteObject(hfont);
                    }

                    graphics.ReleaseHdc(hdc);
                }
            }
            catch
            {
                supported = false;
            }

            CjkFamilySupportCache[familyName] = supported;
            return supported;
        }
    }

    /// <summary>中文标题与彩蛋短语使用系统中文 UI 字体（不沿用 Segoe UI Symbol），不可用时按候选列表回退。</summary>
    private static string ResolveCjkFontFamily()
    {
        if (cachedCjkFontFamily is not null)
        {
            return cachedCjkFontFamily;
        }

        using var installed = new InstalledFontCollection();
        var installedNames = installed.Families.Select(family => family.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        cachedCjkFontFamily = CjkFontCandidates.FirstOrDefault(installedNames.Contains) ?? "Segoe UI";
        return cachedCjkFontFamily;
    }

    private static GestureHintUiSettings NormalizeSettings(GestureHintUiSettings? value)
    {
        value ??= new GestureHintUiSettings();
        var followPreset = value.CornerRadiusFollowPreset;
        var cornerRadius = value.CornerRadius;
        if (followPreset is null)
        {
            if (cornerRadius <= 0f || Math.Abs(cornerRadius - GestureHintUiSettings.DefaultCornerRadius) < 0.001f)
            {
                followPreset = true;
                cornerRadius = cornerRadius <= 0f
                    ? GestureHintUiSettings.DefaultCornerRadius
                    : cornerRadius;
            }
            else
            {
                followPreset = false;
            }
        }

        cornerRadius = Math.Clamp(cornerRadius, 0f, 80f);
        if (followPreset.Value && cornerRadius <= 0f)
        {
            cornerRadius = GestureHintUiSettings.DefaultCornerRadius;
        }

        return new GestureHintUiSettings
        {
            Enabled = value.Enabled ?? true,
            ShowGesturePath = value.ShowGesturePath,
            EasterEggEnabled = value.EasterEggEnabled,
            DisplayDurationMs = Math.Clamp(value.DisplayDurationMs, 0, 10000),
            FadeDurationMs = Math.Clamp(value.FadeDurationMs, 0, 1000),
            FontFamily = string.IsNullOrWhiteSpace(value.FontFamily) ? "Segoe UI Semibold" : value.FontFamily.Trim(),
            FontSize = Math.Clamp(value.FontSize, 10f, 48f),
            TextColor = value.TextColor,
            BackgroundColor = value.BackgroundColor,
            BackgroundOpacity = Math.Clamp(value.BackgroundOpacity, 0, 100),
            HorizontalPadding = Math.Clamp(value.HorizontalPadding, 0, 64),
            HeightPercent = Math.Clamp(value.HeightPercent, 2, 25),
            CornerRadiusFollowPreset = followPreset,
            CornerRadius = cornerRadius,
            AppearanceTheme = OverlayThemePalette.NormalizeTheme(value.AppearanceTheme),
            OffsetX = Math.Clamp(value.OffsetX, -2000, 2000),
            OffsetY = Math.Clamp(value.OffsetY, -2000, 2000)
        };
    }
}

internal enum GestureHintContentKind
{
    Rule,
    DirectionSymbols,
    EasterEggPhrase
}
