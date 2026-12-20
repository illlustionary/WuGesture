namespace WuGesture.App;

/// <summary>
/// Pure startup-window decisions. When startup is supposed to display the configuration window, the form
/// stays hidden until the WebView2 page reports readiness (with the same timeout fallback as the tray
/// restore path) and is then revealed through the same route; background startup keeps its existing
/// hide-to-tray flow.
/// </summary>
internal static class StartupWindowPolicy
{
    /// <summary>
    /// Background startup (auto-start, or "show configuration window on launch" disabled) never opens the
    /// configuration window; the first launch after an update always shows it regardless of those settings.
    /// </summary>
    public static bool ShouldHideConfigWindowOnLaunch(
        bool isUpdateRestart,
        bool startHiddenToTray,
        bool showConfigWindowOnLaunch)
        => !isUpdateRestart && (startHiddenToTray || !showConfigWindowOnLaunch);

    /// <summary>
    /// Whether the startup form must wait for the configuration UI before it may become visible. The
    /// window's first show request is suppressed in the meantime so no blank frame is painted.
    /// </summary>
    public static bool ShouldWaitForWebUiBeforeReveal(bool hideConfigWindowOnLaunch)
        => !hideConfigWindowOnLaunch;

    /// <summary>
    /// Whether a show request must be suppressed because the startup window is still waiting for the UI.
    /// Once the reveal path has run it stays allowed, so later tray restores and single-instance wakes work
    /// exactly as before.
    /// </summary>
    public static bool ShouldSuppressShow(bool waitForWebUiBeforeReveal, bool startupShowAllowed)
        => waitForWebUiBeforeReveal && !startupShowAllowed;

    /// <summary>
    /// Whether the first reveal of the configuration window should apply the saved maximized state. The
    /// decision is made once; a window that is already maximized is left alone, and later tray restores or
    /// single-instance wakes never re-apply it, so they cannot override a state the user changed manually.
    /// </summary>
    public static bool ShouldMaximizeOnFirstReveal(bool pendingStartupMaximized, bool alreadyMaximized)
        => pendingStartupMaximized && !alreadyMaximized;
}
