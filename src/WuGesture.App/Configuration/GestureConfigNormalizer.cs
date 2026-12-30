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
        config.UiSettings.Extensions ??= new ExtensionsUiSettings();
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
            // 轨迹只用于配置界面的 SVG 预览，规范化不影响规则匹配身份。
            rule.Trajectory = GestureTrajectory.NormalizeStoredPoints(rule.Trajectory);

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
        // HideTitleBar 是普通 bool，默认 false（模型初始值）；保留用户开启后的 true，旧配置缺失该字段保持 false，无需额外处理。
        appearance.LightTitleBarColor = NormalizeColor(appearance.LightTitleBarColor, defaultAppearance.LightTitleBarColor);
        appearance.LightTitleBarTextColor = NormalizeColor(appearance.LightTitleBarTextColor, defaultAppearance.LightTitleBarTextColor);
        appearance.DarkTitleBarColor = NormalizeColor(appearance.DarkTitleBarColor, defaultAppearance.DarkTitleBarColor);
        appearance.DarkTitleBarTextColor = NormalizeColor(appearance.DarkTitleBarTextColor, defaultAppearance.DarkTitleBarTextColor);
        appearance.OverlayPalette ??= new OverlayPaletteUiSettings();
        NormalizeOverlayPalette(appearance.OverlayPalette);

        var sidebar = settings.Sidebar;
        sidebar.Width = ClampInteger(sidebar.Width, 200, 420);
        sidebar.RevealDistance = ClampInteger(sidebar.RevealDistance, 4, 80);
        sidebar.RailHoverDelay = ClampInteger(sidebar.RailHoverDelay, 0, 3000);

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
        // bool 字段缺省即 true（由模型初始值提供），保留用户关闭后的 false；EasterEggEnabled 同样默认 true。
        // EasterEggSoundEnabled 默认 false（模型初始值），保留用户开启后的 true，旧配置缺失该字段保持 false，无需额外处理。
        gestureHint.DisplayDurationMs = ClampInteger(gestureHint.DisplayDurationMs, 0, 10000);
        gestureHint.FadeDurationMs = ClampInteger(gestureHint.FadeDurationMs, 0, 1000);
        gestureHint.FontFamily = string.IsNullOrWhiteSpace(gestureHint.FontFamily)
            ? defaultGestureHint.FontFamily
            : gestureHint.FontFamily.Trim();
        gestureHint.FontSize = ClampFloat(gestureHint.FontSize, 10f, 48f);
        gestureHint.TextColor = NormalizeColor(gestureHint.TextColor, defaultGestureHint.TextColor);
        gestureHint.BackgroundColor = NormalizeColor(gestureHint.BackgroundColor, defaultGestureHint.BackgroundColor);
        gestureHint.BackgroundOpacity = ClampInteger(gestureHint.BackgroundOpacity, 0, 100);
        gestureHint.HorizontalPadding = ClampInteger(gestureHint.HorizontalPadding, 0, 64);
        gestureHint.HeightPercent = ClampInteger(gestureHint.HeightPercent, 2, 25);
        var legacyBottomOffsetPercent = gestureHint.LegacyBottomOffsetPercent;
        var hintFollowPreset = gestureHint.CornerRadiusFollowPreset;
        var hintCornerRadius = gestureHint.CornerRadius;
        if (legacyBottomOffsetPercent is not null && Math.Abs(hintCornerRadius - 28f) < 0.001f)
        {
            // 旧版默认圆角 28 表示“未自定义”；迁移后使用外观主题预设圆角。
            hintCornerRadius = 0f;
        }

        if (hintFollowPreset is null)
        {
            // 旧配置没有 FollowPreset：旧版用 0 作为“跟随预设”哨兵；新模型默认值与缺省字段同样视为跟随预设。
            if (hintCornerRadius <= 0f || Math.Abs(hintCornerRadius - GestureHintUiSettings.DefaultCornerRadius) < 0.001f)
            {
                hintFollowPreset = true;
                hintCornerRadius = hintCornerRadius <= 0f
                    ? GestureHintUiSettings.DefaultCornerRadius
                    : hintCornerRadius;
            }
            else
            {
                hintFollowPreset = false;
            }
        }

        hintCornerRadius = ClampFloat(hintCornerRadius, 0f, 80f);
        if (hintFollowPreset.Value && hintCornerRadius <= 0f)
        {
            // 跟随预设时仍保留一个可用的自定义回退值，便于用户之后取消“跟随预设”。
            hintCornerRadius = GestureHintUiSettings.DefaultCornerRadius;
        }

        gestureHint.CornerRadiusFollowPreset = hintFollowPreset;
        gestureHint.CornerRadius = hintCornerRadius;
        gestureHint.AppearanceTheme = NormalizeOverlayAppearanceTheme(gestureHint.AppearanceTheme);
        // 旧版 bottomOffsetPercent 只用于识别旧配置，不再换算位置：旧配置直接回落到居中（偏移 0）。
        gestureHint.LegacyBottomOffsetPercent = null;
        gestureHint.OffsetX = ClampInteger(gestureHint.OffsetX, -2000, 2000);
        gestureHint.OffsetY = ClampInteger(gestureHint.OffsetY, -2000, 2000);

        var levelOsd = settings.LevelOsd;
        levelOsd.Enabled ??= true;
        levelOsd.ShareConfig ??= true;
        levelOsd.Volume = NormalizeLevelOsdCard(levelOsd.Volume, brightness: false);
        levelOsd.Brightness = NormalizeLevelOsdCard(levelOsd.Brightness, brightness: true);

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
        webDav.EncryptionPassword ??= "";
        webDav.AutoBackupIntervalHours = NormalizeWebDavAutoBackupIntervalHours(webDav.AutoBackupIntervalHours);
        if (!webDav.PasswordEncryptionEnabled)
        {
            webDav.EncryptionKeyProtected = "";
            webDav.EncryptionPassword = "";
        }

        if (string.IsNullOrWhiteSpace(webDav.Address))
        {
            webDav.AutoBackupEnabled = false;
        }

        var update = settings.Update;
        update.Source = NormalizeUpdateSource(update.Source);

        settings.Extensions.Disabled = NormalizeExtensionIds(settings.Extensions.Disabled);
    }

    /// <summary>
    /// 扩展 id 按忽略大小写去重（与扩展管理器的 id 比较规则一致），去首尾空白并丢弃空项。
    /// </summary>
    private static List<string> NormalizeExtensionIds(IEnumerable<string>? values)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values ?? [])
        {
            var normalized = (value ?? "").Trim();
            if (normalized.Length > 0 && seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    private static int NormalizeWebDavAutoBackupIntervalHours(int value)
    {
        return value switch
        {
            6 or 12 => value,
            _ => 24
        };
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
    /// 图标风格偏好只接受 default / auto / line / filled（去首尾空白、忽略大小写），空值或非法值回落 default（默认：空心/选中实心）。
    /// </summary>
    internal static string NormalizeAppearanceIconVariant(string? value)
    {
        var normalized = (value ?? "").Trim().ToLowerInvariant();
        return normalized is
            GestureConfigContract.IconVariants.Default or
            GestureConfigContract.IconVariants.Auto or
            GestureConfigContract.IconVariants.Line or
            GestureConfigContract.IconVariants.Filled
            ? normalized
            : GestureConfigContract.IconVariants.Default;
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
            GestureConfigContract.OverlayAppearanceThemes.Minimal or
            GestureConfigContract.OverlayAppearanceThemes.Segmented or
            GestureConfigContract.OverlayAppearanceThemes.Ring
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

    private static string NormalizeHexColor(string? value, string fallback)
    {
        var normalized = NormalizeOptionalHexColor(value);
        return normalized.Length == 0 ? fallback : normalized;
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
            DisableGestures = application.DisableGestures,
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
    internal static LevelOsdCardUiSettings NormalizeLevelOsdCard(LevelOsdCardUiSettings? card, bool brightness)
    {
        var defaultAccentColor = brightness
            ? LevelOsdCardUiSettings.DefaultBrightnessAccentColor
            : LevelOsdCardUiSettings.DefaultVolumeAccentColor;
        card ??= new LevelOsdCardUiSettings { AccentColor = defaultAccentColor };
        var followPreset = card.CornerRadiusFollowPreset;
        var cornerRadius = card.CornerRadius;
        if (followPreset is null)
        {
            // 旧配置没有 FollowPreset：0 哨兵与模型默认值视为跟随预设，其余正值按旧自定义圆角保留。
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

        cornerRadius = ClampInteger(cornerRadius, 0, 210);
        if (followPreset.Value && cornerRadius <= 0)
        {
            cornerRadius = LevelOsdCardUiSettings.DefaultCornerRadius;
        }

        var autoWidth = card.AutoWidth ?? card.LegacyAutoSize ?? true;
        return new LevelOsdCardUiSettings
        {
            DisplayDurationMs = ClampInteger(card.DisplayDurationMs, 0, 5000),
            FadeDurationMs = ClampInteger(card.FadeDurationMs, 0, 1000),
            BackgroundColor = NormalizeColor(card.BackgroundColor, LevelOsdCardUiSettings.DefaultBackgroundColor),
            BackgroundOpacity = ClampInteger(card.BackgroundOpacity, 0, 100),
            TextColor = NormalizeColor(card.TextColor, LevelOsdCardUiSettings.DefaultTextColor),
            TrackColor = NormalizeColor(card.TrackColor, LevelOsdCardUiSettings.DefaultTrackColor),
            AccentColor = NormalizeColor(card.AccentColor, defaultAccentColor),
            Width = ClampInteger(card.Width, 120, 480),
            AutoWidth = autoWidth,
            HeightPercent = ClampInteger(card.HeightPercent, 50, 200),
            CornerRadiusFollowPreset = followPreset,
            CornerRadius = cornerRadius,
            ShadowSpread = ClampInteger(card.ShadowSpread, OverlayMetrics.LevelOsdShadowSpreadMin, OverlayMetrics.LevelOsdShadowSpreadMax),
            ShadowBlur = ClampInteger(card.ShadowBlur, OverlayMetrics.LevelOsdShadowBlurMin, OverlayMetrics.LevelOsdShadowBlurMax),
            ShadowOpacity = ClampInteger(card.ShadowOpacity, OverlayMetrics.LevelOsdShadowOpacityMin, OverlayMetrics.LevelOsdShadowOpacityMax),
            ShadowOffsetX = ClampInteger(card.ShadowOffsetX, OverlayMetrics.LevelOsdShadowOffsetMin, OverlayMetrics.LevelOsdShadowOffsetMax),
            ShadowOffsetY = ClampInteger(card.ShadowOffsetY, OverlayMetrics.LevelOsdShadowOffsetMin, OverlayMetrics.LevelOsdShadowOffsetMax),
            ShadowColor = NormalizeHexColor(card.ShadowColor, LevelOsdCardUiSettings.DefaultShadowColor),
            HideIcon = card.HideIcon,
            HideText = card.HideText,
            AppearanceTheme = NormalizeOverlayAppearanceTheme(card.AppearanceTheme),
            ClassicRowGap = ClampInteger(card.ClassicRowGap, 0, 48),
            TextScale = ClampInteger(card.TextScale, 25, 400),
            IconScale = ClampInteger(card.IconScale, 25, 400),
            OffsetX = ClampInteger(card.OffsetX, -2000, 2000),
            OffsetY = ClampInteger(card.OffsetY, -2000, 2000),
            LegacyAutoSize = null
        };
    }

}
