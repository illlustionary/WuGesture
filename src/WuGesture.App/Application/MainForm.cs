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
    private Task? startupExtensionActionTask;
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
    private System.Windows.Forms.Timer? webDavAutoBackupTimer;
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
            extensionStore: extensionStore,
            refreshNames: RefreshActionNames);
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
            CancelWebDavAutoBackup();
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
        ExtensionRuntime.ActionExecuted -= OnExtensionActionExecuted;
        ExtensionRuntime.ActionExecuted += OnExtensionActionExecuted;
    }

    /// <summary>
    /// 用户执行任务栏控制扩展的 hide/show 动作（手势、边缘操作或扩展页手动执行）成功后，
    /// 把目标隐藏状态写入配置并保存，下次应用启动按该状态恢复。
    /// </summary>
    private void OnExtensionActionExecuted(string extensionId, string actionId)
    {
        if (!ExtensionStartupActions.IsTaskbarControlExtension(extensionId) ||
            !ExtensionStartupActions.TryMapTaskbarHiddenState(actionId, out var hidden))
        {
            return;
        }

        void Persist()
        {
            var config = loadedConfig?.Config;
            if (config is null)
            {
                return;
            }

            config.UiSettings.Extensions ??= new ExtensionsUiSettings();
            if (config.UiSettings.Extensions.TaskbarHidden == hidden)
            {
                return;
            }

            config.UiSettings.Extensions.TaskbarHidden = hidden;
            configurationCoordinator.SaveCurrent();
            AppLogger.Information(
                "MainForm",
                "taskbar-hidden-state-persisted",
                $"Persisted taskbar target state hidden={hidden} after action '{extensionId}/{actionId}'.");
        }

        if (InvokeRequired)
        {
            BeginInvokeSafe(Persist);
        }
        else
        {
            Persist();
        }
    }

    private void DisposeExtensions()
    {
        // 启动时的扩展动作在后台线程执行，释放管理器前先短暂等待，避免动作与插件 Dispose 并发。
        var startupTask = startupExtensionActionTask;
        startupExtensionActionTask = null;
        if (startupTask is { IsCompleted: false })
        {
            try
            {
                if (!startupTask.Wait(TimeSpan.FromSeconds(2)))
                {
                    AppLogger.Warning(
                        "MainForm",
                        "startup-extension-action-timeout",
                        "The launch extension action did not finish before extensions were disposed.");
                }
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "MainForm",
                    "startup-extension-action-failed",
                    "Waiting for the launch extension action failed.",
                    exception);
            }
        }

        var manager = ExtensionRuntime.Manager ?? extensionManager;
        ExtensionRuntime.ActionExecuted -= OnExtensionActionExecuted;
        if (manager is not null)
        {
            // 退出前恢复任务栏显示（清理操作），不改变持久化的目标隐藏状态。
            ExtensionStartupActions.TryRestoreTaskbar("exit");
        }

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

    private void TryPostWebMessage(string payload)
    {
        if (isClosing)
        {
            return;
        }

        webViewHost.TryPostJson(payload);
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
}
