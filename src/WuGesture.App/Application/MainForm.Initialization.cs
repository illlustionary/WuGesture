using System.ComponentModel;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using WuGesture.App.Configuration;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

internal sealed partial class MainForm : Form
{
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
        ScheduleStartupExtensionActions(config.Config.UiSettings.Extensions);
        var actionNameContext = GestureActionNameContext.FromConfig(config.Config);
        config = loadedConfig = config with
        {
            Rules = GestureConfigMapper.ToRules(config.Config, actionNameContext)
        };
        scopeContextProvider = new ConfiguredScopeContextProvider(config.Config.Applications);
        gestureService = new GestureService(new GestureMatcher(config.Rules), scopeContextProvider);
        gestureService.UpdateExcludedApplications(config.Config.UiSettings.AppBehavior.ExcludedApplications);
        gestureService.UpdateFullscreenBehavior(config.Config.UiSettings.AppBehavior.DisableGesturesInFullscreen);
        gestureService.UpdateDesktopBehavior(config.Config.UiSettings.AppBehavior.DisableGesturesOnDesktop);
        gestureService.UpdateTargetWindowMode(config.Config.UiSettings.AppBehavior.TargetWindowMode);
        gestureService.UpdateEdgeClickActions(config.Config.EdgeActions, actionNameContext);
        gestureService.UpdateEdgeFullscreenBehavior(config.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        edgeActionService = new EdgeActionService(config.Config.EdgeActions, actionNameContext);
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
        UpdateWebDavAutoBackupTimer();
    }

    private void ScheduleStartupExtensionActions(ExtensionsUiSettings settings)
    {
        if (!settings.TaskbarHidden)
        {
            return;
        }

        // 扩展动作可能较慢或阻塞，放到后台线程执行，不阻塞启动流程；失败只记录日志。
        startupExtensionActionTask = Task.Run(() =>
        {
            try
            {
                ExtensionStartupActions.TryApplyStartupTaskbarState(settings);
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "MainForm",
                    "startup-extension-action-failed",
                    "Running the launch extension action failed.",
                    exception);
            }
        });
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
}
