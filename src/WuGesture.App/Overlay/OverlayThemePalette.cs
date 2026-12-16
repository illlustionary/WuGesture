namespace WuGesture.App;

/// <summary>外部浮层（音量/亮度 OSD、手势提示）的三种造型。</summary>
internal enum OverlayCardStyle
{
    Classic,
    Expressive,
    Minimal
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
/// - 外观主题 <c>follow</c> 按界面风格（default/expressive）映射到 classic/expressive，其余值手动覆盖；
/// - 跟随主题且 <c>overlayPalette</c> 颜色齐全时使用主题色板；缺失（旧配置）或自定义主题时回退到各自颜色配置；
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
            GestureConfigContract.OverlayAppearanceThemes.Minimal
            ? normalized
            : GestureConfigContract.OverlayAppearanceThemes.Follow;
    }

    public static bool IsFollowTheme(string? appearanceTheme)
    {
        return NormalizeTheme(appearanceTheme) == GestureConfigContract.OverlayAppearanceThemes.Follow;
    }

    /** 解析实际造型：follow 时按界面风格映射（expressive → Expressive，其余 → Classic）。 */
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

        if (theme == GestureConfigContract.OverlayAppearanceThemes.Minimal)
        {
            return OverlayCardStyle.Minimal;
        }

        return string.Equals((uiStyle ?? "").Trim(), "expressive", StringComparison.OrdinalIgnoreCase)
            ? OverlayCardStyle.Expressive
            : OverlayCardStyle.Classic;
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
        LevelOsdUiSettings settings,
        AppearanceUiSettings? appearance,
        bool useDark,
        LevelOsdKind kind)
    {
        if (IsFollowTheme(settings.AppearanceTheme) &&
            TryResolvePalette(appearance, useDark, out var palette))
        {
            var isVolume = kind == LevelOsdKind.Volume;
            return new OverlayCardColors(
                OverlayColor.WithConfiguredOpacity(palette.Surface, settings.BackgroundOpacity),
                palette.OnSurface,
                palette.OnSurfaceVariant,
                palette.SurfaceContainerHigh,
                isVolume ? palette.Primary : palette.Tertiary,
                isVolume ? palette.PrimaryContainer : palette.TertiaryContainer,
                isVolume ? palette.OnPrimaryContainer : palette.OnTertiaryContainer,
                palette.SecondaryContainer,
                palette.OnSecondaryContainer);
        }

        var surfaceBase = GestureColorParser.Parse(settings.BackgroundColor, Color.FromArgb(40, 40, 44));
        var onSurface = GestureColorParser.Parse(settings.TextColor, Color.FromArgb(220, 220, 220));
        var accent = kind == LevelOsdKind.Volume
            ? GestureColorParser.Parse(settings.VolumeColor, Color.FromArgb(100, 200, 255))
            : GestureColorParser.Parse(settings.BrightnessColor, Color.FromArgb(255, 200, 40));
        return new OverlayCardColors(
            OverlayColor.WithConfiguredOpacity(surfaceBase, settings.BackgroundOpacity),
            onSurface,
            OverlayColor.Mix(onSurface, surfaceBase, 0.28),
            GestureColorParser.Parse(settings.TrackColor, Color.FromArgb(70, 70, 70)),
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
        if (IsFollowTheme(settings.AppearanceTheme) &&
            TryResolvePalette(appearance, useDark, out var palette))
        {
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

        var surfaceBase = GestureColorParser.Parse(settings.BackgroundColor, Color.FromArgb(18, 24, 31));
        var onSurface = GestureColorParser.Parse(settings.TextColor, Color.White);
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
