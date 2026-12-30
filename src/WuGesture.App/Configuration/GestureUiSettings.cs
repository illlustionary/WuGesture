using System.Drawing;
using System.Text.Json.Serialization;

namespace WuGesture.App.Configuration;

internal sealed class GestureUiSettings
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

    public ExtensionsUiSettings Extensions { get; set; } = new();
}

/// <summary>
/// 扩展的启用状态。只持久化禁用列表：默认空列表表示全部启用，这样新安装的扩展不会因为
/// 不在旧的启用列表里而被默认禁用。
/// </summary>
internal sealed class ExtensionsUiSettings
{
    public List<string> Disabled { get; set; } = [];

    /// <summary>
    /// 任务栏控制扩展的目标隐藏状态（默认 false＝显示）。用户执行该扩展 <c>hide</c> 动作成功后置为
    /// true，执行 <c>show</c> 动作成功后置为 false，并写入配置；应用启动、扩展加载完成后按该状态恢复
    /// （true 时自动执行一次 hide）。禁用/卸载扩展及应用退出时只执行恢复显示，不改写该状态。
    /// </summary>
    public bool TaskbarHidden { get; set; }
}

internal sealed class AppearanceUiSettings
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

    /// <summary>
    /// 界面图标风格：<c>default</c> 默认（未选中空心、选中/激活实心），<c>auto</c> 跟随界面风格，
    /// <c>line</c> / <c>filled</c> 全局手动覆盖。
    /// </summary>
    public string IconVariant { get; set; } = GestureConfigContract.IconVariants.Default;

    /// <summary>
    /// 是否隐藏自绘标题栏（默认 false）。隐藏后整条标题栏消失、不保留拖动区或窗口按钮，
    /// 由前端页面铺满整个客户区；窗口仍保留原生缩放边框、Alt+Space / Alt+F4 / Win+方向键等系统行为。
    /// </summary>
    public bool HideTitleBar { get; set; }

    public string LightTitleBarColor { get; set; } = "#FFFFFF";

    public string LightTitleBarTextColor { get; set; } = "#16202B";

    public string DarkTitleBarColor { get; set; } = "#1B222B";

    public string DarkTitleBarTextColor { get; set; } = "#EDF2F7";

    /// <summary>
    /// 宿主自绘浮层跟随界面主题色板时使用的浅色/深色关键颜色。由前端在生成色板后回写；
    /// 旧配置没有该结构（或颜色为空）时浮层回退到各自的自定义颜色。
    /// </summary>
    public OverlayPaletteUiSettings OverlayPalette { get; set; } = new();
}

internal sealed class OverlayPaletteUiSettings
{
    public OverlayPaletteColorsUiSettings Light { get; set; } = new();

    public OverlayPaletteColorsUiSettings Dark { get; set; } = new();
}

/// <summary>
/// 浮层主题色板的一套颜色（camelCase 字段名与前端 <c>theme/overlayPalette.ts</c> 一致）。
/// 默认值为空字符串，表示尚未回写。
/// </summary>
internal sealed class OverlayPaletteColorsUiSettings
{
    public string Surface { get; set; } = "";

    public string OnSurface { get; set; } = "";

    public string OnSurfaceVariant { get; set; } = "";

    public string SurfaceContainerHigh { get; set; } = "";

    public string Primary { get; set; } = "";

    public string OnPrimary { get; set; } = "";

    public string PrimaryContainer { get; set; } = "";

    public string OnPrimaryContainer { get; set; } = "";

    public string SecondaryContainer { get; set; } = "";

    public string OnSecondaryContainer { get; set; } = "";

    public string Tertiary { get; set; } = "";

    public string OnTertiary { get; set; } = "";

    public string TertiaryContainer { get; set; } = "";

    public string OnTertiaryContainer { get; set; } = "";
}

internal sealed class SidebarUiSettings
{
    public bool Collapsed { get; set; }

    /// <summary>
    /// 侧边栏固定在布局内时是否只显示图标（隐藏文字）；收起后此设置保留，再次固定展开时沿用。
    /// 收起时的悬浮展开仍显示完整内容。
    /// </summary>
    public bool IconOnly { get; set; }

    /// <summary>侧边栏在布局内固定显示时的宽度（逻辑像素，200–420，默认 256）。</summary>
    public int Width { get; set; } = 256;

    public int RevealDistance { get; set; } = 24;

    /// <summary>仅图标模式下悬停分组图标弹出气泡的延迟（毫秒，0–3000，默认 500；0 立即弹出）。</summary>
    public int RailHoverDelay { get; set; } = 500;
}

internal sealed class AppBehaviorUiSettings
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

internal sealed class ExcludedApplicationConfig
{
    public string Name { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Path { get; set; } = "";

    public bool DisableGestures { get; set; } = true;

    public bool DisableEdgeActions { get; set; }
}

internal sealed class UpdateUiSettings
{
    public bool CheckForUpdates { get; set; } = true;

    public bool NotifyOnUpdateAvailable { get; set; } = true;

    public string Source { get; set; } = GestureConfigContract.UpdateSources.Gitee;
}

/// <summary>
/// 首次启动引导的完成状态。随配置一起导入/导出，因此换机恢复配置后不会重复弹出。
/// </summary>
internal sealed class OnboardingUiSettings
{
    public bool WelcomeCompleted { get; set; }
}

internal sealed class WebDavUiSettings
{
    public string Address { get; set; } = "";

    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public string RemotePath { get; set; } = "";

    public bool AutoBackupEnabled { get; set; }

    /// <summary>自动备份间隔（小时），支持 6/12/24，默认 24。</summary>
    public int AutoBackupIntervalHours { get; set; } = 24;

    /// <summary>是否用用户设置的加密密码加密保存 WebDAV 密码（默认关闭）。</summary>
    public bool PasswordEncryptionEnabled { get; set; }

    /// <summary>
    /// 编辑器传来的新加密密码明文，仅用于本次保存前转换为 DPAPI 保护的密钥；
    /// 不写入配置文件，也不由宿主回传前端。
    /// </summary>
    public string EncryptionPassword { get; set; } = "";

    /// <summary>
    /// 用 Windows DPAPI（当前用户）保护的加密密码（base64）。只保存在本地配置文件中，
    /// 导出配置时移除；运行时的 <see cref="Password"/> 始终是解密后的明文。
    /// </summary>
    [JsonIgnore]
    public string EncryptionKeyProtected { get; set; } = "";

    [JsonIgnore]
    internal string CachedPasswordCiphertext { get; set; } = "";

    [JsonIgnore]
    internal string CachedPasswordPlaintext { get; set; } = "";
}

internal sealed class MouseTrailUiSettings
{
    public const string DefaultInactiveColor = "#BDBDBD";
    public const string DefaultActiveColor = "#87CEEB";

    public bool? Enabled { get; set; } = true;

    public string InactiveColor { get; set; } = DefaultInactiveColor;

    public string ActiveColor { get; set; } = DefaultActiveColor;

    public float InactiveThickness { get; set; } = 3f;

    public float ActiveThickness { get; set; } = 3f;

    public int InactiveOpacity { get; set; } = 74;

    public int ActiveOpacity { get; set; } = 100;
}

internal sealed class GestureHintUiSettings
{
    public bool? Enabled { get; set; } = true;

    public const string DefaultTextColor = "#FFFFFF";
    public const string DefaultBackgroundColor = "#12181F";

    /// <summary>是否在提示窗右侧显示识别到的手势方向（Classic 小号路径文字 / Expressive 圆角路径徽章；极简胶囊不显示路径）。</summary>
    public bool ShowGesturePath { get; set; } = true;

    /// <summary>
    /// 是否启用未匹配超长手势彩蛋：方向数 &gt;20 时随机显示彩蛋短语并播放语音；
    /// 关闭后仍显示普通方向箭头且不播放语音。默认开启。
    /// </summary>
    public bool EasterEggEnabled { get; set; } = true;

    /// <summary>
    /// 是否播放彩蛋语音（仅在 <see cref="EasterEggEnabled"/> 开启时生效）。
    /// 默认关闭；关闭时仍按单会话固定逻辑显示彩蛋短语，但不播放语音、不改变短语选择。
    /// </summary>
    public bool EasterEggSoundEnabled { get; set; }

    public int DisplayDurationMs { get; set; } = 300;

    public int FadeDurationMs { get; set; } = 240;

    public string FontFamily { get; set; } = "Segoe UI Semibold";

    public float FontSize { get; set; } = 22f;

    public string TextColor { get; set; } = DefaultTextColor;

    public string BackgroundColor { get; set; } = DefaultBackgroundColor;

    public int BackgroundOpacity { get; set; } = 90;

    /// <summary>左右内边距（DIP，0–64，默认 20）；手势提示宽度始终按内容自适应。</summary>
    public int HorizontalPadding { get; set; } = 20;

    /// <summary>提示高度占工作区高度的百分比（2–25，默认 5）。</summary>
    public int HeightPercent { get; set; } = 5;

    /// <summary>
    /// 是否跟随外观主题预设圆角。旧配置没有该字段时为 null，归一化时按旧版
    /// <see cref="CornerRadius"/> 哨兵（0 表示跟随预设）推断并写回非 null 布尔值。
    /// </summary>
    public bool? CornerRadiusFollowPreset { get; set; }

    /// <summary>自定义圆角（像素，0–80，默认 16）；仅在 <see cref="CornerRadiusFollowPreset"/> 为 false 时用于渲染。</summary>
    public float CornerRadius { get; set; } = DefaultCornerRadius;

    /// <summary>圆角默认值，同时用于旧配置缺少圆角字段时识别“跟随预设”语义。</summary>
    public const float DefaultCornerRadius = 16f;

    /// <summary>follow（跟随界面风格）/ classic / expressive / minimal。</summary>
    public string AppearanceTheme { get; set; } = GestureConfigContract.OverlayAppearanceThemes.Follow;

    public int OffsetX { get; set; }

    public int OffsetY { get; set; }

    /// <summary>旧版“距离底部百分比”。仅用于旧配置迁移到 <see cref="OffsetY"/>，迁移后清空、不再写回。</summary>
    [JsonPropertyName("bottomOffsetPercent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyBottomOffsetPercent { get; set; }
}

internal sealed class LevelOsdUiSettings
{
    /// <summary>音量/亮度提示总开关；关闭后两类 OSD 都不显示。</summary>
    public bool? Enabled { get; set; } = true;

    /// <summary>亮度提示是否跟随音量的卡片配置；关闭后恢复使用 <see cref="Brightness"/> 的独立配置。默认开启。</summary>
    public bool? ShareConfig { get; set; } = true;

    /// <summary>音量提示卡片的独立配置。</summary>
    public LevelOsdCardUiSettings Volume { get; set; } = new();

    /// <summary>亮度提示卡片的独立配置（默认强调色为亮度黄色）。</summary>
    public LevelOsdCardUiSettings Brightness { get; set; } = new()
    {
        AccentColor = LevelOsdCardUiSettings.DefaultBrightnessAccentColor
    };
}

/// <summary>
/// 单个音量或亮度 OSD 的完整卡片配置。音量与亮度提示各持有一份、互不影响。
/// </summary>
internal sealed class LevelOsdCardUiSettings
{
    public const string DefaultBackgroundColor = "#28282C";
    public const string DefaultTextColor = "#DCDCDC";
    public const string DefaultTrackColor = "#464646";
    public const string DefaultVolumeAccentColor = "#64C8FF";
    public const string DefaultBrightnessAccentColor = "#FFC828";

    public int DisplayDurationMs { get; set; } = 300;

    public int FadeDurationMs { get; set; } = 240;

    public string BackgroundColor { get; set; } = DefaultBackgroundColor;

    public int BackgroundOpacity { get; set; } = 88;

    public string TextColor { get; set; } = DefaultTextColor;

    public string TrackColor { get; set; } = DefaultTrackColor;

    /// <summary>进度条强调色（音量默认蓝、亮度默认黄）。</summary>
    public string AccentColor { get; set; } = DefaultVolumeAccentColor;

    public int Width { get; set; } = 210;

    /// <summary>
    /// 是否按当前造型预设宽度自适应：true 时使用造型预设宽度（classic 260 / expressive 240 /
    /// fluent 300 / minimal 300）；false 时使用 <see cref="Width"/>。
    /// 旧配置没有该字段时为 null，归一化时按旧版 autoSize 推断并写回非 null 布尔值，缺省为 true。
    /// </summary>
    public bool? AutoWidth { get; set; }

    /// <summary>
    /// 高度占造型预设高度的百分比（50–200，默认 100）。
    /// 有效高度 = round(造型预设高度 × HeightPercent / 100)，预设高度 classic 120 / expressive 220 / fluent 56 / minimal 64。
    /// </summary>
    public int HeightPercent { get; set; } = 100;

    /// <summary>
    /// 是否跟随外观主题预设圆角。旧配置没有该字段时为 null，归一化时按旧版
    /// <see cref="CornerRadius"/> 哨兵（0 表示跟随预设）推断并写回非 null 布尔值。
    /// </summary>
    public bool? CornerRadiusFollowPreset { get; set; }

    /// <summary>自定义圆角（像素，0–210，默认 20）；仅在 <see cref="CornerRadiusFollowPreset"/> 为 false 时用于渲染。</summary>
    public int CornerRadius { get; set; } = DefaultCornerRadius;

    /// <summary>圆角默认值，同时用于旧配置缺少圆角字段时识别“跟随预设”语义。</summary>
    public const int DefaultCornerRadius = 20;

    public const int DefaultShadowSpread = 0;

    /// <summary>卡片外阴影扩散范围（DIP，0–32，默认 0）；与模糊均为 0 时不显示阴影。</summary>
    public int ShadowSpread { get; set; } = DefaultShadowSpread;

    public const int DefaultShadowBlur = 29;

    /// <summary>卡片外阴影模糊半径（DIP，0–64，默认 29）；0 为清晰硬边投影。</summary>
    public int ShadowBlur { get; set; } = DefaultShadowBlur;

    public const int DefaultShadowOpacity = 20;

    /// <summary>卡片外阴影整体不透明度（百分比，0–100，默认 20）；0 不显示阴影。</summary>
    public int ShadowOpacity { get; set; } = DefaultShadowOpacity;

    public const int DefaultShadowOffsetX = 0;

    /// <summary>卡片外阴影水平偏移（DIP，-32–32，默认 0）。</summary>
    public int ShadowOffsetX { get; set; } = DefaultShadowOffsetX;

    public const int DefaultShadowOffsetY = 7;

    /// <summary>卡片外阴影垂直偏移（DIP，-32–32，默认 7）。</summary>
    public int ShadowOffsetY { get; set; } = DefaultShadowOffsetY;

    public const string DefaultShadowColor = "#64646F";

    /// <summary>卡片外阴影颜色（6 位十六进制，默认 #64646F；不透明度由 <see cref="ShadowOpacity"/> 控制）。</summary>
    public string ShadowColor { get; set; } = DefaultShadowColor;

    /// <summary>是否隐藏 OSD 图标；隐藏后文字自动居中，进度条保留。</summary>
    public bool HideIcon { get; set; }

    /// <summary>是否隐藏 OSD 文字（标签与百分比读数）；隐藏后图标自动居中，进度条保留。</summary>
    public bool HideText { get; set; }

    /// <summary>follow（跟随界面风格）/ classic / expressive / fluent / minimal / segmented / ring。</summary>
    public string AppearanceTheme { get; set; } = GestureConfigContract.OverlayAppearanceThemes.Follow;

    /// <summary>
    /// MD3 经典（classic）造型下顶部内容行（图标/标签/读数）与底部进度条行之间的纵向行间距（DIP，0–48）。
    /// 默认 24 保持原 classic 布局；按卡片高度动态收敛，其他造型忽略。
    /// </summary>
    public int ClassicRowGap { get; set; } = 24;

    /// <summary>标签与读数文字相对各造型预设字号的缩放百分比（25–400，默认 100）。</summary>
    public int TextScale { get; set; } = 100;

    /// <summary>图标 / Expressive 圆形图标相对各造型预设尺寸的缩放百分比（25–400，默认 100）。</summary>
    public int IconScale { get; set; } = 100;

    /// <summary>以屏幕工作区中心为原点的水平偏移。</summary>
    public int OffsetX { get; set; }

    /// <summary>以屏幕工作区中心为原点的垂直偏移。</summary>
    public int OffsetY { get; set; }

    /// <summary>
    /// 旧版“自动尺寸”开关。仅用于迁移旧配置：只有旧 autoSize、没有新 autoWidth 时据此推断
    /// <see cref="AutoWidth"/>；归一化后清空、不再写回。
    /// </summary>
    [JsonPropertyName("autoSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyAutoSize { get; set; } = true;
}

internal sealed class GestureSensitivityUiSettings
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
