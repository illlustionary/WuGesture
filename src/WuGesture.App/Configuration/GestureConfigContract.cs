namespace WuGesture.App.Configuration;

internal static class GestureConfigContract
{
    public static class Schema
    {
        public const int CurrentVersion = 1;
    }

    public static class Scopes
    {
        public const string Global = "global";
        public const string App = "app";
        public const string Category = "category";
    }

    public static class MouseButtons
    {
        public const string Left = "left";
        public const string Right = "right";
        public const string Middle = "middle";
    }

    public static class ActionTypes
    {
        public const string Hotkey = "hotkey";
        public const string Window = "window";
        public const string Volume = "volume";
        public const string Brightness = "brightness";
        public const string Program = "program";
        public const string Extension = "extension";
    }

    public static class Operations
    {
        public const string ToggleTopMost = "toggle-topmost";
        public const string ToggleMaximize = "toggle-maximize";
        public const string Minimize = "minimize";
        public const string Close = "close";
        public const string Increase = "increase";
        public const string Decrease = "decrease";
        public const string Mute = "mute";
    }

    public static class EdgeTriggerTypes
    {
        public const string Corner = "corner";
        public const string Friction = "friction";
        public const string Wheel = "wheel";

        /// <summary>
        /// A normal click (press and release without moving) inside the edge hot zone. The
        /// binding also carries <see cref="EdgeActionConfig.MouseButton"/>.
        /// </summary>
        public const string Click = "click";
    }

    public static class EdgeLocations
    {
        public const string TopLeft = "top-left";
        public const string TopRight = "top-right";
        public const string BottomLeft = "bottom-left";
        public const string BottomRight = "bottom-right";
        public const string Left = "left";
        public const string Right = "right";
        public const string Top = "top";
        public const string Bottom = "bottom";
    }

    public static class WheelDirections
    {
        public const string Up = "up";
        public const string Down = "down";
    }

    public static class CloseButtonBehaviors
    {
        public const string MinimizeToTray = "minimize-to-tray";
        public const string MinimizeToTaskbar = "minimize-to-taskbar";
        public const string Exit = "exit";
    }

    public static class WindowTargetModes
    {
        public const string StartWindow = "start-window";
        public const string CurrentWindow = "current-window";
    }

    /// <summary>
    /// Tray-hide retention policy for the WebView2 configuration host. Timed modes suspend the host
    /// so the next restore is instant, then release it once the idle period expires.
    /// </summary>
    public static class WebViewReleaseModes
    {
        public const string Immediate = "immediate";
        public const string FiveMinutes = "5m";
        public const string TenMinutes = "10m";
        public const string ThirtyMinutes = "30m";
        public const string Custom = "custom";
        public const string Never = "never";
    }

    /// <summary>
    /// How the app obtains administrator rights at startup. <see cref="SkipUac"/> relies on a
    /// "highest privileges" scheduled task, so it only prompts for UAC when the task is registered.
    /// </summary>
    public static class AppStartModes
    {
        public const string Normal = "normal";
        public const string Admin = "admin";
        public const string SkipUac = "skip-uac";
    }

    public static class AppearanceThemes
    {
        public const string System = "system";
        public const string Light = "light";
        public const string Dark = "dark";
    }

    public static class AppearanceColorSources
    {
        public const string Preset = "preset";
        public const string Custom = "custom";
        public const string System = "system";
    }

    public static class AppearanceSchemeVariants
    {
        public const string TonalSpot = "tonalSpot";
        public const string Neutral = "neutral";
        public const string Vibrant = "vibrant";
        public const string Expressive = "expressive";
        public const string Monochrome = "monochrome";
    }

    /// <summary>
    /// 界面风格 id 的基线值。桌面端不维护具体风格白名单：只要格式合法就原样保存并下发给前端，
    /// 风格是否存在由前端 <c>theme/uiStyles.ts</c> 注册表判定并回落 <see cref="Default"/>。
    /// </summary>
    public static class AppearanceUiStyles
    {
        public const string Default = "default";
    }

    /// <summary>
    /// 界面图标风格偏好：<see cref="Default"/> 默认（未选中空心线性，选中/激活项实心填充），
    /// <see cref="Auto"/> 跟随界面风格（MD3 经典线性，Expressive / Fluent 填充），
    /// <see cref="Line"/> / <see cref="Filled"/> 为全局手动覆盖，切换界面风格不改变手动选择。
    /// </summary>
    public static class IconVariants
    {
        public const string Default = "default";
        public const string Auto = "auto";
        public const string Line = "line";
        public const string Filled = "filled";
    }

    public static class UpdateSources
    {
        public const string Gitee = "gitee";
        public const string GitHub = "github";
    }

    /// <summary>
    /// 外部浮层（音量/亮度 OSD、手势提示）的外观主题：follow 跟随界面风格，其余为手动覆盖造型。
    /// </summary>
    public static class OverlayAppearanceThemes
    {
        public const string Follow = "follow";
        public const string Classic = "classic";
        public const string Expressive = "expressive";
        public const string Fluent = "fluent";
        public const string Minimal = "minimal";
        public const string Segmented = "segmented";
        public const string Ring = "ring";
    }

}
