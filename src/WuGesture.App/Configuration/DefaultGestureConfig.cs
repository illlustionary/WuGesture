namespace WuGesture.App.Configuration;

internal static class DefaultGestureConfig
{
    public static GestureConfig Create()
    {
        var config = GestureConfigMapper.FromRules(DefaultGestureRules.Create());
        config.SchemaVersion = GestureConfigContract.Schema.CurrentVersion;
        config.Applications = [];
        config.UiSettings = new GestureUiSettings
        {
            Appearance = new AppearanceUiSettings
            {
                Theme = GestureConfigContract.AppearanceThemes.Dark,
                HideTitleBar = false
            },
            Sidebar = new SidebarUiSettings
            {
                Collapsed = true,
                IconOnly = false,
                Width = 256,
                RevealDistance = 24,
                RailHoverDelay = 500
            },
            MouseTrail = new MouseTrailUiSettings
            {
                Enabled = true,
                InactiveColor = MouseTrailUiSettings.DefaultInactiveColor,
                ActiveColor = MouseTrailUiSettings.DefaultActiveColor,
                InactiveThickness = 3,
                ActiveThickness = 3,
                InactiveOpacity = 74,
                ActiveOpacity = 100
            },
            GestureHint = new GestureHintUiSettings
            {
                Enabled = true,
                ShowGesturePath = true,
                EasterEggEnabled = true,
                EasterEggSoundEnabled = false,
                DisplayDurationMs = 300,
                HorizontalPadding = 20,
                HeightPercent = 5,
                CornerRadiusFollowPreset = true,
                CornerRadius = 16f
            },
            LevelOsd = new LevelOsdUiSettings
            {
                Enabled = true,
                ShareConfig = true,
                Volume = new LevelOsdCardUiSettings
                {
                    DisplayDurationMs = 300,
                    AccentColor = LevelOsdCardUiSettings.DefaultVolumeAccentColor,
                    AutoWidth = true,
                    HeightPercent = 100,
                    CornerRadiusFollowPreset = true,
                    CornerRadius = 20,
                    ShadowSpread = LevelOsdCardUiSettings.DefaultShadowSpread,
                    ShadowBlur = LevelOsdCardUiSettings.DefaultShadowBlur,
                    ShadowOpacity = LevelOsdCardUiSettings.DefaultShadowOpacity,
                    ShadowOffsetX = LevelOsdCardUiSettings.DefaultShadowOffsetX,
                    ShadowOffsetY = LevelOsdCardUiSettings.DefaultShadowOffsetY,
                    ShadowColor = LevelOsdCardUiSettings.DefaultShadowColor
                },
                Brightness = new LevelOsdCardUiSettings
                {
                    DisplayDurationMs = 300,
                    AccentColor = LevelOsdCardUiSettings.DefaultBrightnessAccentColor,
                    AutoWidth = true,
                    HeightPercent = 100,
                    CornerRadiusFollowPreset = true,
                    CornerRadius = 20,
                    ShadowSpread = LevelOsdCardUiSettings.DefaultShadowSpread,
                    ShadowBlur = LevelOsdCardUiSettings.DefaultShadowBlur,
                    ShadowOpacity = LevelOsdCardUiSettings.DefaultShadowOpacity,
                    ShadowOffsetX = LevelOsdCardUiSettings.DefaultShadowOffsetX,
                    ShadowOffsetY = LevelOsdCardUiSettings.DefaultShadowOffsetY,
                    ShadowColor = LevelOsdCardUiSettings.DefaultShadowColor
                }
            },
            GestureSensitivity = new GestureSensitivityUiSettings
            {
                Percent = 110
            },
            AppBehavior = new AppBehaviorUiSettings
            {
                LaunchAtStartup = false,
                ShowConfigWindowOnLaunch = true,
                StartMode = GestureConfigContract.AppStartModes.Normal,
                CloseButtonBehavior = GestureConfigContract.CloseButtonBehaviors.MinimizeToTray,
                TargetWindowMode = GestureConfigContract.WindowTargetModes.StartWindow,
                WebViewRelease = GestureConfigContract.WebViewReleaseModes.Immediate,
                WebViewReleaseMinutes = 5,
                DisableGesturesInFullscreen = false,
                DisableGesturesOnDesktop = false,
                DisableEdgeActionsInFullscreen = false,
                ExcludedApplications = []
            },
            WebDav = new WebDavUiSettings(),
            Update = new UpdateUiSettings
            {
                CheckForUpdates = true,
                NotifyOnUpdateAvailable = true,
                Source = GestureConfigContract.UpdateSources.Gitee
            }
        };
        config.EdgeActions =
        [
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.TopLeft, "", new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Win", "Tab"]
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.TopRight, "", new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Win", "Tab"]
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.BottomLeft, "", new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Win"]
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.BottomRight, "", new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Win", "D"]
            }),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Friction, GestureConfigContract.EdgeLocations.Left, "", new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Friction, GestureConfigContract.EdgeLocations.Right, "", new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Control", "Shift", "Escape"]
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Friction, GestureConfigContract.EdgeLocations.Top, "", new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Friction, GestureConfigContract.EdgeLocations.Bottom, "", new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Left, GestureConfigContract.WheelDirections.Up, new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Left, GestureConfigContract.WheelDirections.Down, new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Right, GestureConfigContract.WheelDirections.Up, new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Volume,
                Operation = GestureConfigContract.Operations.Increase,
                Amount = 2
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Right, GestureConfigContract.WheelDirections.Down, new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Volume,
                Operation = GestureConfigContract.Operations.Decrease,
                Amount = 2
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Top, GestureConfigContract.WheelDirections.Up, new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Brightness,
                Operation = GestureConfigContract.Operations.Increase,
                Amount = 5
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Top, GestureConfigContract.WheelDirections.Down, new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Brightness,
                Operation = GestureConfigContract.Operations.Decrease,
                Amount = 5
            }, enabled: true),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Bottom, GestureConfigContract.WheelDirections.Up, new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Bottom, GestureConfigContract.WheelDirections.Down, new GestureActionConfig()),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Left, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Left),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Left, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Middle),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Left, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Right),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Right, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Left),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Right, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Middle),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Right, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Right),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Top, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Left),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Top, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Middle),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Top, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Right),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Bottom, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Left),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Bottom, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Middle),
            CreateEdgeAction(GestureConfigContract.EdgeTriggerTypes.Click, GestureConfigContract.EdgeLocations.Bottom, "", new GestureActionConfig(), enabled: false, mouseButton: GestureConfigContract.MouseButtons.Right)
        ];

        return GestureConfigNormalizer.Normalize(config);
    }

    private static EdgeActionConfig CreateEdgeAction(
        string triggerType,
        string location,
        string wheelDirection,
        GestureActionConfig action,
        bool enabled = false,
        string mouseButton = GestureConfigContract.MouseButtons.Left)
    {
        return new EdgeActionConfig
        {
            Enabled = enabled,
            TriggerType = triggerType,
            Location = location,
            MouseButton = mouseButton,
            WheelDirection = wheelDirection,
            FrictionCount = 4,
            Action = action
        };
    }
}
