using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Configuration;

internal static class GestureConfigNormalizer
{
    private const int AppearanceUiStyleMaxLength = 32;

    public static GestureConfig Normalize(GestureConfig? config)
    {
        config ??= new GestureConfig();
        config.Rules ??= [];
        config.Actions ??= [];
        config.Applications ??= [];
        config.Categories ??= [];
        config.EdgeActions ??= [];
        config.UiSettings ??= new GestureUiSettings();
        config.UiSettings.Appearance ??= new AppearanceUiSettings();
        config.UiSettings.Sidebar ??= new SidebarUiSettings();
        config.UiSettings.MouseTrail ??= new MouseTrailUiSettings();
        config.UiSettings.GestureHint ??= new GestureHintUiSettings();
        config.UiSettings.LevelOsd ??= new LevelOsdUiSettings();
        config.UiSettings.GestureSensitivity ??= new GestureSensitivityUiSettings();
        config.UiSettings.AppBehavior ??= new AppBehaviorUiSettings();
        config.UiSettings.WebDav ??= new WebDavUiSettings();
        config.UiSettings.Update ??= new UpdateUiSettings();
        config.UiSettings.Onboarding ??= new OnboardingUiSettings();
        NormalizeApplications(config.Applications);
        NormalizeRules(config.Rules);
        config.EdgeActions = EdgeActionConfigNormalizer.Normalize(config.EdgeActions).ToList();
        config.Categories = NormalizeCategories(config.Categories);
        NormalizeUiSettings(config.UiSettings);
        GestureActionLibrary.Normalize(config);
        return config;
    }

    private static void NormalizeRules(IEnumerable<GestureRuleConfig> rules)
    {
        foreach (var rule in rules)
        {
            rule.Pattern ??= [];
            rule.MouseButton = NormalizeTriggerButton(rule.MouseButton);
            rule.ModifierButtons = NormalizeModifierButtons(rule.ModifierButtons, rule.MouseButton);
            rule.WheelModifier = NormalizeWheelModifier(rule.WheelModifier);
            // The execute-on-wheel switch only applies when a wheel modifier is configured.
            rule.ExecuteOnWheel = rule.WheelModifier.Length > 0 && rule.ExecuteOnWheel;

            // Older multi-stroke rules could contain a diagonal in a later stroke. The recognizer
            // collapses those strokes to horizontal/vertical, so the rule can no longer match.
            // Keep the user's data instead of deleting it, but make the reason discoverable.
            if (rule.Pattern.Count > 1 && rule.Pattern.Any(IsDiagonalDirection))
            {
                AppLogger.Warning(
                    "GestureConfigNormalizer",
                    "legacy-multistroke-diagonal",
                    $"Rule '{rule.ActionName}' has a diagonal direction in a multi-stroke gesture and cannot match at runtime.");
            }

            rule.Action ??= new GestureActionConfig();
            rule.Action.Path = (rule.Action.Path ?? "").Trim();
            rule.Action.Arguments ??= [];
            rule.Action.Arguments = rule.Action.Arguments
                .Select(argument => (argument ?? "").Trim())
                .Where(argument => argument.Length > 0)
                .ToList();
        }
    }

    private static string NormalizeTriggerButton(string? value)
    {
        return string.Equals(value, GestureConfigContract.MouseButtons.Middle, StringComparison.OrdinalIgnoreCase)
            ? GestureConfigContract.MouseButtons.Middle
            : GestureConfigContract.MouseButtons.Right;
    }

    /// <summary>
    /// Modifiers are a set: unknown values are dropped, the trigger button is removed, duplicates
    /// are collapsed and the result is written in the fixed left/right/middle order.
    /// </summary>
    private static List<string> NormalizeModifierButtons(IEnumerable<string>? values, string triggerButton)
    {
        var normalized = (values ?? [])
            .Select(value => (value ?? "").Trim().ToLowerInvariant())
            .Where(value => value.Length > 0)
            .Where(value => value is
                GestureConfigContract.MouseButtons.Left or
                GestureConfigContract.MouseButtons.Right or
                GestureConfigContract.MouseButtons.Middle)
            .Where(value => !string.Equals(value, triggerButton, StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.Ordinal);

        var result = new List<string>(3);
        if (normalized.Contains(GestureConfigContract.MouseButtons.Left))
        {
            result.Add(GestureConfigContract.MouseButtons.Left);
        }

        if (normalized.Contains(GestureConfigContract.MouseButtons.Right))
        {
            result.Add(GestureConfigContract.MouseButtons.Right);
        }

        if (normalized.Contains(GestureConfigContract.MouseButtons.Middle))
        {
            result.Add(GestureConfigContract.MouseButtons.Middle);
        }

        return result;
    }

    private static bool IsDiagonalDirection(string direction)
    {
        return direction.Trim().ToLowerInvariant() is
            "upleft" or
            "upright" or
            "downleft" or
            "downright";
    }

    private static string NormalizeWheelModifier(string? value)
    {
        var normalized = (value ?? "").Trim();
        if (string.Equals(normalized, GestureConfigContract.WheelDirections.Up, StringComparison.OrdinalIgnoreCase))
        {
            return GestureConfigContract.WheelDirections.Up;
        }

        if (string.Equals(normalized, GestureConfigContract.WheelDirections.Down, StringComparison.OrdinalIgnoreCase))
        {
            return GestureConfigContract.WheelDirections.Down;
        }

        return "";
    }

    private static List<string> NormalizeCategories(IEnumerable<string>? categories)
    {
        return (categories ?? [])
            .Select(category => category.Trim())
            .Where(category => category.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static void NormalizeApplications(IEnumerable<GestureApplicationConfig> applications)
    {
        foreach (var application in applications)
        {
            application.Categories ??= [];
            application.Categories = application.Categories
                .Select(category => category.Trim())
                .Where(category => category.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    private static void NormalizeUiSettings(GestureUiSettings settings)
    {
        var appearance = settings.Appearance;
        var defaultAppearance = new AppearanceUiSettings();
        appearance.Theme = NormalizeAppearanceTheme(appearance.Theme);
        appearance.ColorSource = NormalizeAppearanceColorSource(appearance.ColorSource);
        appearance.SeedColor = NormalizeSeedColor(appearance.SeedColor, defaultAppearance.SeedColor);
        appearance.SchemeVariant = NormalizeAppearanceSchemeVariant(appearance.SchemeVariant);
        appearance.UiStyle = NormalizeAppearanceUiStyle(appearance.UiStyle);
        appearance.IconVariant = NormalizeAppearanceIconVariant(appearance.IconVariant);
        appearance.LightTitleBarColor = NormalizeColor(appearance.LightTitleBarColor, defaultAppearance.LightTitleBarColor);
        appearance.LightTitleBarTextColor = NormalizeColor(appearance.LightTitleBarTextColor, defaultAppearance.LightTitleBarTextColor);
        appearance.DarkTitleBarColor = NormalizeColor(appearance.DarkTitleBarColor, defaultAppearance.DarkTitleBarColor);
        appearance.DarkTitleBarTextColor = NormalizeColor(appearance.DarkTitleBarTextColor, defaultAppearance.DarkTitleBarTextColor);
        appearance.OverlayPalette ??= new OverlayPaletteUiSettings();
        NormalizeOverlayPalette(appearance.OverlayPalette);

        var sidebar = settings.Sidebar;
        sidebar.RevealDistance = ClampInteger(sidebar.RevealDistance, 4, 80);

        var mouseTrail = settings.MouseTrail;
        mouseTrail.Enabled ??= true;
        var defaultMouseTrail = new MouseTrailUiSettings();
        mouseTrail.InactiveColor = NormalizeMouseTrailColor(mouseTrail.InactiveColor, defaultMouseTrail.InactiveColor);
        mouseTrail.ActiveColor = NormalizeMouseTrailColor(mouseTrail.ActiveColor, defaultMouseTrail.ActiveColor);
        mouseTrail.InactiveThickness = ClampFloat(mouseTrail.InactiveThickness, 1f, 20f);
        mouseTrail.ActiveThickness = ClampFloat(mouseTrail.ActiveThickness, 1f, 20f);
        mouseTrail.InactiveOpacity = ClampInteger(mouseTrail.InactiveOpacity, 0, 100);
        mouseTrail.ActiveOpacity = ClampInteger(mouseTrail.ActiveOpacity, 0, 100);

        var gestureHint = settings.GestureHint;
        var defaultGestureHint = new GestureHintUiSettings();
        gestureHint.Enabled ??= true;
        // bool 字段缺省即 true（由模型初始值提供），保留用户关闭后的 false。
        gestureHint.DisplayDurationMs = ClampInteger(gestureHint.DisplayDurationMs, 0, 10000);
        gestureHint.FadeDurationMs = ClampInteger(gestureHint.FadeDurationMs, 0, 1000);
        gestureHint.FontFamily = string.IsNullOrWhiteSpace(gestureHint.FontFamily)
            ? defaultGestureHint.FontFamily
            : gestureHint.FontFamily.Trim();
        gestureHint.FontSize = ClampFloat(gestureHint.FontSize, 10f, 48f);
        gestureHint.TextColor = NormalizeColor(gestureHint.TextColor, defaultGestureHint.TextColor);
        gestureHint.BackgroundColor = NormalizeColor(gestureHint.BackgroundColor, defaultGestureHint.BackgroundColor);
        gestureHint.BackgroundOpacity = ClampInteger(gestureHint.BackgroundOpacity, 0, 100);
        gestureHint.WidthPercent = ClampInteger(gestureHint.WidthPercent, 10, 90);
        gestureHint.HeightPercent = ClampInteger(gestureHint.HeightPercent, 5, 40);
        var legacyBottomOffsetPercent = gestureHint.LegacyBottomOffsetPercent;
        if (legacyBottomOffsetPercent is not null && Math.Abs(gestureHint.CornerRadius - 28f) < 0.001f)
        {
            // 旧版默认圆角 28 表示“未自定义”；迁移后使用外观主题预设圆角。
            gestureHint.CornerRadius = 0f;
        }

        gestureHint.CornerRadius = ClampFloat(gestureHint.CornerRadius, 0f, 80f);
        gestureHint.AppearanceTheme = NormalizeOverlayAppearanceTheme(gestureHint.AppearanceTheme);
        // 旧版 bottomOffsetPercent 只用于识别旧配置，不再换算位置：旧配置直接回落到居中（偏移 0）。
        gestureHint.LegacyBottomOffsetPercent = null;
        gestureHint.OffsetX = ClampInteger(gestureHint.OffsetX, -2000, 2000);
        gestureHint.OffsetY = ClampInteger(gestureHint.OffsetY, -2000, 2000);

        var levelOsd = settings.LevelOsd;
        levelOsd.Enabled ??= true;
        levelOsd.DisplayDurationMs = ClampInteger(levelOsd.DisplayDurationMs, 0, 10000);
        levelOsd.FadeDurationMs = ClampInteger(levelOsd.FadeDurationMs, 0, 1000);
        levelOsd.BackgroundColor = NormalizeColor(levelOsd.BackgroundColor, "#28282C");
        levelOsd.BackgroundOpacity = ClampInteger(levelOsd.BackgroundOpacity, 0, 100);
        levelOsd.TextColor = NormalizeColor(levelOsd.TextColor, "#DCDCDC");
        levelOsd.TrackColor = NormalizeColor(levelOsd.TrackColor, "#464646");
        levelOsd.VolumeColor = NormalizeColor(levelOsd.VolumeColor, "#64C8FF");
        levelOsd.BrightnessColor = NormalizeColor(levelOsd.BrightnessColor, "#FFC828");
        levelOsd.Width = ClampInteger(levelOsd.Width, 120, 480);
        levelOsd.Height = ClampInteger(levelOsd.Height, 100, 420);
        levelOsd.AppearanceTheme = NormalizeOverlayAppearanceTheme(levelOsd.AppearanceTheme);
        var legacyPosition = levelOsd.LegacyPosition;
        var legacyOffsetX = levelOsd.LegacyOffsetX;
        var legacyOffsetY = levelOsd.LegacyOffsetY;
        var hasLegacyFields = legacyPosition is not null || legacyOffsetX is not null || legacyOffsetY is not null;
        if (hasLegacyFields && levelOsd.CornerRadius == 22)
        {
            // 旧版默认圆角 22 表示“未自定义”；迁移后使用外观主题预设圆角。
            levelOsd.CornerRadius = 0;
        }

        levelOsd.CornerRadius = ClampInteger(levelOsd.CornerRadius, 0, 210);
        if (hasLegacyFields)
        {
            // 旧配置没有 autoSize 字段：旧默认尺寸（210×190）迁到预设自动尺寸，自定义尺寸保留。
            levelOsd.AutoSize = levelOsd.Width == 210 && levelOsd.Height == 190;
        }

        // 旧版 position/offsetX/offsetY 只用于识别旧配置，不再换算位置：旧配置直接回落到居中（偏移 0）。
        levelOsd.LegacyPosition = null;
        levelOsd.LegacyOffsetX = null;
        levelOsd.LegacyOffsetY = null;
        levelOsd.VolumeOffsetX = ClampInteger(levelOsd.VolumeOffsetX, -2000, 2000);
        levelOsd.VolumeOffsetY = ClampInteger(levelOsd.VolumeOffsetY, -2000, 2000);
        levelOsd.BrightnessOffsetX = ClampInteger(levelOsd.BrightnessOffsetX, -2000, 2000);
        levelOsd.BrightnessOffsetY = ClampInteger(levelOsd.BrightnessOffsetY, -2000, 2000);

        var gestureSensitivity = settings.GestureSensitivity;
        gestureSensitivity.Percent = ClampInteger(gestureSensitivity.Percent, 0, 200);

        var appBehavior = settings.AppBehavior;
        appBehavior.StartMode = NormalizeStartMode(appBehavior.StartMode);
        appBehavior.CloseButtonBehavior = NormalizeCloseButtonBehavior(appBehavior.CloseButtonBehavior);
        appBehavior.TargetWindowMode = NormalizeWindowTargetMode(appBehavior.TargetWindowMode);
        appBehavior.WebViewRelease = NormalizeWebViewReleaseMode(appBehavior.WebViewRelease);
        appBehavior.WebViewReleaseMinutes = ClampInteger(appBehavior.WebViewReleaseMinutes, 1, 1440);
        appBehavior.EdgeClickThickness = ClampInteger(
            appBehavior.EdgeClickThickness,
            EdgeActionRuntimeDefaults.ClickEdgeMinThickness,
            EdgeActionRuntimeDefaults.ClickEdgeMaxThickness);
        appBehavior.ExcludedApplications = NormalizeExcludedApplications(appBehavior.ExcludedApplications);

        var webDav = settings.WebDav;
        webDav.Address = (webDav.Address ?? "").Trim();
        webDav.UserName = (webDav.UserName ?? "").Trim();
        webDav.Password ??= "";
        webDav.RemotePath = (webDav.RemotePath ?? "").Trim();

        var update = settings.Update;
        update.Source = NormalizeUpdateSource(update.Source);
    }

    private static string NormalizeUpdateSource(string? value)
    {
        return string.Equals(value, GestureConfigContract.UpdateSources.GitHub, StringComparison.OrdinalIgnoreCase)
            ? GestureConfigContract.UpdateSources.GitHub
            : GestureConfigContract.UpdateSources.Gitee;
    }

    private static string NormalizeStartMode(string? value)
    {
        return value switch
        {
            GestureConfigContract.AppStartModes.Admin => GestureConfigContract.AppStartModes.Admin,
            GestureConfigContract.AppStartModes.SkipUac => GestureConfigContract.AppStartModes.SkipUac,
            _ => GestureConfigContract.AppStartModes.Normal
        };
    }

    private static string NormalizeCloseButtonBehavior(string? value)
    {
        return value is
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTray or
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTaskbar or
            GestureConfigContract.CloseButtonBehaviors.Exit
            ? value
            : GestureConfigContract.CloseButtonBehaviors.MinimizeToTray;
    }

    private static string NormalizeWindowTargetMode(string? value)
    {
        return value is GestureConfigContract.WindowTargetModes.CurrentWindow
            ? value
            : GestureConfigContract.WindowTargetModes.StartWindow;
    }

    private static string NormalizeWebViewReleaseMode(string? value)
    {
        return value is
            GestureConfigContract.WebViewReleaseModes.FiveMinutes or
            GestureConfigContract.WebViewReleaseModes.TenMinutes or
            GestureConfigContract.WebViewReleaseModes.ThirtyMinutes or
            GestureConfigContract.WebViewReleaseModes.Custom or
            GestureConfigContract.WebViewReleaseModes.Never
            ? value
            : GestureConfigContract.WebViewReleaseModes.Immediate;
    }

    private static string NormalizeAppearanceTheme(string? value)
    {
        return value is
            GestureConfigContract.AppearanceThemes.System or
            GestureConfigContract.AppearanceThemes.Light or
            GestureConfigContract.AppearanceThemes.Dark
            ? value
            : GestureConfigContract.AppearanceThemes.System;
    }

    private static string NormalizeAppearanceColorSource(string? value)
    {
        return value is
            GestureConfigContract.AppearanceColorSources.Preset or
            GestureConfigContract.AppearanceColorSources.Custom or
            GestureConfigContract.AppearanceColorSources.System
            ? value
            : GestureConfigContract.AppearanceColorSources.Preset;
    }

    private static string NormalizeAppearanceSchemeVariant(string? value)
    {
        return value is
            GestureConfigContract.AppearanceSchemeVariants.TonalSpot or
            GestureConfigContract.AppearanceSchemeVariants.Neutral or
            GestureConfigContract.AppearanceSchemeVariants.Vibrant or
            GestureConfigContract.AppearanceSchemeVariants.Expressive or
            GestureConfigContract.AppearanceSchemeVariants.Monochrome
            ? value
            : GestureConfigContract.AppearanceSchemeVariants.TonalSpot;
    }

    /// <summary>
    /// 界面风格 id 只做宽松格式校验：去掉首尾空白并转小写，长度不超过 32 且只允许
    /// <c>[a-z0-9-]</c>；具体风格是否存在由前端注册表判定，这里不维护风格白名单，
    /// 以便新增纯令牌风格时桌面端无需同步改动。
    /// </summary>
    internal static string NormalizeAppearanceUiStyle(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        if (normalized.Length is 0 or > AppearanceUiStyleMaxLength)
        {
            return GestureConfigContract.AppearanceUiStyles.Default;
        }

        foreach (var character in normalized)
        {
            if (!char.IsAsciiLetterLower(character) && !char.IsAsciiDigit(character) && character != '-')
            {
                return GestureConfigContract.AppearanceUiStyles.Default;
            }
        }

        return normalized;
    }

    /// <summary>
    /// 图标风格偏好只接受 auto / line / filled（去首尾空白、忽略大小写），空值或非法值回落 auto（跟随界面风格）。
    /// </summary>
    internal static string NormalizeAppearanceIconVariant(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        return normalized is
            GestureConfigContract.IconVariants.Line or
            GestureConfigContract.IconVariants.Filled
            ? normalized
            : GestureConfigContract.IconVariants.Auto;
    }

    private static string NormalizeSeedColor(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var normalized = value.Trim();
        if (!normalized.StartsWith('#'))
        {
            normalized = $"#{normalized}";
        }

        if (normalized.Length == 4 &&
            char.IsAsciiHexDigit(normalized[1]) &&
            char.IsAsciiHexDigit(normalized[2]) &&
            char.IsAsciiHexDigit(normalized[3]))
        {
            normalized = $"#{normalized[1]}{normalized[1]}{normalized[2]}{normalized[2]}{normalized[3]}{normalized[3]}";
        }

        if (normalized.Length != 7)
        {
            return fallback;
        }

        for (var index = 1; index < normalized.Length; index++)
        {
            if (!char.IsAsciiHexDigit(normalized[index]))
            {
                return fallback;
            }
        }

        return normalized.ToUpperInvariant();
    }

    internal static string NormalizeOverlayAppearanceTheme(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        return normalized is
            GestureConfigContract.OverlayAppearanceThemes.Classic or
            GestureConfigContract.OverlayAppearanceThemes.Expressive or
            GestureConfigContract.OverlayAppearanceThemes.Fluent or
            GestureConfigContract.OverlayAppearanceThemes.Minimal
            ? normalized
            : GestureConfigContract.OverlayAppearanceThemes.Follow;
    }

    private static void NormalizeOverlayPalette(OverlayPaletteUiSettings palette)
    {
        palette.Light ??= new OverlayPaletteColorsUiSettings();
        palette.Dark ??= new OverlayPaletteColorsUiSettings();
        NormalizeOverlayPaletteColors(palette.Light);
        NormalizeOverlayPaletteColors(palette.Dark);
    }

    private static void NormalizeOverlayPaletteColors(OverlayPaletteColorsUiSettings colors)
    {
        colors.Surface = NormalizeOptionalHexColor(colors.Surface);
        colors.OnSurface = NormalizeOptionalHexColor(colors.OnSurface);
        colors.OnSurfaceVariant = NormalizeOptionalHexColor(colors.OnSurfaceVariant);
        colors.SurfaceContainerHigh = NormalizeOptionalHexColor(colors.SurfaceContainerHigh);
        colors.Primary = NormalizeOptionalHexColor(colors.Primary);
        colors.OnPrimary = NormalizeOptionalHexColor(colors.OnPrimary);
        colors.PrimaryContainer = NormalizeOptionalHexColor(colors.PrimaryContainer);
        colors.OnPrimaryContainer = NormalizeOptionalHexColor(colors.OnPrimaryContainer);
        colors.SecondaryContainer = NormalizeOptionalHexColor(colors.SecondaryContainer);
        colors.OnSecondaryContainer = NormalizeOptionalHexColor(colors.OnSecondaryContainer);
        colors.Tertiary = NormalizeOptionalHexColor(colors.Tertiary);
        colors.OnTertiary = NormalizeOptionalHexColor(colors.OnTertiary);
        colors.TertiaryContainer = NormalizeOptionalHexColor(colors.TertiaryContainer);
        colors.OnTertiaryContainer = NormalizeOptionalHexColor(colors.OnTertiaryContainer);
    }

    /// <summary>
    /// 浮层主题色板只保留合法 hex；空值或非法值归一化为空字符串，宿主渲染时据此回退到自定义颜色。
    /// </summary>
    internal static string NormalizeOptionalHexColor(string? value)
    {
        var normalized = (value ?? "").Trim();
        if (normalized.StartsWith('#'))
        {
            normalized = normalized[1..];
        }

        if (normalized.Length == 3 &&
            normalized.All(char.IsAsciiHexDigit))
        {
            normalized = string.Concat(normalized.Select(character => new string(character, 2)));
        }

        if (normalized.Length != 6 || !normalized.All(char.IsAsciiHexDigit))
        {
            return "";
        }

        return $"#{normalized.ToUpperInvariant()}";
    }

    private static string NormalizeColor(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static string NormalizeMouseTrailColor(string? value, string fallback)
    {
        var normalized = NormalizeColor(value, fallback);
        if (normalized.Length == 9 && normalized[0] == '#' && normalized.StartsWith("#FF", StringComparison.OrdinalIgnoreCase))
        {
            return $"#{normalized[3..]}";
        }

        return normalized;
    }

    private static List<ExcludedApplicationConfig> NormalizeExcludedApplications(IEnumerable<ExcludedApplicationConfig>? applications)
    {
        var result = new List<ExcludedApplicationConfig>();
        foreach (var application in applications ?? [])
        {
            var normalized = NormalizeExcludedApplication(application);
            if (string.IsNullOrWhiteSpace(normalized.Name) && string.IsNullOrWhiteSpace(normalized.Path))
            {
                continue;
            }

            if (!result.Any(existing => IsSameApplicationIdentity(existing, normalized)))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    private static ExcludedApplicationConfig NormalizeExcludedApplication(ExcludedApplicationConfig application)
    {
        var name = ApplicationIdentityNormalizer.NormalizeProcessName(application.Name);
        var path = (application.Path ?? "").Trim();
        var displayName = (application.DisplayName ?? "").Trim();
        return new ExcludedApplicationConfig
        {
            Name = name,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName,
            Path = path,
            DisableEdgeActions = application.DisableEdgeActions
        };
    }

    private static bool IsSameApplicationIdentity(ExcludedApplicationConfig left, ExcludedApplicationConfig right)
    {
        if (!string.IsNullOrWhiteSpace(left.Path) && !string.IsNullOrWhiteSpace(right.Path))
        {
            return string.Equals(left.Path.Trim(), right.Path.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(
            ApplicationIdentityNormalizer.NormalizeProcessName(left.Name),
            ApplicationIdentityNormalizer.NormalizeProcessName(right.Name),
            StringComparison.OrdinalIgnoreCase);
    }

    // 数值型界面设置统一“收敛到边界”：配置能读出数值时保留用户意图，只在越界时贴近最近的合法值。
    // 默认值由各设置类的属性初始化器提供，这里不再重复维护一份回退值。
    private static int ClampInteger(int value, int min, int max)
    {
        return Math.Min(max, Math.Max(min, value));
    }

    private static float ClampFloat(float value, float min, float max)
    {
        return Math.Min(max, Math.Max(min, value));
    }
}
