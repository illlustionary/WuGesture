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

    private void ApplyLoadedConfig()
    {
        if (loadedConfig is null)
        {
            return;
        }

        RefreshActionNames();
        scopeContextProvider?.UpdateApplications(loadedConfig.Config.Applications);
        gestureService?.UpdateExcludedApplications(loadedConfig.Config.UiSettings.AppBehavior.ExcludedApplications);
        gestureService?.UpdateFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableGesturesInFullscreen);
        gestureService?.UpdateDesktopBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableGesturesOnDesktop);
        gestureService?.UpdateTargetWindowMode(loadedConfig.Config.UiSettings.AppBehavior.TargetWindowMode);
        gestureService?.UpdateEdgeFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        edgeActionService?.UpdateExcludedApplications(loadedConfig.Config.UiSettings.AppBehavior.ExcludedApplications);
        edgeActionService?.UpdateFullscreenBehavior(loadedConfig.Config.UiSettings.AppBehavior.DisableEdgeActionsInFullscreen);
        ApplyAppBehaviorSettings(loadedConfig.Config.UiSettings.AppBehavior);
        ApplyUiSettings(loadedConfig.Config.UiSettings);
        ApplyGesturePauseState();
        UpdateWebDavAutoBackupTimer();
    }

    /// <summary>
    /// 扩展加载/重载后刷新名称解析上下文：动作库与扩展动作 displayName 都参与三级名称回退，
    /// 因此需要重建规则动作名并同步手势匹配器与边缘动作服务的显示名。
    /// </summary>
    private void RefreshActionNames()
    {
        if (loadedConfig is null)
        {
            return;
        }

        var actionNameContext = GestureActionNameContext.FromConfig(loadedConfig.Config);
        loadedConfig = loadedConfig with
        {
            Rules = GestureConfigMapper.ToRules(loadedConfig.Config, actionNameContext)
        };
        gestureService?.UpdateMatcher(new GestureMatcher(loadedConfig.Rules));
        gestureService?.UpdateEdgeClickActions(loadedConfig.Config.EdgeActions, actionNameContext);
        edgeActionService?.UpdateActions(loadedConfig.Config.EdgeActions, actionNameContext);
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
                    if (ExtensionStartupActions.IsTaskbarControlExtension(snapshot.Id))
                    {
                        ExtensionStartupActions.TryRestoreTaskbar("disabled");
                    }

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

    private void UpdateWebDavAutoBackupTimer()
    {
        var settings = loadedConfig?.Config.UiSettings.WebDav;
        if (settings is null || !settings.AutoBackupEnabled || string.IsNullOrWhiteSpace(settings.Address))
        {
            CancelWebDavAutoBackup();
            return;
        }

        var interval = TimeSpan.FromHours(Math.Clamp(settings.AutoBackupIntervalHours, 1, 168));
        if (webDavAutoBackupTimer is null)
        {
            webDavAutoBackupTimer = new System.Windows.Forms.Timer();
            webDavAutoBackupTimer.Tick += OnWebDavAutoBackupTick;
        }

        var intervalMs = (int)Math.Clamp(interval.TotalMilliseconds, 60_000, int.MaxValue);
        if (webDavAutoBackupTimer.Interval != intervalMs)
        {
            webDavAutoBackupTimer.Interval = intervalMs;
        }

        if (!webDavAutoBackupTimer.Enabled)
        {
            webDavAutoBackupTimer.Start();
        }
    }

    private void OnWebDavAutoBackupTick(object? sender, EventArgs e)
    {
        configurationCoordinator.TryAutoBackupToWebDav();
    }

    private void CancelWebDavAutoBackup()
    {
        if (webDavAutoBackupTimer is null)
        {
            return;
        }

        webDavAutoBackupTimer.Stop();
        webDavAutoBackupTimer.Tick -= OnWebDavAutoBackupTick;
        webDavAutoBackupTimer.Dispose();
        webDavAutoBackupTimer = null;
    }
}
