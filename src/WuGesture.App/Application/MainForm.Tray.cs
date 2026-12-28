using System.ComponentModel;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

internal sealed partial class MainForm : Form
{
    private void OnResize(object? sender, EventArgs e)
    {
        InvalidateTitleBar();
        if (WindowState != FormWindowState.Minimized)
        {
            PostWindowStateIfChanged();

            // An update check that finished while the window was hidden or minimized is cached until the UI is
            // promptable. Flush it as soon as the window is back on screen, otherwise it stays stuck until the
            // next check or WebView reload.
            updateCoordinator.PostPendingPrompt();
        }
    }

    /// <summary>
    /// 最大化状态变化时通知前端（隐藏标题栏时前端据此取消窗口内边距/圆角）。
    /// 启动最大化、Win+方向键、双击标题栏等都会触发 Resize；最小化期间不推送。
    /// </summary>
    private void PostWindowStateIfChanged()
    {
        var maximized = WindowState == FormWindowState.Maximized;
        if (lastPostedWindowMaximized == maximized)
        {
            return;
        }

        lastPostedWindowMaximized = maximized;
        TryPostWebMessage(WebViewOutboundPayloadFactory.WindowState(maximized));
    }

    private bool ShouldKeepWindowHidden()
    {
        return TrayVisibilityPolicy.ShouldKeepHidden(
            isHiddenToTray,
            isRestoringConfiguration,
            isClosing || isExiting || IsDisposed || Disposing);
    }

    /// <summary>
    /// Hides the configuration window immediately and releases the WebView2 host.
    /// </summary>
    /// <remarks>
    /// The close request must not minimize first. While Alt+Tab or Task View is open, the shell keeps a
    /// snapshot of the visible windows; a minimize leaves the form in that snapshot, and Explorer can restore
    /// it after the WebView2 host has been released, which paints an empty configuration window. Hiding
    /// synchronously takes the form out of the switcher before the close request returns, and
    /// <see cref="ShouldKeepWindowHidden"/> rejects any later shell-initiated show.
    /// </remarks>
    private void HideToTray()
    {
        if (!TrayVisibilityPolicy.ShouldHideToTray(
                isHiddenToTray,
                isClosing || isExiting || IsDisposed || Disposing))
        {
            return;
        }

        isHiddenToTray = true;
        CloseBootSplashImmediately();
        ForceHideWindow();

        var releaseAfter = GetWebViewReleaseDelay();
        if (releaseAfter == TimeSpan.Zero)
        {
            AppLogger.Information("MainForm", "hidden-to-tray", "The configuration window was hidden; releasing the WebView2 host.");
            CancelWebViewIdleRelease();
            DisposeWebView();
            return;
        }

        AppLogger.Information(
            "MainForm",
            "hidden-to-tray",
            releaseAfter is { } configuredDelay
                ? $"The configuration window was hidden; keeping a suspended WebView2 host for {configuredDelay.TotalMinutes:0} minute(s)."
                : "The configuration window was hidden; keeping a suspended WebView2 host until exit.");

        // Suspend only after the window is hidden: WebView2 refuses to suspend a visible view.
        _ = webViewHost.SuspendAsync();
        if (releaseAfter is { } idleDelay)
        {
            StartWebViewIdleRelease(idleDelay);
        }
        else
        {
            CancelWebViewIdleRelease();
        }
    }

    /// <summary>
    /// Resolves how long the configuration host survives in the tray. <see cref="TimeSpan.Zero"/> releases it
    /// immediately, a positive value suspends it and releases it after that idle period, and <c>null</c> keeps
    /// it suspended until the app exits.
    /// </summary>
    private TimeSpan? GetWebViewReleaseDelay()
    {
        var behavior = loadedConfig?.Config.UiSettings.AppBehavior;
        return behavior?.WebViewRelease switch
        {
            GestureConfigContract.WebViewReleaseModes.Never => null,
            GestureConfigContract.WebViewReleaseModes.FiveMinutes => TimeSpan.FromMinutes(5),
            GestureConfigContract.WebViewReleaseModes.TenMinutes => TimeSpan.FromMinutes(10),
            GestureConfigContract.WebViewReleaseModes.ThirtyMinutes => TimeSpan.FromMinutes(30),
            GestureConfigContract.WebViewReleaseModes.Custom => TimeSpan.FromMinutes(
                Math.Clamp(behavior?.WebViewReleaseMinutes ?? 5, 1, 1440)),
            _ => TimeSpan.Zero
        };
    }

    private void StartWebViewIdleRelease(TimeSpan delay)
    {
        CancelWebViewIdleRelease();

        var timer = new System.Windows.Forms.Timer
        {
            Interval = (int)Math.Clamp(delay.TotalMilliseconds, 1000, int.MaxValue)
        };
        timer.Tick += OnWebViewIdleReleaseTick;
        webViewIdleReleaseTimer = timer;
        timer.Start();
    }

    private void OnWebViewIdleReleaseTick(object? sender, EventArgs e)
    {
        CancelWebViewIdleRelease();
        if (!isHiddenToTray || isClosing || IsDisposed || Disposing)
        {
            return;
        }

        AppLogger.Information(
            "MainForm",
            "webview-idle-released",
            "Released the suspended WebView2 host after the configured tray idle period.");
        DisposeWebView();
    }

    private void CancelWebViewIdleRelease()
    {
        if (webViewIdleReleaseTimer is null)
        {
            return;
        }

        webViewIdleReleaseTimer.Stop();
        webViewIdleReleaseTimer.Tick -= OnWebViewIdleReleaseTick;
        webViewIdleReleaseTimer.Dispose();
        webViewIdleReleaseTimer = null;
    }

    private bool HandleConfiguredUserClose()
    {
        if (isExiting)
        {
            return false;
        }

        var closeButtonBehavior = GetCloseButtonBehavior();
        if (closeButtonBehavior == GestureConfigContract.CloseButtonBehaviors.Exit)
        {
            isExiting = true;
            return false;
        }

        if (closeButtonBehavior == GestureConfigContract.CloseButtonBehaviors.MinimizeToTaskbar)
        {
            MinimizeToTaskbar();
        }
        else
        {
            HideToTrayOnClose();
        }

        return true;
    }

    private void HideToTrayOnClose()
    {
        SaveWindowState();
        hotkeyRecorder.Stop();
        gestureService?.StopRecording();
        isEditorPaused = false;
        ApplyGesturePauseState();
        mouseTrailForm?.HideTrail();
        HideToTray();
    }

    private void MinimizeToTaskbar()
    {
        SaveWindowState();
        hotkeyRecorder.Stop();
        gestureService?.StopRecording();
        isEditorPaused = false;
        ApplyGesturePauseState();
        mouseTrailForm?.HideTrail();
        if (!ShowInTaskbar)
        {
            ShowInTaskbar = true;
        }

        MinimizeWindow();
    }

    private void ShowUpdateNotification(UpdateReleaseInfo release)
    {
        var currentVersion = UpdateService.GetCurrentDisplayVersion();
        var title = $"{AppIdentity.DisplayName} 发现新版本 {release.TagName}";
        var text = $"当前版本 {currentVersion}，点击打开更新页面查看说明并更新。";
        trayMenuController.ShowUpdateNotification(title, text, OnUpdateNotificationClicked);
    }

    private void OnUpdateNotificationClicked()
    {
        if (isClosing || IsDisposed)
        {
            return;
        }

        // 先登记跳转意图，再由 RestoreFromTray 走原有恢复流程：WebView 可能已被释放重建，
        // 恢复过程中页面加载完成后会通过 PostPendingPrompt 带着 openAbout 发出更新提示。
        updateCoordinator.PrepareNotificationNavigation();
        RestoreFromTray();
    }

    private async void RestoreFromTray()
    {
        if (isClosing || IsDisposed || isRestoringConfiguration)
        {
            return;
        }

        // From here on the window is intentionally visible; external-show protection must not fight the
        // tray restore while the WebView2 host is being rebuilt.
        isHiddenToTray = false;
        CancelWebViewIdleRelease();

        // The window is already on screen (possibly minimized to the taskbar or restored from it) and still
        // owns a live WebView: activate it in place without touching window styles.
        if (Visible && webViewHost.IsReady)
        {
            webViewHost.Resume();
            BeginInvokeSafe(() =>
            {
                BringWindowToFront();
                updateCoordinator.PostPendingPrompt();
            });
            return;
        }

        isRestoringConfiguration = true;
        BootSplashForm? splash = null;
        try
        {
            // A suspended host keeps the whole UI in memory, so wake it before the window becomes visible;
            // otherwise the first frames would paint the frozen page and then jump.
            webViewHost.Resume();
            windowAppearance.Apply(loadedConfig?.Config.UiSettings.Appearance ?? new AppearanceUiSettings());

            // Restore the taskbar button while the window is still hidden. The WinForms setter recreates the
            // window handle, which must never happen while a retained WebView2 controller is parented to it,
            // so this only runs when the host was actually released.
            if (!ShowInTaskbar && !webViewHost.IsReady)
            {
                ShowInTaskbar = true;
            }

            // The window stays hidden while the WebView2 host is rebuilt: the startup animation is the only
            // thing on screen, and the window is revealed (plain, non-layered) once the page has painted.
            // The old Opacity fade made the window layered (WS_EX_LAYERED); hosting WebView2 in a layered
            // window is unsupported and, especially after a display-scale change, forced DWM to recompose the
            // whole desktop (flicker, ghost windows, stale overlay).
            splash = await EnsureWebViewAsync();
            if (!CanUseUi())
            {
                return;
            }

            RevealConfigurationWindow();
        }
        finally
        {
            isRestoringConfiguration = false;
        }

        // The animation finishes on top of the now visible window; flush the deferred update prompt only
        // after it has faded out so the prompt is not covered by the animation.
        await FinishBootSplashAsync(splash);
        if (!CanUseUi() || isHiddenToTray || !Visible)
        {
            return;
        }

        // Run after the tray menu or single-instance callback has returned so it cannot reclaim focus, and
        // flush the cached update prompt only once the window is actually restored: while it is still
        // minimized the coordinator defers the prompt, so flushing before this would drop it.
        BeginInvokeSafe(() =>
        {
            BringWindowToFront();
            updateCoordinator.PostPendingPrompt();
        });
    }

    private void HideStartupWindow()
    {
        isHiddenToTray = true;
        ShowInTaskbar = false;
        Hide();
    }

    private void ExitFromTray()
    {
        isExiting = true;
        Close();
    }

    public void ShowExistingInstance()
    {
        if (Visible && WindowState != FormWindowState.Minimized && !isHiddenToTray)
        {
            BringWindowToFront(attachToForegroundInputFirst: true);
            return;
        }

        RestoreFromTray();
    }

    private void SetUserPaused(bool paused)
    {
        if (isUserPaused != paused)
        {
            isUserPaused = paused;
            trayMenuController.SetPaused(paused);
            ApplyGesturePauseState();
        }

        PostStatus(isUserPaused ? "paused" : "running");
    }

    /// <summary>
    /// Closes the app from the UI thread: tray exit, elevation hand-off, update restart and the
    /// external <c>--exit</c> request all end up here.
    /// </summary>
    public void RequestClose()
    {
        isExiting = true;
        BeginInvokeSafe(Close);
    }

    private void ApplyGesturePauseState()
    {
        var paused = isUserPaused || isEditorPaused;
        gestureService?.SetPaused(paused);
        edgeActionService?.SetPaused(paused);
        if (paused)
        {
            mouseTrailForm?.HideTrail();
        }
    }

    private string GetCloseButtonBehavior()
    {
        return loadedConfig?.Config.UiSettings.AppBehavior.CloseButtonBehavior is
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTray or
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTaskbar or
            GestureConfigContract.CloseButtonBehaviors.Exit
            ? loadedConfig.Config.UiSettings.AppBehavior.CloseButtonBehavior
            : GestureConfigContract.CloseButtonBehaviors.MinimizeToTray;
    }
}
