using System.Collections.Concurrent;
using System.Text.Json;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal static class WebViewRulesPayloadFactory
{
    private const int PathProbeTtlMilliseconds = 3000;
    private const int MaxPathProbes = 256;
    private static readonly ConcurrentDictionary<string, PathProbe> PathProbes = new(StringComparer.OrdinalIgnoreCase);

    public static string Create(LoadedGestureConfig loadedConfig, string? systemAccent = null)
    {
        return JsonSerializer.Serialize(new
        {
            type = WebViewMessageTypes.Rules,
            appVersion = AppIdentity.GetDisplayVersion(),
            configPath = loadedConfig.FilePath,
            keyDisplayNames = HotkeyDisplayFormatter.CreateDisplayNameMap(),
            uiSettings = CreateUiSettingsPayload(
                loadedConfig.Config.UiSettings,
                systemAccent ?? WindowsAccentColor.Read()),
            actions = loadedConfig.Config.Actions.Select(CreateActionDefinitionPayload).ToArray(),
            rules = loadedConfig.Config.Rules.Select(CreateRulePayload).ToArray(),
            edgeActions = loadedConfig.Config.EdgeActions.Select(action => new
            {
                enabled = action.Enabled,
                triggerType = action.TriggerType,
                location = action.Location,
                mouseButton = string.IsNullOrWhiteSpace(action.MouseButton) ? GestureConfigContract.MouseButtons.Left : action.MouseButton,
                wheelDirection = action.WheelDirection,
                frictionCount = action.FrictionCount,
                actionId = action.ActionId,
                actionName = action.ActionName,
                hintEnabled = action.HintEnabled,
                action = CreateActionPayload(action.Action)
            }).ToArray(),
            applications = loadedConfig.Config.Applications.Select(application => new
            {
                name = application.Name,
                displayName = application.DisplayName,
                path = application.Path,
                categories = application.Categories,
                icon = ProgramIcon(application.Path)
            }).ToArray(),
            categories = loadedConfig.Config.Categories
        });
    }

    private static Dictionary<string, object?> CreateActionDefinitionPayload(GestureActionDefinition action)
    {
        var payload = new Dictionary<string, object?>
        {
            ["id"] = action.Id,
            ["name"] = action.Name
        };
        AddActionPayloadFields(payload, action, typePropertyName: "type");
        return payload;
    }

    private static Dictionary<string, object?> CreateRulePayload(GestureRuleConfig rule)
    {
        var payload = new Dictionary<string, object?>
        {
            ["scope"] = rule.Scope,
            ["mouseButton"] = string.IsNullOrWhiteSpace(rule.MouseButton) ? GestureConfigContract.MouseButtons.Right : rule.MouseButton,
            ["modifierButtons"] = rule.ModifierButtons,
            ["pattern"] = rule.Pattern,
            ["trajectory"] = rule.Trajectory ?? [],
            ["wheelModifier"] = rule.WheelModifier,
            ["executeOnWheel"] = rule.ExecuteOnWheel,
            ["actionId"] = rule.ActionId,
            ["actionName"] = rule.ActionName
        };
        AddActionPayloadFields(payload, rule.Action, typePropertyName: "actionType");
        return payload;
    }

    private static Dictionary<string, object?> CreateActionPayload(GestureActionConfig action)
    {
        var payload = new Dictionary<string, object?>();
        AddActionPayloadFields(payload, action, typePropertyName: "type");
        return payload;
    }

    private static void AddActionPayloadFields(
        IDictionary<string, object?> payload,
        GestureActionConfig action,
        string typePropertyName)
    {
        payload[typePropertyName] = string.IsNullOrWhiteSpace(action.Type)
            ? GestureConfigContract.ActionTypes.Hotkey
            : action.Type;
        payload["keys"] = action.Keys;
        payload["operation"] = action.Operation;
        payload["amount"] = action.Amount;
        payload["path"] = action.Path;
        payload["arguments"] = action.Arguments;
        payload["extensionId"] = action.ExtensionId;
        payload["extensionActionId"] = action.ExtensionActionId;
        payload["programName"] = Path.GetFileNameWithoutExtension(action.Path);
        payload["programIcon"] = ProgramIcon(action.Path);
        payload["programMissing"] = !string.IsNullOrWhiteSpace(action.Path) && !ProgramPathExists(action.Path);
    }

    /// <summary>
    /// <see cref="File.Exists"/> and icon extraction are synchronous probes; on a network share they can take
    /// long enough to stall the UI thread during save/reload. Probe results are cached for a few seconds, and a
    /// missing file skips icon extraction entirely.
    /// </summary>
    private static bool ProgramPathExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var now = Environment.TickCount64;
        if (PathProbes.TryGetValue(path, out var cached) &&
            now - cached.CheckedAtTick < PathProbeTtlMilliseconds)
        {
            return cached.Exists;
        }

        bool exists;
        try
        {
            exists = File.Exists(path);
        }
        catch
        {
            exists = false;
        }

        if (PathProbes.Count >= MaxPathProbes)
        {
            PathProbes.Clear();
        }

        PathProbes[path] = new PathProbe(exists, now);
        return exists;
    }

    private static string ProgramIcon(string path) =>
        ProgramPathExists(path) ? ApplicationIconDataUrl.FromPath(path) : "";

    private readonly record struct PathProbe(bool Exists, long CheckedAtTick);

    private static object CreateOverlayPalettePayload(OverlayPaletteColorsUiSettings colors)
    {
        return new
        {
            surface = colors.Surface,
            onSurface = colors.OnSurface,
            onSurfaceVariant = colors.OnSurfaceVariant,
            surfaceContainerHigh = colors.SurfaceContainerHigh,
            primary = colors.Primary,
            onPrimary = colors.OnPrimary,
            primaryContainer = colors.PrimaryContainer,
            onPrimaryContainer = colors.OnPrimaryContainer,
            secondaryContainer = colors.SecondaryContainer,
            onSecondaryContainer = colors.OnSecondaryContainer,
            tertiary = colors.Tertiary,
            onTertiary = colors.OnTertiary,
            tertiaryContainer = colors.TertiaryContainer,
            onTertiaryContainer = colors.OnTertiaryContainer
        };
    }

    private static object CreateUiSettingsPayload(GestureUiSettings uiSettings, string systemAccent)
    {
        return new
        {
            appearance = new
            {
                theme = uiSettings.Appearance.Theme,
                colorSource = uiSettings.Appearance.ColorSource,
                seedColor = uiSettings.Appearance.SeedColor,
                schemeVariant = uiSettings.Appearance.SchemeVariant,
                uiStyle = uiSettings.Appearance.UiStyle,
                iconVariant = uiSettings.Appearance.IconVariant,
                hideTitleBar = uiSettings.Appearance.HideTitleBar,
                systemAccent,
                lightTitleBarColor = uiSettings.Appearance.LightTitleBarColor,
                lightTitleBarTextColor = uiSettings.Appearance.LightTitleBarTextColor,
                darkTitleBarColor = uiSettings.Appearance.DarkTitleBarColor,
                darkTitleBarTextColor = uiSettings.Appearance.DarkTitleBarTextColor,
                overlayPalette = new
                {
                    light = CreateOverlayPalettePayload(uiSettings.Appearance.OverlayPalette.Light),
                    dark = CreateOverlayPalettePayload(uiSettings.Appearance.OverlayPalette.Dark)
                }
            },
            sidebar = new
            {
                collapsed = uiSettings.Sidebar.Collapsed,
                iconOnly = uiSettings.Sidebar.IconOnly,
                width = uiSettings.Sidebar.Width,
                revealDistance = uiSettings.Sidebar.RevealDistance,
                railHoverDelay = uiSettings.Sidebar.RailHoverDelay
            },
            mouseTrail = uiSettings.MouseTrail,
            gestureHint = uiSettings.GestureHint,
            levelOsd = uiSettings.LevelOsd,
            gestureSensitivity = uiSettings.GestureSensitivity,
            appBehavior = new
            {
                launchAtStartup = uiSettings.AppBehavior.LaunchAtStartup,
                showConfigWindowOnLaunch = uiSettings.AppBehavior.ShowConfigWindowOnLaunch,
                startMode = uiSettings.AppBehavior.StartMode,
                closeButtonBehavior = uiSettings.AppBehavior.CloseButtonBehavior,
                targetWindowMode = uiSettings.AppBehavior.TargetWindowMode,
                webViewRelease = uiSettings.AppBehavior.WebViewRelease,
                webViewReleaseMinutes = uiSettings.AppBehavior.WebViewReleaseMinutes,
                disableGesturesInFullscreen = uiSettings.AppBehavior.DisableGesturesInFullscreen,
                disableGesturesOnDesktop = uiSettings.AppBehavior.DisableGesturesOnDesktop,
                disableEdgeActionsInFullscreen = uiSettings.AppBehavior.DisableEdgeActionsInFullscreen,
                edgeClickThickness = uiSettings.AppBehavior.EdgeClickThickness,
                edgeClickHintEnabled = uiSettings.AppBehavior.EdgeClickHintEnabled,
                edgeScrollHintEnabled = uiSettings.AppBehavior.EdgeScrollHintEnabled,
                excludedApplications = uiSettings.AppBehavior.ExcludedApplications.Select(application => new
                {
                    name = application.Name,
                    displayName = application.DisplayName,
                    path = application.Path,
                    disableGestures = application.DisableGestures,
                    disableEdgeActions = application.DisableEdgeActions,
                    icon = ProgramIcon(application.Path)
                }).ToArray()
            },
            webDav = new
            {
                address = uiSettings.WebDav.Address,
                userName = uiSettings.WebDav.UserName,
                password = uiSettings.WebDav.Password,
                remotePath = uiSettings.WebDav.RemotePath,
                autoBackupEnabled = uiSettings.WebDav.AutoBackupEnabled,
                autoBackupIntervalHours = uiSettings.WebDav.AutoBackupIntervalHours,
                passwordEncryptionEnabled = uiSettings.WebDav.PasswordEncryptionEnabled
            },
            update = new
            {
                checkForUpdates = uiSettings.Update.CheckForUpdates,
                notifyOnUpdateAvailable = uiSettings.Update.NotifyOnUpdateAvailable,
                source = uiSettings.Update.Source
            },
            onboarding = new
            {
                welcomeCompleted = uiSettings.Onboarding.WelcomeCompleted
            },
            extensions = new
            {
                disabled = uiSettings.Extensions.Disabled,
                hideTaskbarOnLaunch = uiSettings.Extensions.HideTaskbarOnLaunch
            }
        };
    }
}
