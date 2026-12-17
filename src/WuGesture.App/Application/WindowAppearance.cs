using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 配置窗口的外观解析：把 <c>uiSettings.appearance</c> 解析成标题栏/边框配色和深浅色标记，
/// 再同步到窗体底色、WebView 首帧背景、托盘菜单与自绘标题栏。
/// 自动保存会在每次编辑后调用，所以这里保留“签名未变就跳过”的短路，避免重复设置 DWM 属性
/// 和重绘标题栏。
/// </summary>
internal sealed class WindowAppearance
{
    private readonly MainForm owner;
    private readonly WebViewHost webViewHost;
    private readonly Func<TrayMenuController?> trayMenuController;
    private string? appliedSignature;

    public WindowAppearance(MainForm owner, WebViewHost webViewHost, Func<TrayMenuController?> trayMenuController)
    {
        this.owner = owner;
        this.webViewHost = webViewHost;
        this.trayMenuController = trayMenuController;
    }

    /// <summary>无条件应用一次外观；启动和恢复窗口时使用。</summary>
    public void Apply(AppearanceUiSettings appearance)
    {
        trayMenuController()?.ApplyAppearance(appearance);
        ResolveColors(appearance, out var captionColor, out var textColor, out var useDarkPalette);

        // Each colour falls back independently, so one malformed field cannot leave the whole window with the
        // white first-paint background.
        owner.BackColor = captionColor;
        webViewHost.SetInitialAppearance(captionColor, useDarkPalette, appearance.UiStyle);
        owner.ApplyTitleBarTheme(captionColor, textColor, useDarkPalette);
        owner.ApplyTitleBarHidden(appearance.HideTitleBar);
    }

    /// <summary>外观签名变化时才应用；自动保存的每次编辑都会走到这里。</summary>
    public void ApplyIfChanged(AppearanceUiSettings appearance)
    {
        var signature = Signature(appearance);
        if (string.Equals(signature, appliedSignature, StringComparison.Ordinal))
        {
            return;
        }

        appliedSignature = signature;
        Apply(appearance);
    }

    /// <summary>
    /// Captures every input <see cref="Apply"/> reads, including the resolved Windows light/dark
    /// preference, so callers can skip an identical re-application while still reacting to a real change.
    /// </summary>
    private static string Signature(AppearanceUiSettings appearance)
    {
        return string.Join(
            '\u001f',
            appearance.Theme,
            appearance.ColorSource,
            appearance.SeedColor,
            appearance.SchemeVariant,
            appearance.UiStyle,
            appearance.LightTitleBarColor,
            appearance.LightTitleBarTextColor,
            appearance.DarkTitleBarColor,
            appearance.DarkTitleBarTextColor,
            appearance.HideTitleBar ? "hidden" : "visible",
            SystemTheme.PrefersDarkMode() ? "dark" : "light");
    }

    private static void ResolveColors(
        AppearanceUiSettings appearance,
        out Color captionColor,
        out Color textColor,
        out bool useDarkPalette)
    {
        useDarkPalette = appearance.Theme == GestureConfigContract.AppearanceThemes.Dark ||
            (appearance.Theme == GestureConfigContract.AppearanceThemes.System && SystemTheme.PrefersDarkMode());
        var captionFallback = useDarkPalette ? Color.FromArgb(0x1B, 0x22, 0x2B) : Color.FromArgb(0xFF, 0xFF, 0xFF);
        var textFallback = useDarkPalette ? Color.FromArgb(0xED, 0xF2, 0xF7) : Color.FromArgb(0x16, 0x20, 0x2B);
        captionColor = GestureColorParser.Parse(
            useDarkPalette ? appearance.DarkTitleBarColor : appearance.LightTitleBarColor,
            captionFallback);
        textColor = GestureColorParser.Parse(
            useDarkPalette ? appearance.DarkTitleBarTextColor : appearance.LightTitleBarTextColor,
            textFallback);
    }
}
