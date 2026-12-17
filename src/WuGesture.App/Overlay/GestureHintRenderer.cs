using System.Drawing.Text;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class GestureHintRenderer : IDisposable
{
    private const int MinimumWidth = 120;
    private const string PreviewTitle = "触发的规则";
    private const string PreviewGesturePath = "↗";
    private const string DirectionSymbolsFontFamily = "Segoe UI Symbol";
    private static readonly string[] PhraseFontCandidates =
    [
        "Microsoft YaHei UI",
        "Microsoft YaHei",
        "SimSun",
        "Segoe UI"
    ];
    private static string? cachedPhraseFontFamily;

    private readonly OverlayFadeController fadeController;
    private readonly StringFormat textFormat = new()
    {
        Alignment = StringAlignment.Near,
        LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
    };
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
    internal string ActiveTitleFontFamily => ResolveTitleFontFamily(contentKind);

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
                    DrawFluent(surfaceGraphics, bounds, text, path, kind);
                    break;
                case OverlayCardStyle.Minimal:
                    DrawMinimal(surfaceGraphics, bounds, text, kind);
                    break;
                default:
                    DrawClassic(surfaceGraphics, bounds, text, path, kind);
                    break;
            }
        });
    }

    public void Dispose()
    {
        fadeController.Dispose();
        textFormat.Dispose();
        fadeSurface.Dispose();
    }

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
        var preset = OverlayMetrics.GetGestureHintPreset(style);
        var presetHeight = (int)Math.Round(preset.Height * dpiScale);
        var isUnmatchedPreview = kind != GestureHintContentKind.Rule;
        var minRuleHeight = Math.Min(
            Math.Max(1, (int)Math.Round(24 * dpiScale)),
            Math.Max(1, area.Height));
        var height = isUnmatchedPreview
            ? ResolveUnmatchedHeight(graphics, area, style, presetHeight, text, kind)
            : ResolvePercent(area.Height, settings.HeightPercent, minRuleHeight, Math.Max(1, area.Height));
        var unit = GetUnit(height, style);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind);
        using var smallFont = CreateFont(settings.FontFamily, Math.Max(8f, settings.FontSize * 0.68f * unit), FontStyle.Regular);
        using var arrowFont = CreateFont(DirectionSymbolsFontFamily, Math.Max(9f, 13f * unit), FontStyle.Bold);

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

        var x = area.Left + ((area.Width - width) / 2) + offsetX;
        var y = area.Top + ((area.Height - height) / 2) + offsetY;
        var maxX = Math.Max(area.Left, area.Right - width);
        var maxY = Math.Max(area.Top, area.Bottom - height);
        x = Math.Clamp(x, area.Left, maxX);
        y = Math.Clamp(y, area.Top, maxY);
        return new Rectangle(x - screenBounds.Left, y - screenBounds.Top, width, height);
    }

    /// <summary>
    /// 未匹配预览的高度自适应：不小于造型预设高度，随字号/内容高度增长，并夹紧到工作区高度。
    /// 字号倍数由最终高度反推（上限 1.5x），迭代至稳定避免字号与高度互相放大。
    /// </summary>
    private int ResolveUnmatchedHeight(
        Graphics graphics,
        Rectangle area,
        OverlayCardStyle style,
        int presetHeight,
        string text,
        GestureHintContentKind kind)
    {
        var availableHeight = Math.Max(1, area.Height);
        var height = Math.Min(availableHeight, presetHeight);
        for (var pass = 0; pass < 6; pass++)
        {
            var unit = GetUnit(height, style);
            using var probeFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind);
            var measuredHeight = graphics.MeasureString(text, probeFont).Height;
            var required = (int)Math.Ceiling(measuredHeight + (16f * dpiScale));
            var next = Math.Min(availableHeight, Math.Max(presetHeight, required));
            if (next == height)
            {
                break;
            }

            height = next;
        }

        return Math.Max(1, height);
    }

    internal float ResolveCornerRadius(Rectangle bounds, OverlayCardStyle style)
    {
        if (settings.CornerRadiusFollowPreset == false)
        {
            // 自定义圆角（允许 0 直角），仍按短边一半夹取避免路径自交。
            return Math.Min(settings.CornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
        }

        if (style == OverlayCardStyle.Minimal)
        {
            return bounds.Height / 2f;
        }

        return OverlayMetrics.GetGestureHintPreset(style).CornerRadius * dpiScale;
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
        var textSize = graphics.MeasureString(path, arrowFont);
        return Math.Max(26f * unit, textSize.Width + (14f * unit));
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
        var titleSize = graphics.MeasureString(text, titleFont);
        var titleWidth = titleSize.Width + 4f;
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
                (hasPath ? (8f * unit) + graphics.MeasureString(path, smallFont).Width + 4f : 0f),
            OverlayCardStyle.Minimal =>
                (2f * horizontalPadding) + titleWidth,
            _ =>
                (2f * horizontalPadding) +
                titleWidth +
                (hasPath ? (10f * unit) + graphics.MeasureString(path, smallFont).Width + 4f : 0f)
        };
    }

    private void DrawClassic(Graphics graphics, Rectangle bounds, string text, string path, GestureHintContentKind kind)
    {
        var unit = ResolveDrawUnit(graphics, bounds, OverlayCardStyle.Classic, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Classic), kind);
        using var smallFont = CreateFont(settings.FontFamily, Math.Max(8f, settings.FontSize * 0.68f * unit), FontStyle.Regular);
        var paddingX = HorizontalPadding;
        var titleWidth = graphics.MeasureString(text, titleFont).Width + 4f;
        var hasPath = !string.IsNullOrEmpty(path);
        var pathWidth = hasPath ? graphics.MeasureString(path, smallFont).Width + 4f : 0f;
        var gap = hasPath ? 10f * unit : 0f;
        var total = titleWidth + gap + pathWidth;
        var startX = bounds.Left + Math.Max(paddingX, (bounds.Width - total) / 2f);
        var availableTitle = Math.Max(1f, bounds.Right - paddingX - startX - gap - pathWidth);
        using var titleBrush = new SolidBrush(colors.OnSurface);
        textFormat.Alignment = StringAlignment.Near;
        textFormat.Trimming = ResolveTrimming(kind);
        graphics.DrawString(
            text,
            titleFont,
            titleBrush,
            new RectangleF(startX, bounds.Top, ResolveTitleDrawWidth(kind, titleWidth, availableTitle), bounds.Height),
            textFormat);

        if (!hasPath)
        {
            return;
        }

        using var pathBrush = new SolidBrush(colors.OnSurfaceVariant);
        var pathLeft = startX + ResolveTitleDrawWidth(kind, titleWidth, availableTitle) + gap;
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
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Expressive), kind);
        using var arrowFont = CreateFont(DirectionSymbolsFontFamily, Math.Max(9f, 13f * unit), FontStyle.Bold);
        var hasPath = !string.IsNullOrEmpty(path);
        var titleWidth = graphics.MeasureString(text, titleFont).Width + 4f;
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

    /// <summary>
    /// Fluent 轻量卡片：8px 圆角、单行标题；开启「显示手势路径」时在标题右侧以次级色小字附上路径，
    /// 关闭时只显示标题；不画徽章与装饰图标。
    /// </summary>
    private void DrawFluent(Graphics graphics, Rectangle bounds, string text, string path, GestureHintContentKind kind)
    {
        var unit = ResolveDrawUnit(graphics, bounds, OverlayCardStyle.Fluent, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Fluent), kind);
        using var smallFont = CreateFont(settings.FontFamily, Math.Max(8f, settings.FontSize * 0.68f * unit), FontStyle.Regular);
        var paddingX = HorizontalPadding;
        var titleWidth = graphics.MeasureString(text, titleFont).Width + 4f;
        var hasPath = !string.IsNullOrEmpty(path);
        var pathWidth = hasPath ? graphics.MeasureString(path, smallFont).Width + 4f : 0f;
        var gap = hasPath ? 8f * unit : 0f;
        var total = titleWidth + gap + pathWidth;
        var startX = bounds.Left + Math.Max(paddingX, (bounds.Width - total) / 2f);
        var availableTitle = Math.Max(1f, bounds.Right - paddingX - startX - gap - pathWidth);
        using var titleBrush = new SolidBrush(colors.OnSurface);
        textFormat.Alignment = StringAlignment.Near;
        textFormat.Trimming = ResolveTrimming(kind);
        graphics.DrawString(
            text,
            titleFont,
            titleBrush,
            new RectangleF(startX, bounds.Top, ResolveTitleDrawWidth(kind, titleWidth, availableTitle), bounds.Height),
            textFormat);

        if (!hasPath)
        {
            return;
        }

        using var pathBrush = new SolidBrush(colors.OnSurfaceVariant);
        var pathLeft = startX + ResolveTitleDrawWidth(kind, titleWidth, availableTitle) + gap;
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

    private void DrawMinimal(Graphics graphics, Rectangle bounds, string text, GestureHintContentKind kind)
    {
        var unit = ResolveDrawUnit(graphics, bounds, OverlayCardStyle.Minimal, text, kind);
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(OverlayCardStyle.Minimal), kind);
        var paddingX = HorizontalPadding;
        var titleWidth = graphics.MeasureString(text, titleFont).Width + 4f;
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
        using var titleFont = CreateTitleFont(unit, ResolveTitleFontStyle(style), kind);
        var titleWidth = graphics.MeasureString(text, titleFont).Width + 4f;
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

    private Font CreateTitleFont(float unit, FontStyle style, GestureHintContentKind kind)
    {
        return CreateFont(ResolveTitleFontFamily(kind), Math.Max(10f, settings.FontSize * unit), style);
    }

    private string ResolveTitleFontFamily(GestureHintContentKind kind)
    {
        return kind switch
        {
            GestureHintContentKind.DirectionSymbols => DirectionSymbolsFontFamily,
            GestureHintContentKind.EasterEggPhrase => ResolvePhraseFontFamily(),
            _ => settings.FontFamily
        };
    }

    /// <summary>彩蛋中文短语使用系统中文 UI 字体（不沿用 Segoe UI Symbol），不可用时按候选列表回退。</summary>
    private static string ResolvePhraseFontFamily()
    {
        if (cachedPhraseFontFamily is not null)
        {
            return cachedPhraseFontFamily;
        }

        using var installed = new InstalledFontCollection();
        var installedNames = installed.Families.Select(family => family.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        cachedPhraseFontFamily = PhraseFontCandidates.FirstOrDefault(installedNames.Contains) ?? "Segoe UI";
        return cachedPhraseFontFamily;
    }

    private static Font CreateFont(string? familyName, float pixelSize, FontStyle style)
    {
        var resolvedFamily = string.IsNullOrWhiteSpace(familyName) ? "Segoe UI Semibold" : familyName.Trim();
        var resolvedSize = Math.Max(8f, pixelSize);

        try
        {
            return new Font(resolvedFamily, resolvedSize, style, GraphicsUnit.Pixel);
        }
        catch
        {
            return new Font("Segoe UI", resolvedSize, style, GraphicsUnit.Pixel);
        }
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
