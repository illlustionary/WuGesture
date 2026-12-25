using System.ComponentModel;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

public sealed partial class MainForm : Form
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>界面迟迟不上报就绪时别让启动动画一直挂着。</summary>
    private static readonly TimeSpan WebUiReadyTimeout = TimeSpan.FromSeconds(8);

    /// <summary>
    /// 主窗口在动画下面显示出来后，给 WebView2 一点时间画出第一帧再开始淡出，
    /// 否则动画消失的瞬间可能露出还没画好的内容区。
    /// </summary>
    private static readonly TimeSpan BootSplashRevealSettleDelay = TimeSpan.FromMilliseconds(220);
    private readonly KeyboardShortcutRecorder hotkeyRecorder = new();
    private readonly WindowStateStore windowStateStore = new();
    private readonly bool startHiddenToTray;
    private readonly bool isUpdateRestart;
    private readonly bool isScheduledLaunch;
    private readonly bool isRestartRelaunch;
    private readonly bool waitForWebUiBeforeReveal;
    private readonly WebViewHost webViewHost;
    private readonly WindowAppearance windowAppearance;
    private readonly TrayMenuController trayMenuController;
    private readonly ElevationLauncher elevationLauncher;
    private readonly WebMessageRouter webMessageRouter;
    private readonly ConfigurationCoordinator configurationCoordinator;
    private readonly ExtensionStore extensionStore;
    private readonly ExtensionCoordinator extensionCoordinator;
    private readonly ApplicationPickerCoordinator applicationPickerCoordinator;
    private readonly UpdateCoordinator updateCoordinator;
    private ConfiguredScopeContextProvider? scopeContextProvider;
    private LoadedGestureConfig? loadedConfig;
    private GestureService? gestureService;
    private GestureFeedbackCoordinator? gestureFeedbackCoordinator;
    private EdgeActionService? edgeActionService;
    private ExtensionManager? extensionManager;
    private MouseTrailForm? mouseTrailForm;
    private bool startupMaximizedPending;
    private bool isClosing;
    private bool isExiting;
    private bool isRestoringConfiguration;
    private bool hideConfigWindowOnLaunch;
    private bool isHiddenToTray;
    private bool isUserPaused;
    private bool isEditorPaused;
    private bool startupShowAllowed;
    private bool hasRevealedConfigurationWindow;
    private bool initializationStarted;
    private bool? appliedLaunchAtStartup;
    private bool hasWebUiLoaded;
    private bool hasPostedUpdateCompleted;
    private bool lastPostedWindowMaximized;
    private string? configWarning;
    private int overlayRecoveryScheduled;
    private int brightnessDiagnosticRunning;
    private System.Windows.Forms.Timer? webViewIdleReleaseTimer;
    private BootSplashForm? bootSplashForm;

    /// <summary>
    /// 页面在配置和初始路由都就绪、并且真的画出一帧之后会发来 <c>ui-ready</c>。
    /// 启动动画要等这个信号才收起，否则会先露出还没画好的界面。
    /// </summary>
    private TaskCompletionSource? webUiReadyCompletion;

    public MainForm(
        bool startHiddenToTray = false,
        bool isUpdateRestart = false,
        bool isScheduledLaunch = false,
        bool isRestartRelaunch = false)
    {
        this.startHiddenToTray = startHiddenToTray;
        this.isUpdateRestart = isUpdateRestart;
        this.isScheduledLaunch = isScheduledLaunch;
        this.isRestartRelaunch = isRestartRelaunch;
        titleBar = new TitleBarController(this);
        ConfigureTitleBarPainting();
        var contentHost = CreateContentHost();
        ApplyTitleBarMetrics();
        webViewHost = new WebViewHost(this, contentHost, CanUseUi, HandleWebMessage);
        windowAppearance = new WindowAppearance(this, webViewHost, () => trayMenuController);
        configurationCoordinator = new ConfigurationCoordinator(
            () => loadedConfig,
            config =>
            {
                loadedConfig = config;
                ApplyLoadedConfig();
            },
            PostRules,
            PostConfigResult,
            PostWebDavResult,
            () => this,
            BeginInvokeSafe);
        extensionStore = new ExtensionStore(AppPaths.ExtensionsDirectory, AppIdentity.GetVersion());
        extensionCoordinator = new ExtensionCoordinator(
            () => loadedConfig,
            TryPostWebMessage,
            PostConfigResult,
            configurationCoordinator.SaveCurrent,
            OpenDirectoryInExplorer,
            BeginInvokeSafe,
            extensionStore: extensionStore);
        applicationPickerCoordinator = new ApplicationPickerCoordinator(
            () => loadedConfig,
            TryPostWebMessage,
            (success, message, operation) => PostConfigResult(success, message, operation),
            () => this);
        updateCoordinator = new UpdateCoordinator(
            () => loadedConfig?.Config.UiSettings.Update,
            TryPostWebMessage,
            action => BeginInvokeSafe(action),
            () => webViewHost.IsReady && hasWebUiLoaded,
            () => Visible && WindowState != FormWindowState.Minimized,
            RequestClose,
            ShowUpdateNotification);
        webMessageRouter = new WebMessageRouter(
            CreateWebMessageHandlers(),
            HandleStatusRequest,
            exception => PostConfigResult(false, $"处理配置请求失败：{exception.Message}"));
        loadedConfig = configurationCoordinator.Load();
        configWarning = loadedConfig.Warning;
        AppLogger.Information("MainForm", "config-loaded", "Loaded the local gesture configuration.");
        // The first launch after an update always opens the settings window on the About page so the user can
        // see that the new version is installed, regardless of the auto-start and window settings.
        hideConfigWindowOnLaunch = StartupWindowPolicy.ShouldHideConfigWindowOnLaunch(
            isUpdateRestart || isRestartRelaunch,
            startHiddenToTray,
            loadedConfig.Config.UiSettings.AppBehavior.ShowConfigWindowOnLaunch);
        waitForWebUiBeforeReveal = StartupWindowPolicy.ShouldWaitForWebUiBeforeReveal(hideConfigWindowOnLaunch);
        elevationLauncher = new ElevationLauncher(startHiddenToTray, hideConfigWindowOnLaunch, isUpdateRestart, isScheduledLaunch, RequestClose);
        Text = AppIdentity.DisplayName;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        FormBorderStyle = FormBorderStyle.Sizable;
        windowAppearance.Apply(loadedConfig.Config.UiSettings.Appearance);
        StartPosition = FormStartPosition.Manual;
        var initialDpi = GetInitialDpi();
        ApplyMinimumWindowSize(initialDpi);
        ApplyInitialWindowState(initialDpi);
        if (hideConfigWindowOnLaunch)
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
        }

        trayMenuController = new TrayMenuController(
            RestoreFromTray,
            SetUserPaused,
            ExitFromTray,
            loadedConfig.Config.UiSettings.Appearance);

        Load += OnLoad;
        Resize += OnResize;
        FormClosing += OnFormClosing;
        FormClosed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            trayMenuController.Dispose();
            CancelWebViewIdleRelease();
            DisposeTitleBarFonts();
            DisposeWebView();
            // Flush the background config writer before the process can exit, otherwise the last edit that
            // was still queued when the window closed would be lost.
            configurationCoordinator.Dispose();
            updateCoordinator.Dispose();
            extensionStore.Dispose();
            LevelOsdOverlay.Reset();
            gestureFeedbackCoordinator?.Dispose();
            DisposeMouseTrailForm();
        };
        SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    private void OnLoad(object? sender, EventArgs e)
    {
        StartInitialization();
    }

    private void StartInitialization()
    {
        if (initializationStarted)
        {
            return;
        }

        initializationStarted = true;
        _ = RunInitializationAsync();
    }

    private async Task RunInitializationAsync()
    {
        try
        {
            await InitializeServicesAsync();
        }
        catch (Exception exception)
        {
            // Fire-and-forget: an unhandled exception here would terminate the process with no UI at all.
            AppLogger.Error(
                "MainForm",
                "initialization-failed",
                "The application could not finish starting its services.",
                exception);
            HandleInitializationFailure(exception);
        }
    }

    private async Task InitializeServicesAsync()
    {
        AppLogger.Information("MainForm", "initializing", $"Initializing services. Hidden startup: {hideConfigWindowOnLaunch}.");
        var config = loadedConfig ??= configurationCoordinator.Load();
        if (hideConfigWindowOnLaunch)
        {
            HideStartupWindow();
        }

        LevelOsdOverlay.Configure(
            SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext(),
            ShowLevelOsd,
            ShowBrightnessUnsupportedHint);
        ApplyAppBehaviorSettings(config.Config.UiSettings.AppBehavior);
        if (elevationLauncher.TryRelaunch(config.Config.UiSettings.AppBehavior))
        {
            return;
        }

        ShowConfigWarningIfNeeded();

        // 扩展必须在配置加载完成之后、手势/边缘服务启动之前初始化，动作执行器通过静态 ExtensionRuntime 访问。
        InitializeExtensions(config.Config.UiSettings.Extensions);
        scopeContextProvider = new ConfiguredScopeContextProvider(config.Config.Applications);
        gestureService = new GestureService(new GestureMatcher(config.Rules), scopeContextProvider);
        gestureService.UpdateExcludedApplications(config.Config.UiSettings.AppBehavior.ExcludedApplications);
        gestureService.UpdateFullscreenBehavior(config.Config.UiSettings.AppBehavior.DisableGesturesInFullscreen);
        gestureService.UpdateDesktopBehavior(config.Config.UiSettings.AppBehavior.DisableGesturesOnDesktop);
        gestureService.UpdateTargetWindowMode(config.Config.UiSettings.AppBehavior.TargetWindowMode);
        gestureService.UpdateEdgeClickActions(config.Config.EdgeActions);
        gestureService.UpdateEdgeFullscreenBehavior(config.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        edgeActionService = new EdgeActionService(config.Config.EdgeActions);
        edgeActionService.UpdateExcludedApplications(config.Config.UiSettings.AppBehavior.ExcludedApplications);
        edgeActionService.UpdateFullscreenBehavior(config.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        ApplyUiSettings(config.Config.UiSettings);

        if (!hideConfigWindowOnLaunch)
        {
            // 普通启动/更新重启时窗口在页面就绪前一直保持隐藏（见 SetVisibleCore），屏幕上只显示启动动画；
            // 等页面画好后再与托盘恢复走同一条路径显示窗口，这样不会先闪一下空白的主题色窗口。
            var splash = webViewHost.IsReady ? null : ShowBootSplash();
            var pendingSplash = await EnsureWebViewAsync(splash);
            if (!CanUseUi())
            {
                return;
            }

            RevealConfigurationWindow();
            FinishBootSplashInBackground(pendingSplash);
        }

        if (!CanUseUi())
        {
            return;
        }

        if (IsFeatureEnabled(config.Config.UiSettings.GestureHint.Enabled) ||
            IsFeatureEnabled(config.Config.UiSettings.MouseTrail.Enabled) ||
            IsFeatureEnabled(config.Config.UiSettings.LevelOsd.Enabled))
        {
            EnsureMouseTrailForm().Preload();
        }

        gestureFeedbackCoordinator = new GestureFeedbackCoordinator(
            this,
            gestureService,
            edgeActionService,
            () => loadedConfig?.Config.UiSettings,
            EnsureMouseTrailForm,
            () => mouseTrailForm,
            TryPostWebMessage,
            CanUseUi);
        edgeActionService.EdgeActionFailed += OnEdgeActionFailed;
        gestureService.EdgeActionFailed += OnEdgeActionFailed;
        hotkeyRecorder.HotkeyRecorded += OnHotkeyRecorded;
        gestureService.Start();
        edgeActionService.Start();
        ApplyGesturePauseState();
        AppLogger.Information("MainForm", "services-started", "Gesture and edge-action services are running.");
        updateCoordinator.StartAutoCheck();
    }

    private void HandleInitializationFailure(Exception exception)
    {
        foreach (var stop in new Action[]
                 {
                     () => gestureService?.Stop(),
                     () => edgeActionService?.Stop()
                 })
        {
            try
            {
                stop();
            }
            catch (Exception cleanupException)
            {
                AppLogger.Warning(
                    "MainForm",
                    "initialization-cleanup-failed",
                    "Stopping a partially started service failed.",
                    cleanupException);
            }
        }

        DisposeExtensions();
        if (!CanUseUi())
        {
            return;
        }

        // Background startup has no window to own a dialog; the tray icon stays available and the log has the details.
        if (hideConfigWindowOnLaunch)
        {
            return;
        }

        MessageBox.Show(
            this,
            $"WuGesture 启动服务失败：{exception.Message}\n\n请查看日志，或重启 WuGesture 后重试。",
            AppIdentity.DisplayName,
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private void ShowConfigWarningIfNeeded()
    {
        if (string.IsNullOrWhiteSpace(configWarning))
        {
            return;
        }

        var warning = configWarning;
        configWarning = null;
        AppLogger.Warning("MainForm", "config-warning", warning);
        if (hideConfigWindowOnLaunch)
        {
            // Background startup must not stop on a modal dialog; the warning stays in the log.
            return;
        }

        MessageBox.Show(warning, AppIdentity.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (CloseRequestPolicy.IsCloseRequest(e.CloseReason) && HandleConfiguredUserClose())
        {
            e.Cancel = true;
            return;
        }

        isClosing = true;
        AppLogger.Information("MainForm", "closing", $"Closing with reason: {e.CloseReason}.");
        SaveWindowState();
        hotkeyRecorder.Stop();
        gestureFeedbackCoordinator?.Dispose();
        DisposeGestureServices();
        hotkeyRecorder.Dispose();
        DisposeMouseTrailForm();
        DisposeWebView();
    }

    /// <summary>
    /// Stops the gesture hooks and edge-action poller in parallel with a shared budget. Disposing them one by
    /// one on the UI thread could block the close for around ten seconds in the worst case (each join has its
    /// own timeout); the remaining background threads are not user visible and end with the process.
    /// </summary>
    private void DisposeGestureServices()
    {
        var tasks = new[]
        {
            Task.Run(() =>
            {
                try
                {
                    gestureService?.Dispose();
                }
                catch (Exception exception)
                {
                    AppLogger.Warning("MainForm", "gesture-dispose-failed", "Disposing the gesture service failed.", exception);
                }
            }),
            Task.Run(() =>
            {
                try
                {
                    edgeActionService?.Dispose();
                }
                catch (Exception exception)
                {
                    AppLogger.Warning("MainForm", "edge-dispose-failed", "Disposing the edge action service failed.", exception);
                }
            })
        };

        try
        {
            if (!Task.WaitAll(tasks, TimeSpan.FromSeconds(3)))
            {
                AppLogger.Warning(
                    "MainForm",
                    "dispose-timeout",
                    "Gesture services did not stop within the shutdown budget; the process exits without waiting further.");
            }
        }
        catch (Exception exception)
        {
            AppLogger.Warning("MainForm", "dispose-failed", "Disposing gesture services failed.", exception);
        }

        // 先停止手势/边缘服务，再释放扩展实例（插件在 Dispose 里恢复系统状态），最后清空静态入口。
        DisposeExtensions();
    }

    private void InitializeExtensions(ExtensionsUiSettings settings)
    {
        var manager = new ExtensionManager(
            AppPaths.ExtensionsDirectory,
            AppIdentity.GetVersion(),
            settings.Disabled);
        manager.Load();
        extensionManager = manager;
        ExtensionRuntime.Manager = manager;
    }

    private void DisposeExtensions()
    {
        var manager = ExtensionRuntime.Manager ?? extensionManager;
        ExtensionRuntime.Manager = null;
        extensionManager = null;
        if (manager is null)
        {
            return;
        }

        try
        {
            manager.Dispose();
        }
        catch (Exception exception)
        {
            AppLogger.Warning("MainForm", "extension-dispose-failed", "Disposing the extension manager failed.", exception);
        }
    }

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

    private void ApplyAppBehaviorSettings(AppBehaviorUiSettings settings)
    {
        // Autosave runs on every edit, but rewriting the Run key on each one is a pointless registry write
        // (and triggers shell change notifications). Only touch it when the setting actually changed.
        if (appliedLaunchAtStartup == settings.LaunchAtStartup)
        {
            return;
        }

        if (ApplyStartupRegistration(settings.LaunchAtStartup))
        {
            appliedLaunchAtStartup = settings.LaunchAtStartup;
        }
    }

    private static bool ApplyStartupRegistration(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true) ??
                Registry.CurrentUser.CreateSubKey(StartupRegistryPath, writable: true);
            if (key is null)
            {
                return false;
            }

            if (enabled)
            {
                key.SetValue(AppIdentity.StartupRegistryValueName, $"\"{AppIdentity.GetLaunchExecutablePath()}\" {AppIdentity.StartupLaunchArgument}");
            }
            else
            {
                key.DeleteValue(AppIdentity.StartupRegistryValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 确保 WebView2 就绪。需要重建时窗口保持隐藏，屏幕上只有启动动画；返回值是还在播放的动画窗口，
    /// 调用方显示主窗口之后用它收尾。挂起的宿主恢复是毫秒级的，直接返回 <c>null</c>。
    /// </summary>
    private async Task<BootSplashForm?> EnsureWebViewAsync(BootSplashForm? splash = null)
    {
        if (webViewHost.IsReady)
        {
            await webViewHost.EnsureAsync();
            return null;
        }

        // 重建 WebView2 的这段时间窗口里什么都没有：窗口先不显示，用启动动画代替。
        splash ??= ShowBootSplash();
        var readyCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        webUiReadyCompletion = readyCompletion;
        try
        {
            await webViewHost.EnsureAsync();
            if (webViewHost.IsReady && CanUseUi())
            {
                await WaitForWebUiReadyAsync(readyCompletion);
            }
        }
        finally
        {
            if (ReferenceEquals(webUiReadyCompletion, readyCompletion))
            {
                webUiReadyCompletion = null;
            }
        }

        return splash;
    }

    /// <summary>把主窗口显示出来（动画窗口此时仍盖在上面），任务是恢复最小化的窗口并激活到前台。</summary>
    private void RevealConfigurationWindow()
    {
        if (!CanUseUi())
        {
            return;
        }

        // 只有真正显示过配置窗口的实例才允许在退出/隐藏时写回窗口状态；提权交接、启动失败等
        // 从未显示过窗口的进程保持上一次真实退出保存的位置与最大化状态。
        hasRevealedConfigurationWindow = true;

        // 普通启动在页面就绪前拦截了首次 Show()，这里放行，之后托盘恢复/单实例唤醒照常显示窗口。
        startupShowAllowed = true;

        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized || NativeMethods.IsIconic(Handle))
        {
            RestoreAndActivateWindow();
        }

        // 已保存的最大化只在首次真正显示窗口时应用一次。隐藏启动时窗口仍处于最小化/隐藏状态，
        // 必须等 Show()/还原允许显示之后再设置 WindowState，否则会把窗口提前显示出来或破坏托盘隐藏。
        var alreadyMaximized = WindowState == FormWindowState.Maximized || NativeMethods.IsZoomed(Handle);
        if (StartupWindowPolicy.ShouldMaximizeOnFirstReveal(startupMaximizedPending, alreadyMaximized))
        {
            WindowState = FormWindowState.Maximized;
        }

        startupMaximizedPending = false;

        // Show()/还原只是让窗口可见，DWM 可能在第一次 WM_PAINT 之前就合成一帧还没画好的表面，
        // 标题栏会先白闪一下。这里在窗口真正可见后立刻同步画一次，让第一帧就是主题色。
        InvalidateTitleBar();
        Update();
        BringWindowToFront();
    }

    /// <summary>启动动画播完入场后淡出；调用方在显示窗口之后再等它，界面就已经画在动画下面了。</summary>
    private static async Task FinishBootSplashAsync(BootSplashForm? splash)
    {
        if (splash is null || splash.IsDisposed)
        {
            return;
        }

        await splash.IntroCompleted;
        if (splash.IsDisposed)
        {
            return;
        }

        // 窗口刚显示时内容区可能还要一帧才画出来，留一点余量再淡出。
        await Task.Delay(BootSplashRevealSettleDelay);
        if (splash.IsDisposed)
        {
            return;
        }

        splash.BeginDismiss();
        await splash.ClosedCompleted;
    }

    /// <summary>不关心动画何时收尾的路径（冷启动）用这个，避免阻塞后面启动手势服务。</summary>
    private void FinishBootSplashInBackground(BootSplashForm? splash)
    {
        if (splash is null)
        {
            return;
        }

        _ = FinishBootSplashAsync(splash).ContinueWith(
            task =>
            {
                if (task.Exception is { } exception)
                {
                    AppLogger.Warning(
                        "MainForm",
                        "boot-splash-dismiss-failed",
                        "Unable to finish the startup animation.",
                        exception.GetBaseException());
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    /// <summary>等页面自己上报 <c>ui-ready</c>，超时后无论结果如何都让启动动画正常收尾。</summary>
    private static async Task WaitForWebUiReadyAsync(TaskCompletionSource completion)
    {
        var startedAt = Environment.TickCount64;
        try
        {
            // WaitAsync 会在等待方完成时取消内部计时器，避免 WhenAny + Task.Delay 留下多余计时器。
            await completion.Task.WaitAsync(WebUiReadyTimeout);
        }
        catch (TimeoutException)
        {
            AppLogger.Warning(
                "MainForm",
                "ui-ready-timeout",
                $"The configuration UI did not report readiness within {WebUiReadyTimeout.TotalSeconds:0} s; finishing the startup animation anyway.");
            return;
        }
        catch (OperationCanceledException)
        {
            AppLogger.Warning(
                "MainForm",
                "ui-ready-canceled",
                "The wait for the configuration UI readiness was canceled; finishing the startup animation anyway.");
            return;
        }

        var elapsed = Environment.TickCount64 - startedAt;
        AppLogger.Information(
            "MainForm",
            "ui-ready",
            $"The configuration UI reported that it is ready after {elapsed} ms.");
    }

    private BootSplashForm? ShowBootSplash()
    {
        if (bootSplashForm is { IsDisposed: false } || isClosing || !CanUseUi())
        {
            return bootSplashForm is { IsDisposed: false } ? bootSplashForm : null;
        }

        try
        {
            var splash = new BootSplashForm(this);
            try
            {
                // 不挂 Owner：动画期间主窗口是隐藏的，挂上去会跟着一起看不见。
                splash.Show();
            }
            catch
            {
                splash.Dispose();
                throw;
            }

            splash.FormClosed += (_, _) =>
            {
                if (ReferenceEquals(bootSplashForm, splash))
                {
                    bootSplashForm = null;
                }
            };
            bootSplashForm = splash;
            AppLogger.Information(
                "MainForm",
                "boot-splash-shown",
                "Showing the startup animation while the WebView2 configuration host is rebuilt.");
            return splash;
        }
        catch (Exception exception)
        {
            bootSplashForm = null;
            AppLogger.Warning("MainForm", "boot-splash-failed", "Unable to show the startup animation.", exception);
            return null;
        }
    }

    private void CloseBootSplashImmediately()
    {
        var splash = bootSplashForm;
        bootSplashForm = null;
        splash?.CloseImmediately();
    }

    private void DisposeWebView()
    {
        hasWebUiLoaded = false;
        webUiReadyCompletion?.TrySetCanceled();
        CloseBootSplashImmediately();
        webViewHost.Dispose();
    }

    private void TryPostWebMessage(string payload)
    {
        if (isClosing)
        {
            return;
        }

        webViewHost.TryPostJson(payload);
    }

    private void OnEdgeActionFailed(object? sender, EdgeActionFailedEventArgs e)
    {
        AppLogger.Error("MainForm", "edge-action-failed", $"Edge action failed: {e.ActionName}.", e.Exception);
        if (!CanUseUi())
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvokeSafe(() => OnEdgeActionFailed(sender, e));
            return;
        }

        var payload = WebViewOutboundPayloadFactory.EdgeActionFailed(e.ActionName, e.Exception.Message);

        TryPostWebMessage(payload);
    }

    private void OnHotkeyRecorded(object? sender, HotkeyRecordedEventArgs e)
    {
        if (!CanUseUi())
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvokeSafe(() => OnHotkeyRecorded(sender, e));
            return;
        }

        var payload = WebViewOutboundPayloadFactory.HotkeyRecorded(e.RequestId, e.Keys);

        TryPostWebMessage(payload);
    }

    private void PostStatus(string status)
    {
        var windowMaximized = WindowState == FormWindowState.Maximized;
        lastPostedWindowMaximized = windowMaximized;
        var payload = WebViewOutboundPayloadFactory.Status(
            status,
            AppPaths.IsPortable,
            AppPaths.ConfigDataDirectory,
            windowMaximized);

        TryPostWebMessage(payload);
    }

    private void PostRules()
    {
        if (loadedConfig is null)
        {
            return;
        }

        TryPostWebMessage(WebViewRulesPayloadFactory.Create(loadedConfig));
    }

    private void HandleWebMessage(string json)
    {
        if (!CanUseUi())
        {
            return;
        }

        webMessageRouter.Route(json);
    }

    private void HandleUiReady(string json)
    {
        if (webUiReadyCompletion is null)
        {
            // 用户手动刷新页面时也会收到，没有等待方就直接忽略。
            return;
        }

        webUiReadyCompletion.TrySetResult();
    }

    private void HandleStatusRequest(string? messageType)
    {
        if (!string.Equals(messageType, WebViewMessageTypes.GetStatus, StringComparison.Ordinal))
        {
            AppLogger.Warning(
                "MainForm",
                "unknown-message",
                $"Ignoring an unknown string WebView message: {messageType ?? "null"}.");
            return;
        }

        PostStatus(isUserPaused ? "paused" : "running");
        PostRules();
        extensionCoordinator.PostExtensions();
        hasWebUiLoaded = true;
        PostUpdateCompleted();
        updateCoordinator.PostPendingPrompt();
    }

    private void PostUpdateCompleted()
    {
        if (!isUpdateRestart || hasPostedUpdateCompleted)
        {
            return;
        }

        hasPostedUpdateCompleted = true;
        var version = AppIdentity.GetDisplayVersion();
        AppLogger.Information(
            "MainForm",
            "update-completed",
            $"Showing the About page after the update restart (current version: {version}).");
        TryPostWebMessage(WebViewOutboundPayloadFactory.UpdateCompleted(version));
    }

    private Dictionary<string, Action<string>> CreateWebMessageHandlers()
    {
        return new Dictionary<string, Action<string>>(StringComparer.Ordinal)
        {
            [WebViewMessageTypes.SelectApplication] = applicationPickerCoordinator.Select,
            [WebViewMessageTypes.PickApplicationWindow] = applicationPickerCoordinator.PickWindow,
            [WebViewMessageTypes.OpenApplicationFolder] = applicationPickerCoordinator.OpenFolder,
            [WebViewMessageTypes.OpenDataFolder] = _ => OpenDirectoryInExplorer(AppPaths.ConfigDataDirectory, "data-directory"),
            [WebViewMessageTypes.SetPortableMode] = SetPortableMode,
            [WebViewMessageTypes.StartGestureRecording] = StartGestureRecording,
            [WebViewMessageTypes.StopGestureRecording] = _ => StopGestureRecording(),
            [WebViewMessageTypes.SetGesturePaused] = SetGesturePaused,
            [WebViewMessageTypes.SetUserPaused] = SetUserPaused,
            [WebViewMessageTypes.StartHotkeyRecording] = StartHotkeyRecording,
            [WebViewMessageTypes.StopHotkeyRecording] = _ => hotkeyRecorder.Stop(),
            [WebViewMessageTypes.SaveRules] = configurationCoordinator.Save,
            [WebViewMessageTypes.WebDavTest] = configurationCoordinator.TestWebDavConnection,
            [WebViewMessageTypes.WebDavSave] = configurationCoordinator.SaveToWebDav,
            [WebViewMessageTypes.WebDavRestore] = configurationCoordinator.RestoreFromWebDav,
            [WebViewMessageTypes.ExportConfig] = configurationCoordinator.Export,
            [WebViewMessageTypes.ImportConfig] = _ => configurationCoordinator.Import(),
            [WebViewMessageTypes.ReloadRules] = _ => configurationCoordinator.Reload(),
            [WebViewMessageTypes.ResetRules] = _ => configurationCoordinator.Reset(),
            [WebViewMessageTypes.PreviewLevelOsd] = PreviewLevelOsd,
            [WebViewMessageTypes.PreviewGestureHint] = _ => PreviewGestureHint(),
            [WebViewMessageTypes.DiagnoseBrightness] = _ => DiagnoseBrightness(),
            [WebViewMessageTypes.StartOverlayPositioning] = StartOverlayPositioning,
            [WebViewMessageTypes.StopOverlayPositioning] = _ => StopOverlayPositioning(),
            [WebViewMessageTypes.UiReady] = HandleUiReady,
            [WebViewMessageTypes.CheckUpdate] = _ => updateCoordinator.CheckForUpdate(manual: true),
            [WebViewMessageTypes.StartUpdate] = _ => updateCoordinator.StartUpdate(),
            [WebViewMessageTypes.CancelUpdate] = _ => updateCoordinator.Cancel(),
            [WebViewMessageTypes.OpenUpdatePage] = _ => updateCoordinator.OpenReleasePage(),
            [WebViewMessageTypes.GetExtensions] = _ => extensionCoordinator.GetExtensions(),
            [WebViewMessageTypes.SetExtensionEnabled] = extensionCoordinator.SetExtensionEnabled,
            [WebViewMessageTypes.ReloadExtensions] = _ => extensionCoordinator.ReloadExtensions(),
            [WebViewMessageTypes.OpenExtensionsFolder] = extensionCoordinator.OpenExtensionsFolder,
            [WebViewMessageTypes.InvokeExtensionAction] = extensionCoordinator.InvokeExtensionAction,
            [WebViewMessageTypes.GetExtensionCatalog] = _ => extensionCoordinator.GetExtensionCatalog(),
            [WebViewMessageTypes.InstallExtension] = extensionCoordinator.InstallExtension,
            [WebViewMessageTypes.UninstallExtension] = extensionCoordinator.UninstallExtension,
            [WebViewMessageTypes.UpdateExtension] = extensionCoordinator.UpdateExtension
        };
    }

    private void SetPortableMode(string json)
    {
        var restartStarted = false;
        try
        {
            var message = JsonSerializer.Deserialize<SetPortableModeWebMessage>(json, WebMessageJson.Options);
            var enable = message?.Enabled ?? false;
            if (AppPaths.IsPortable == enable)
            {
                PostConfigResult(
                    true,
                    enable ? "当前已在便携模式。" : "当前已在使用默认数据目录。",
                    "portable-switch");
                return;
            }

            if (!PortableMode.TryRequestSwitch(enable, out var error))
            {
                PostConfigResult(false, error, "portable-switch");
                return;
            }

            if (!ApplicationRestart.TryStart(out var restartError))
            {
                PortableMode.CancelPendingSwitch();
                PostConfigResult(false, restartError, "portable-switch");
                return;
            }

            restartStarted = true;
            AppLogger.Information(
                "MainForm",
                "portable-switch-restart",
                $"Restarting to {(enable ? "enable" : "disable")} portable mode.");
            PostConfigResult(
                true,
                enable ? "即将重启并切换到便携模式。" : "即将重启并退出便携模式。",
                "portable-switch");
            RequestClose();
        }
        catch (Exception exception)
        {
            if (!restartStarted)
            {
                PortableMode.CancelPendingSwitch();
            }

            AppLogger.Error(
                "MainForm",
                "portable-switch-failed",
                "Unable to request the portable mode switch.",
                exception);
            PostConfigResult(false, $"切换便携模式失败：{exception.Message}", "portable-switch");
        }
    }

    private void OpenDirectoryInExplorer(string directory, string label)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            using var explorer = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = true,
                Arguments = $"\"{directory}\""
            });
            AppLogger.Information("MainForm", "directory-opened", $"Opened the {label} in Explorer: {directory}");
        }
        catch (Exception exception)
        {
            AppLogger.Warning("MainForm", "open-directory-failed", $"Unable to open the {label} in Explorer.", exception);
            PostConfigResult(false, $"无法打开目录：{exception.Message}", "open-folder");
        }
    }

    private void PreviewGestureHint()
    {
        try
        {
            if (!CanUseUi())
            {
                return;
            }

            // 用当前已保存/生效配置在鼠标所在位置弹出一条真实手势提示（示例动作名 + 方向箭头）。
            var form = EnsureMouseTrailForm();
            form.Preload();
            form.ShowGestureHint("示例手势", Cursor.Position, autoHide: true, "↗");
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void PreviewLevelOsd(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<PreviewLevelOsdWebMessage>(json, WebMessageJson.Options);
            if (string.Equals(message?.Kind, "brightness", StringComparison.OrdinalIgnoreCase))
            {
                LevelOsdOverlay.ShowBrightnessPreview(62);
            }
            else
            {
                LevelOsdOverlay.ShowVolumePreview(72);
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void DiagnoseBrightness()
    {
        // 同一时间只跑一次诊断；前端在等待结果期间也会禁用按钮，这里再兜底防止并发点击。
        if (Interlocked.Exchange(ref brightnessDiagnosticRunning, 1) != 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            string payload;
            try
            {
                var displays = BrightnessController.DiagnoseAll();
                payload = WebViewOutboundPayloadFactory.BrightnessDiagnostic(displays);
                AppLogger.Information(
                    "MainForm",
                    "brightness-diagnostic-completed",
                    $"Diagnosed {displays.Count} monitor(s) for brightness support.");
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "MainForm",
                    "brightness-diagnostic-failed",
                    $"Brightness diagnostics failed: {exception.Message}",
                    exception);
                payload = WebViewOutboundPayloadFactory.BrightnessDiagnosticFailed($"亮度检测失败：{exception.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref brightnessDiagnosticRunning, 0);
            }

            // 探测在后台线程完成，回发 WebView 消息统一切回 UI 线程。
            BeginInvokeSafe(() => TryPostWebMessage(payload));
        });
    }

    private void StartOverlayPositioning(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartOverlayPositioningWebMessage>(json, WebMessageJson.Options);
            if (!OverlayPositioningTargets.TryParse(message?.Target, out var target))
            {
                PostConfigResult(false, "无法识别要定位的浮层。");
                return;
            }

            if (loadedConfig is null || !CanUseUi())
            {
                return;
            }

            var (offsetX, offsetY) = OverlayPositioningTargets.GetOffsets(loadedConfig.Config.UiSettings, target);
            var form = EnsureMouseTrailForm();
            if (!form.BeginOverlayPositioning(target, offsetX, offsetY, out var error))
            {
                PostConfigResult(false, $"无法开始浮层定位：{error}");
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StopOverlayPositioning()
    {
        mouseTrailForm?.CompleteOverlayPositioning();
    }

    private void OnOverlayPositioningChanged(object? sender, OverlayPositioningChangedEventArgs e)
    {
        var update = e.Update;
        TryPostWebMessage(WebViewOutboundPayloadFactory.OverlayPositioning(
            OverlayPositioningTargets.ToWire(update.Target),
            OverlayPositioningPhases.ToWire(update.Phase),
            update.OffsetX,
            update.OffsetY));

        if (update.Phase != OverlayPositioningPhase.Ended || loadedConfig is null)
        {
            return;
        }

        var uiSettings = loadedConfig.Config.UiSettings;
        var (currentX, currentY) = OverlayPositioningTargets.GetOffsets(uiSettings, update.Target);
        if (currentX == update.OffsetX && currentY == update.OffsetY)
        {
            return;
        }

        OverlayPositioningTargets.SetOffsets(uiSettings, update.Target, update.OffsetX, update.OffsetY);
        configurationCoordinator.SaveCurrent();
    }

    private void StartHotkeyRecording(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartHotkeyRecordingWebMessage>(json, WebMessageJson.Options);
            hotkeyRecorder.Start(message?.RequestId ?? "");
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void SetGesturePaused(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<SetGesturePausedWebMessage>(json, WebMessageJson.Options);
            isEditorPaused = message?.Paused ?? false;
            ApplyGesturePauseState();
            if (message?.Paused == true)
            {
                mouseTrailForm?.HideTrail();
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void SetUserPaused(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<SetGesturePausedWebMessage>(json, WebMessageJson.Options);
            SetUserPaused(message?.Paused ?? false);
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StartGestureRecording(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartGestureRecordingWebMessage>(json, WebMessageJson.Options);
            gestureService?.StartRecording(message?.RequestId ?? "");
            mouseTrailForm?.HideTrail();
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StopGestureRecording()
    {
        gestureService?.StopRecording();
        mouseTrailForm?.HideTrail();
    }

    private void ApplyLoadedConfig()
    {
        if (loadedConfig is null)
        {
            return;
        }

        scopeContextProvider?.UpdateApplications(loadedConfig.Config.Applications);
        gestureService?.UpdateMatcher(new GestureMatcher(loadedConfig.Rules));
        gestureService?.UpdateExcludedApplications(loadedConfig.Config.UiSettings.AppBehavior.ExcludedApplications);
        gestureService?.UpdateFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableGesturesInFullscreen);
        gestureService?.UpdateDesktopBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableGesturesOnDesktop);
        gestureService?.UpdateTargetWindowMode(loadedConfig.Config.UiSettings.AppBehavior.TargetWindowMode);
        gestureService?.UpdateEdgeClickActions(loadedConfig.Config.EdgeActions);
        gestureService?.UpdateEdgeFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        edgeActionService?.UpdateActions(loadedConfig.Config.EdgeActions);
        edgeActionService?.UpdateExcludedApplications(loadedConfig.Config.UiSettings.AppBehavior.ExcludedApplications);
        edgeActionService?.UpdateFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        ApplyAppBehaviorSettings(loadedConfig.Config.UiSettings.AppBehavior);
        ApplyUiSettings(loadedConfig.Config.UiSettings);
        ApplyGesturePauseState();
    }

    private void PostConfigResult(bool success, string message, string operation = "action")
    {
        if (!success)
        {
            AppLogger.Warning("MainForm", "configuration-operation-failed", $"Configuration operation failed: {operation}.");
        }

        var payload = WebViewOutboundPayloadFactory.ConfigResult(success, message, operation);

        TryPostWebMessage(payload);
    }

    private void PostWebDavResult(string operation, bool success, string message)
    {
        var payload = WebViewOutboundPayloadFactory.WebDavResult(operation, success, message);

        TryPostWebMessage(payload);
    }

    private void BeginInvokeSafe(Action action)
    {
        if (!CanUseUi())
        {
            return;
        }

        BeginInvoke(() =>
        {
            if (CanUseUi())
            {
                action();
            }
        });
    }

    private bool CanUseUi()
    {
        return !isClosing && !IsDisposed && !Disposing && IsHandleCreated;
    }

    private MouseTrailForm EnsureMouseTrailForm()
    {
        if (mouseTrailForm is { IsDisposed: false })
        {
            return mouseTrailForm;
        }

        mouseTrailForm?.Dispose();
        mouseTrailForm = new MouseTrailForm();
        mouseTrailForm.PresentationFailed += OnMouseTrailPresentationFailed;
        mouseTrailForm.ScreenGeometryChanged += OnMouseTrailScreenGeometryChanged;
        mouseTrailForm.PositioningChanged += OnOverlayPositioningChanged;
        if (loadedConfig is not null)
        {
            mouseTrailForm.ApplySettings(loadedConfig.Config.UiSettings.MouseTrail);
            mouseTrailForm.ApplyOverlayAppearance(loadedConfig.Config.UiSettings.Appearance);
            mouseTrailForm.ApplyHintSettings(loadedConfig.Config.UiSettings.GestureHint);
            mouseTrailForm.ApplyLevelOsdSettings(loadedConfig.Config.UiSettings.LevelOsd);
        }

        return mouseTrailForm;
    }

    private void ApplyUiSettings(GestureUiSettings uiSettings)
    {
        // Autosave runs on every edit. Re-applying an unchanged theme resets the DWM caption colours and the
        // title bar repaint for no reason, so compare first.
        windowAppearance.ApplyIfChanged(uiSettings.Appearance);

        gestureService?.ApplyGestureSensitivity(uiSettings.GestureSensitivity);
        gestureService?.UpdateEdgeClickThickness(uiSettings.AppBehavior.EdgeClickThickness);
        gestureService?.UpdateEdgeClickHintEnabled(uiSettings.AppBehavior.EdgeClickHintEnabled);
        var hasEnabledOverlay = HasEnabledOverlay(uiSettings);
        if (mouseTrailForm is not null || hasEnabledOverlay)
        {
            var trailForm = EnsureMouseTrailForm();
            trailForm.ApplySettings(uiSettings.MouseTrail);
            trailForm.ApplyOverlayAppearance(uiSettings.Appearance);
            trailForm.ApplyHintSettings(uiSettings.GestureHint);
            trailForm.ApplyLevelOsdSettings(uiSettings.LevelOsd);
            if (hasEnabledOverlay)
            {
                trailForm.Preload();
            }

            if (!hasEnabledOverlay)
            {
                trailForm.HideTrail();
            }
        }

        gestureFeedbackCoordinator?.ApplyUiSettings(uiSettings);
        ApplyExtensionSettings(uiSettings.Extensions);
    }

    /// <summary>
    /// 配置保存/重载/导入后把持久化的禁用列表同步到当前扩展管理器；只处理已扫描到的扩展，
    /// 缺失插件的 id 仍保留在配置里，等插件放回后下次启动按禁用状态加载。
    /// </summary>
    private void ApplyExtensionSettings(ExtensionsUiSettings settings)
    {
        var manager = ExtensionRuntime.Manager;
        if (manager is null || settings is null)
        {
            return;
        }

        var desiredDisabled = new HashSet<string>(settings.Disabled ?? [], StringComparer.OrdinalIgnoreCase);
        var changed = false;
        foreach (var snapshot in manager.GetSnapshots())
        {
            if (desiredDisabled.Contains(snapshot.Id))
            {
                if (snapshot.Status != ExtensionStatus.Disabled)
                {
                    changed |= manager.SetEnabled(snapshot.Id, enabled: false);
                }
            }
            else if (snapshot.Status == ExtensionStatus.Disabled)
            {
                changed |= manager.SetEnabled(snapshot.Id, enabled: true);
            }
        }

        if (changed)
        {
            extensionCoordinator.PostExtensions();
        }
    }

    private void ShowLevelOsd(LevelOsdRequest request)
    {
        if (!CanUseUi())
        {
            return;
        }

        EnsureMouseTrailForm().ShowLevelOsd(request);
    }

    private void ShowBrightnessUnsupportedHint(Point anchor)
    {
        if (!CanUseUi())
        {
            return;
        }

        // 亮度调节失败不能静默：即使手势提示开关关闭，也复用现有手势提示样式在动作发生处提示一次。
        EnsureMouseTrailForm().ShowGestureHint(BrightnessChannelPolicy.UnsupportedMessage, anchor, autoHide: true);
    }

    private void DisposeMouseTrailForm()
    {
        if (mouseTrailForm is null)
        {
            return;
        }

        if (!mouseTrailForm.IsDisposed)
        {
            mouseTrailForm.PresentationFailed -= OnMouseTrailPresentationFailed;
            mouseTrailForm.ScreenGeometryChanged -= OnMouseTrailScreenGeometryChanged;
            mouseTrailForm.PositioningChanged -= OnOverlayPositioningChanged;
            mouseTrailForm.Close();
            mouseTrailForm.Dispose();
        }

        mouseTrailForm = null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        // 显示器拓扑变化后，按屏探测出的 DDC/WMI 能力缓存必须失效重探。
        BrightnessController.InvalidateCache();
        ScheduleOverlayRecovery("display-settings-changed");
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            // Right after a resume the cursor sample can be bogus: GetCursorPos fails and WinForms falls
            // back to (0, 0), which is the top-left corner, so ignore edge actions while settling.
            edgeActionService?.SuppressFor(TimeSpan.FromSeconds(2));
            gestureService?.SuppressEdgeClicksFor(TimeSpan.FromSeconds(2));
            ScheduleOverlayRecovery("power-resume");
        }
    }

    private void OnMouseTrailPresentationFailed(object? sender, EventArgs e)
    {
        ScheduleOverlayRecovery("layered-window-present-failed");
    }

    private void OnMouseTrailScreenGeometryChanged(object? sender, EventArgs e)
    {
        // The overlay covers the whole virtual screen and caches both that rectangle and a DIB sized to it.
        // On a DPI change only the monitor the overlay sits on reports WM_DPICHANGED, so recover from the
        // overlay's own notification as well as from the main window.
        ScheduleOverlayRecovery("overlay-dpi-changed");
    }

    private void ScheduleOverlayRecovery(string reason)
    {
        if (mouseTrailForm is null || !CanUseUi() ||
            Interlocked.Exchange(ref overlayRecoveryScheduled, 1) != 0)
        {
            return;
        }

        try
        {
            BeginInvoke(() =>
            {
                try
                {
                    if (!CanUseUi() || mouseTrailForm is null)
                    {
                        return;
                    }

                    AppLogger.Information("MainForm", "overlay-recreated", $"Recreating the transparent overlay. Reason: {reason}.");
                    if (mouseTrailForm.IsOverlayPositioningActive)
                    {
                        mouseTrailForm.CancelOverlayPositioning();
                    }

                    DisposeMouseTrailForm();
                    if (loadedConfig is not null && HasEnabledOverlay(loadedConfig.Config.UiSettings))
                    {
                        EnsureMouseTrailForm().Preload();
                    }
                }
                finally
                {
                    Volatile.Write(ref overlayRecoveryScheduled, 0);
                }
            });
        }
        catch (InvalidOperationException)
        {
            Volatile.Write(ref overlayRecoveryScheduled, 0);
        }
    }

    private static bool HasEnabledOverlay(GestureUiSettings uiSettings)
    {
        return IsFeatureEnabled(uiSettings.MouseTrail.Enabled) ||
               IsFeatureEnabled(uiSettings.GestureHint.Enabled) ||
               IsFeatureEnabled(uiSettings.LevelOsd.Enabled);
    }

    private static bool IsFeatureEnabled(bool? enabled)
    {
        return enabled != false;
    }

}
