using System.Drawing;

namespace WuGesture.App.Configuration;

public sealed class GestureUiSettings
{
    public AppearanceUiSettings Appearance { get; set; } = new();

    public SidebarUiSettings Sidebar { get; set; } = new();

    public MouseTrailUiSettings MouseTrail { get; set; } = new();

    public GestureHintUiSettings GestureHint { get; set; } = new();

    public LevelOsdUiSettings LevelOsd { get; set; } = new();

    public GestureSensitivityUiSettings GestureSensitivity { get; set; } = new();

    public AppBehaviorUiSettings AppBehavior { get; set; } = new();

    public WebDavUiSettings WebDav { get; set; } = new();

    public UpdateUiSettings Update { get; set; } = new();

    public OnboardingUiSettings Onboarding { get; set; } = new();
}

public sealed class AppearanceUiSettings
{
    public string Theme { get; set; } = GestureConfigContract.AppearanceThemes.System;

    public string ColorSource { get; set; } = GestureConfigContract.AppearanceColorSources.Preset;

    public string SeedColor { get; set; } = "#529EF1";

    public string SchemeVariant { get; set; } = GestureConfigContract.AppearanceSchemeVariants.TonalSpot;

    /// <summary>
    /// 界面风格包 id（对应前端 <c>styles/ui-styles/_&lt;id&gt;.scss</c> 与 <c>theme/uiStyles.ts</c> 注册表）。
    /// 这里只做宽松格式校验，不识别具体风格；未知 id 由前端统一回落 <c>default</c>。
    /// </summary>
    public string UiStyle { get; set; } = GestureConfigContract.AppearanceUiStyles.Default;

    public string LightTitleBarColor { get; set; } = "#FFFFFF";

    public string LightTitleBarTextColor { get; set; } = "#16202B";

    public string DarkTitleBarColor { get; set; } = "#1B222B";

    public string DarkTitleBarTextColor { get; set; } = "#EDF2F7";
}

public sealed class SidebarUiSettings
{
    public bool Collapsed { get; set; }

    public int RevealDistance { get; set; } = 24;
}

public sealed class AppBehaviorUiSettings
{
    public bool LaunchAtStartup { get; set; }

    public bool ShowConfigWindowOnLaunch { get; set; } = true;

    public string StartMode { get; set; } = GestureConfigContract.AppStartModes.Normal;

    public string CloseButtonBehavior { get; set; } = GestureConfigContract.CloseButtonBehaviors.MinimizeToTray;

    public string TargetWindowMode { get; set; } = GestureConfigContract.WindowTargetModes.StartWindow;

    public bool DisableGesturesInFullscreen { get; set; }

    public bool DisableGesturesOnDesktop { get; set; }

    public bool DisableEdgeActionsInFullscreen { get; set; }

    /// <summary>
    /// Tray-hide retention policy for the WebView2 configuration UI. <c>immediate</c> releases the
    /// host right away (lowest memory), timed modes suspend it and release it after the idle period,
    /// and <c>never</c> keeps it suspended until the app exits.
    /// </summary>
    public string WebViewRelease { get; set; } = GestureConfigContract.WebViewReleaseModes.Immediate;

    /// <summary>
    /// Idle minutes used when <see cref="WebViewRelease"/> is <c>custom</c>.
    /// </summary>
    public int WebViewReleaseMinutes { get; set; } = 5;

    /// <summary>
    /// Width in physical pixels of the click edge hot zone. Only the click edge trigger uses
    /// this value; corners, friction edges and edge scrolling keep their own fixed widths.
    /// </summary>
    public int EdgeClickThickness { get; set; } = 5;

    /// <summary>
    /// Global switch for the press-time edge click hint. Individual click bindings can still
    /// opt out with <see cref="EdgeActionConfig.HintEnabled"/>.
    /// </summary>
    public bool EdgeClickHintEnabled { get; set; } = true;

    /// <summary>
    /// Global switch for the edge-scroll feedback hint. Individual wheel bindings can still
    /// opt out with <see cref="EdgeActionConfig.HintEnabled"/>.
    /// </summary>
    public bool EdgeScrollHintEnabled { get; set; } = true;

    public List<ExcludedApplicationConfig> ExcludedApplications { get; set; } = [];
}

public sealed class ExcludedApplicationConfig
{
    public string Name { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Path { get; set; } = "";

    public bool DisableEdgeActions { get; set; }
}

public sealed class UpdateUiSettings
{
    public bool CheckForUpdates { get; set; } = true;

    public string Source { get; set; } = GestureConfigContract.UpdateSources.Gitee;
}

/// <summary>
/// 首次启动引导的完成状态。随配置一起导入/导出，因此换机恢复配置后不会重复弹出。
/// </summary>
public sealed class OnboardingUiSettings
{
    public bool WelcomeCompleted { get; set; }
}

public sealed class WebDavUiSettings
{
    public string Address { get; set; } = "";

    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public string RemotePath { get; set; } = "";
}

public sealed class MouseTrailUiSettings
{
    public bool? Enabled { get; set; } = true;

    public string InactiveColor { get; set; } = "#BDBDBD";

    public string ActiveColor { get; set; } = "#87CEEB";

    public float InactiveThickness { get; set; } = 3f;

    public float ActiveThickness { get; set; } = 3f;

    public int InactiveOpacity { get; set; } = 74;

    public int ActiveOpacity { get; set; } = 100;
}

public sealed class GestureHintUiSettings
{
    public bool? Enabled { get; set; } = true;

    public int DisplayDurationMs { get; set; } = 300;

    public int FadeDurationMs { get; set; } = 240;

    public string FontFamily { get; set; } = "Segoe UI Semibold";

    public float FontSize { get; set; } = 22f;

    public string TextColor { get; set; } = "#FFFFFF";

    public string BackgroundColor { get; set; } = "#12181F";

    public int BackgroundOpacity { get; set; } = 90;

    public int WidthPercent { get; set; } = 10;

    public bool AutoWidth { get; set; } = true;

    public int HeightPercent { get; set; } = 5;

    public float CornerRadius { get; set; } = 28f;

    public int BottomOffsetPercent { get; set; } = 6;
}

public sealed class LevelOsdUiSettings
{
    public bool? Enabled { get; set; } = true;

    public int DisplayDurationMs { get; set; } = 1800;

    public int FadeDurationMs { get; set; } = 240;

    public string BackgroundColor { get; set; } = "#28282C";

    public int BackgroundOpacity { get; set; } = 88;

    public string TextColor { get; set; } = "#DCDCDC";

    public string TrackColor { get; set; } = "#464646";

    public string VolumeColor { get; set; } = "#64C8FF";

    public string BrightnessColor { get; set; } = "#FFC828";

    public int Width { get; set; } = 210;

    public int Height { get; set; } = 190;

    public int CornerRadius { get; set; } = 22;

    public string Position { get; set; } = GestureConfigContract.LevelOsdPositions.Center;

    public int OffsetX { get; set; }

    public int OffsetY { get; set; }
}

public sealed class GestureSensitivityUiSettings
{
    public int Percent { get; set; } = 110;
}

internal static class GestureColorParser
{
    public static Color Parse(string? value, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var normalized = value.Trim();

        if (normalized.StartsWith('#'))
        {
            normalized = normalized[1..];
        }

        if (normalized.Length == 6 && int.TryParse(normalized, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
        {
            return Color.FromArgb(unchecked((int)0xFF000000) | rgb);
        }

        if (normalized.Length == 8 &&
            uint.TryParse(normalized, System.Globalization.NumberStyles.HexNumber, null, out var argb))
        {
            return Color.FromArgb(unchecked((int)argb));
        }

        try
        {
            return ColorTranslator.FromHtml(value);
        }
        catch
        {
            return fallback;
        }
    }
}
