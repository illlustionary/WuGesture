namespace WuGesture.App;

/// <summary>外部浮层（音量/亮度 OSD、手势提示）的造型。</summary>
internal enum OverlayCardStyle
{
    Classic,
    Expressive,
    Fluent,
    Minimal,
    Segmented,
    Ring
}

/// <summary>从 <c>appearance.overlayPalette</c> 解析出的浮层主题色板（浅色或深色一套）。</summary>
internal readonly record struct OverlayPaletteColors(
    Color Surface,
    Color OnSurface,
    Color OnSurfaceVariant,
    Color SurfaceContainerHigh,
    Color Primary,
    Color OnPrimary,
    Color PrimaryContainer,
    Color OnPrimaryContainer,
    Color SecondaryContainer,
    Color OnSecondaryContainer,
    Color Tertiary,
    Color OnTertiary,
    Color TertiaryContainer,
    Color OnTertiaryContainer);

/// <summary>渲染器直接使用的最终颜色集合（已按主题/自定义颜色与背景透明度解析）。</summary>
internal readonly record struct OverlayCardColors(
    Color Surface,
    Color OnSurface,
    Color OnSurfaceVariant,
    Color Track,
    Color Accent,
    Color AccentContainer,
    Color OnAccentContainer,
    Color BadgeContainer,
    Color OnBadgeContainer);

/// <summary>
/// 浮层外观主题与颜色的统一解析入口：
/// - 外观主题 <c>follow</c> 按界面风格（default/expressive/fluent）映射到 classic/expressive/fluent，其余值手动覆盖；
/// - 仅跟随主题（follow）且 <c>overlayPalette</c> 颜色齐全时使用主题色板；缺失（旧配置）或显式选择造型（含显式 fluent）时使用各自颜色配置；
/// - 深浅色由 <c>appearance.theme</c> 与 Windows 应用模式（系统主题）共同决定。
/// </summary>
internal static class OverlayThemePalette
{
    public static string NormalizeTheme(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        return normalized is
            GestureConfigContract.OverlayAppearanceThemes.Classic or
            GestureConfigContract.OverlayAppearanceThemes.Expressive or
            GestureConfigContract.OverlayAppearanceThemes.Fluent or
            GestureConfigContract.OverlayAppearanceThemes.Minimal or
            GestureConfigContract.OverlayAppearanceThemes.Segmented or
            GestureConfigContract.OverlayAppearanceThemes.Ring
            ? normalized
            : GestureConfigContract.OverlayAppearanceThemes.Follow;
    }

    public static bool IsFollowTheme(string? appearanceTheme)
    {
        return NormalizeTheme(appearanceTheme) == GestureConfigContract.OverlayAppearanceThemes.Follow;
    }

    /** 解析实际造型：follow 时按界面风格映射（expressive → Expressive，fluent → Fluent，其余 → Classic）。 */
    public static OverlayCardStyle ResolveCardStyle(string? appearanceTheme, string? uiStyle)
    {
        var theme = NormalizeTheme(appearanceTheme);
        if (theme == GestureConfigContract.OverlayAppearanceThemes.Classic)
        {
            return OverlayCardStyle.Classic;
        }

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Expressive)
        {
            return OverlayCardStyle.Expressive;
        }

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Fluent)
        {
            return OverlayCardStyle.Fluent;
        }

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Minimal)
        {
            return OverlayCardStyle.Minimal;
        }

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Segmented)
        {
            return OverlayCardStyle.Segmented;
        }

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Ring)
        {
            return OverlayCardStyle.Ring;
        }

        var normalizedUiStyle = (uiStyle ?? "").Trim();
        if (string.Equals(normalizedUiStyle, "expressive", StringComparison.OrdinalIgnoreCase))
        {
            return OverlayCardStyle.Expressive;
        }

        if (string.Equals(normalizedUiStyle, "fluent", StringComparison.OrdinalIgnoreCase))
        {
            return OverlayCardStyle.Fluent;
        }

        return OverlayCardStyle.Classic;
    }

    public static bool ResolveUseDark(string? theme, bool systemPrefersDark)
    {
        return theme == GestureConfigContract.AppearanceThemes.Dark ||
            (theme == GestureConfigContract.AppearanceThemes.System && systemPrefersDark);
    }

    public static bool ResolveUseDark(AppearanceUiSettings? appearance)
    {
        return ResolveUseDark(appearance?.Theme ?? GestureConfigContract.AppearanceThemes.System, SystemTheme.PrefersDarkMode());
    }

    /// <summary>解析持久化的浮层主题色板；任意角色缺失/非法或整体缺失时返回 false。</summary>
    public static bool TryResolvePalette(
        AppearanceUiSettings? appearance,
        bool useDark,
        out OverlayPaletteColors colors)
    {
        colors = default;
        var source = appearance?.OverlayPalette;
        if (source is null)
        {
            return false;
        }

        var set = useDark ? source.Dark : source.Light;
        if (set is null)
        {
            return false;
        }

        if (!TryParse(set.Surface, out var surface) ||
            !TryParse(set.OnSurface, out var onSurface) ||
            !TryParse(set.OnSurfaceVariant, out var onSurfaceVariant) ||
            !TryParse(set.SurfaceContainerHigh, out var surfaceContainerHigh) ||
            !TryParse(set.Primary, out var primary) ||
            !TryParse(set.OnPrimary, out var onPrimary) ||
            !TryParse(set.PrimaryContainer, out var primaryContainer) ||
            !TryParse(set.OnPrimaryContainer, out var onPrimaryContainer) ||
            !TryParse(set.SecondaryContainer, out var secondaryContainer) ||
            !TryParse(set.OnSecondaryContainer, out var onSecondaryContainer) ||
            !TryParse(set.Tertiary, out var tertiary) ||
            !TryParse(set.OnTertiary, out var onTertiary) ||
            !TryParse(set.TertiaryContainer, out var tertiaryContainer) ||
            !TryParse(set.OnTertiaryContainer, out var onTertiaryContainer))
        {
            return false;
        }

        colors = new OverlayPaletteColors(
            surface,
            onSurface,
            onSurfaceVariant,
            surfaceContainerHigh,
            primary,
            onPrimary,
            primaryContainer,
            onPrimaryContainer,
            secondaryContainer,
            onSecondaryContainer,
            tertiary,
            onTertiary,
            tertiaryContainer,
            onTertiaryContainer);
        return true;
    }

    public static OverlayCardColors ResolveLevelOsdColors(
        LevelOsdCardUiSettings settings,
        AppearanceUiSettings? appearance,
        bool useDark,
        LevelOsdKind kind,
        string? accentColorOverride = null)
    {
        var style = ResolveCardStyle(settings.AppearanceTheme, appearance?.UiStyle);
        // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时仍取色板派生 Fluent 表面/轨道色）；显式 fluent 与其它造型走自定义颜色。
        if (IsFollowTheme(settings.AppearanceTheme) &&
            TryResolvePalette(appearance, useDark, out var palette))
        {
            var isVolume = kind == LevelOsdKind.Volume;
            var paletteAccent = isVolume ? palette.Primary : palette.Tertiary;
            if (style == OverlayCardStyle.Fluent)
            {
                var fluentSurface = ResolveFluentSurface(palette);
                return new OverlayCardColors(
                    OverlayColor.WithConfiguredOpacity(fluentSurface, settings.BackgroundOpacity),
                    palette.OnSurface,
                    palette.OnSurfaceVariant,
                    ResolveFluentTrack(palette),
                    paletteAccent,
                    OverlayColor.Mix(fluentSurface, paletteAccent, 0.22d),
                    palette.OnSurface,
                    OverlayColor.Mix(fluentSurface, paletteAccent, 0.14d),
                    palette.OnSurface);
            }

            return new OverlayCardColors(
                OverlayColor.WithConfiguredOpacity(palette.Surface, settings.BackgroundOpacity),
                palette.OnSurface,
                palette.OnSurfaceVariant,
                palette.SurfaceContainerHigh,
                paletteAccent,
                isVolume ? palette.PrimaryContainer : palette.TertiaryContainer,
                isVolume ? palette.OnPrimaryContainer : palette.OnTertiaryContainer,
                palette.SecondaryContainer,
                palette.OnSecondaryContainer);
        }

        var surfaceBase = GestureColorParser.Parse(
            settings.BackgroundColor,
            DefaultColor(LevelOsdCardUiSettings.DefaultBackgroundColor));
        var onSurface = GestureColorParser.Parse(
            settings.TextColor,
            DefaultColor(LevelOsdCardUiSettings.DefaultTextColor));
        var accentValue = string.IsNullOrWhiteSpace(accentColorOverride)
            ? settings.AccentColor
            : accentColorOverride;
        var accent = GestureColorParser.Parse(
            accentValue,
            DefaultColor(kind == LevelOsdKind.Volume
                ? LevelOsdCardUiSettings.DefaultVolumeAccentColor
                : LevelOsdCardUiSettings.DefaultBrightnessAccentColor));
        return new OverlayCardColors(
            OverlayColor.WithConfiguredOpacity(surfaceBase, settings.BackgroundOpacity),
            onSurface,
            OverlayColor.Mix(onSurface, surfaceBase, 0.28),
            GestureColorParser.Parse(settings.TrackColor, DefaultColor(LevelOsdCardUiSettings.DefaultTrackColor)),
            accent,
            OverlayColor.Mix(surfaceBase, accent, 0.24),
            accent,
            OverlayColor.Mix(surfaceBase, accent, 0.14),
            accent);
    }

    public static OverlayCardColors ResolveGestureHintColors(
        GestureHintUiSettings settings,
        AppearanceUiSettings? appearance,
        bool useDark)
    {
        var style = ResolveCardStyle(settings.AppearanceTheme, appearance?.UiStyle);
        // 仅 follow 跟随界面主题色板（follow 解析为 Fluent 时仍取色板派生 Fluent 表面/轨道色）；显式 fluent 与其它造型走自定义颜色。
        if (IsFollowTheme(settings.AppearanceTheme) &&
            TryResolvePalette(appearance, useDark, out var palette))
        {
            if (style == OverlayCardStyle.Fluent)
            {
                var fluentSurface = ResolveFluentSurface(palette);
                return new OverlayCardColors(
                    OverlayColor.WithConfiguredOpacity(fluentSurface, settings.BackgroundOpacity),
                    palette.OnSurface,
                    palette.OnSurfaceVariant,
                    ResolveFluentTrack(palette),
                    palette.Primary,
                    OverlayColor.Mix(fluentSurface, palette.Primary, 0.16d),
                    palette.OnSurface,
                    OverlayColor.Mix(fluentSurface, palette.Primary, 0.12d),
                    palette.OnSurface);
            }

            return new OverlayCardColors(
                OverlayColor.WithConfiguredOpacity(palette.Surface, settings.BackgroundOpacity),
                palette.OnSurface,
                palette.OnSurfaceVariant,
                palette.SurfaceContainerHigh,
                palette.Primary,
                palette.PrimaryContainer,
                palette.OnPrimaryContainer,
                palette.SecondaryContainer,
                palette.OnSecondaryContainer);
        }

        var surfaceBase = GestureColorParser.Parse(
            settings.BackgroundColor,
            DefaultColor(GestureHintUiSettings.DefaultBackgroundColor));
        var onSurface = GestureColorParser.Parse(
            settings.TextColor,
            DefaultColor(GestureHintUiSettings.DefaultTextColor));
        return new OverlayCardColors(
            OverlayColor.WithConfiguredOpacity(surfaceBase, settings.BackgroundOpacity),
            onSurface,
            OverlayColor.Mix(onSurface, surfaceBase, 0.28),
            OverlayColor.Mix(surfaceBase, onSurface, 0.24),
            onSurface,
            OverlayColor.Mix(surfaceBase, onSurface, 0.18),
            onSurface,
            OverlayColor.Mix(surfaceBase, onSurface, 0.12),
            onSurface);
    }

    /// <summary>Fluent 低对比表面：在主题 surface 与 surface-container-high 之间取中间调，接近轻量亚克力卡片。</summary>
    private static Color ResolveFluentSurface(OverlayPaletteColors palette)
    {
        return OverlayColor.Mix(palette.Surface, palette.SurfaceContainerHigh, 0.42d);
    }

    /// <summary>Fluent 细进度条底色：surface-container-high 掺入少量次要文字色，保证低对比表面上的轨道仍可辨。</summary>
    private static Color ResolveFluentTrack(OverlayPaletteColors palette)
    {
        return OverlayColor.Mix(palette.SurfaceContainerHigh, palette.OnSurfaceVariant, 0.18d);
    }

    private static Color DefaultColor(string hex)
    {
        return GestureColorParser.Parse(hex, Color.Empty);
    }

    private static bool TryParse(string? value, out Color color)
    {
        var normalized = GestureConfigNormalizer.NormalizeOptionalHexColor(value);
        if (normalized.Length != 7)
        {
            color = default;
            return false;
        }

        color = GestureColorParser.Parse(normalized, Color.Empty);
        return !color.IsEmpty;
    }
}
