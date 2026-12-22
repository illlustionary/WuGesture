using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class WebViewRulesPayloadFactoryTests
{
    [Fact]
    public void Create_IncludesExtensionReferencesInActionsRulesAndEdgeActions()
    {
        var config = new GestureConfig
        {
            Actions =
            [
                new GestureActionDefinition
                {
                    Id = "act_hide",
                    Name = "隐藏任务栏",
                    Type = GestureConfigContract.ActionTypes.Extension,
                    ExtensionId = "wugesture.taskbar-control",
                    ExtensionActionId = "hide"
                },
                new GestureActionDefinition
                {
                    Id = "act_copy",
                    Name = "复制",
                    Type = GestureConfigContract.ActionTypes.Hotkey,
                    Keys = ["Ctrl", "C"]
                }
            ],
            Rules =
            [
                TestData.Rule(["Left"], actionName: "隐藏任务栏", actionId: "act_hide"),
                TestData.Rule(["Right"], actionName: "复制", actionId: "act_copy")
            ],
            EdgeActions =
            [
                TestData.Edge(
                    GestureConfigContract.EdgeTriggerTypes.Click,
                    GestureConfigContract.EdgeLocations.Right,
                    actionName: "隐藏任务栏"),
                TestData.Edge(
                    GestureConfigContract.EdgeTriggerTypes.Click,
                    GestureConfigContract.EdgeLocations.Left,
                    actionName: "复制")
            ]
        };
        config.EdgeActions[0].ActionId = "act_hide";
        config.EdgeActions[1].ActionId = "act_copy";
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        var actions = document.RootElement.GetProperty("actions").EnumerateArray().ToArray();
        var hideAction = actions.Single(item => item.GetProperty("id").GetString() == "act_hide");
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, hideAction.GetProperty("type").GetString());
        Assert.Equal("wugesture.taskbar-control", hideAction.GetProperty("extensionId").GetString());
        Assert.Equal("hide", hideAction.GetProperty("extensionActionId").GetString());
        var copyAction = actions.Single(item => item.GetProperty("id").GetString() == "act_copy");
        Assert.Equal("", copyAction.GetProperty("extensionId").GetString());
        Assert.Equal("", copyAction.GetProperty("extensionActionId").GetString());

        var rules = document.RootElement.GetProperty("rules");
        Assert.Equal("wugesture.taskbar-control", rules[0].GetProperty("extensionId").GetString());
        Assert.Equal("hide", rules[0].GetProperty("extensionActionId").GetString());
        Assert.Equal("", rules[1].GetProperty("extensionId").GetString());
        Assert.Equal("", rules[1].GetProperty("extensionActionId").GetString());

        var edgeActions = document.RootElement.GetProperty("edgeActions");
        Assert.Equal(
            "wugesture.taskbar-control",
            edgeActions[0].GetProperty("action").GetProperty("extensionId").GetString());
        Assert.Equal(
            "hide",
            edgeActions[0].GetProperty("action").GetProperty("extensionActionId").GetString());
        Assert.Equal("", edgeActions[1].GetProperty("action").GetProperty("extensionId").GetString());
        Assert.Equal("", edgeActions[1].GetProperty("action").GetProperty("extensionActionId").GetString());
    }

    [Fact]
    public void Create_IncludesExtensionDisabledListInUiSettings()
    {
        using (var defaultDocument = JsonDocument.Parse(
            WebViewRulesPayloadFactory.Create(TestData.Loaded(DefaultGestureConfig.Create()))))
        {
            var defaultDisabled = defaultDocument.RootElement
                .GetProperty("uiSettings")
                .GetProperty("extensions")
                .GetProperty("disabled");
            Assert.Equal(JsonValueKind.Array, defaultDisabled.ValueKind);
            Assert.Equal(0, defaultDisabled.GetArrayLength());
        }

        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Extensions.Disabled = ["test.extension", " other.extension "]));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var disabled = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("extensions")
            .GetProperty("disabled");
        Assert.Equal(
            ["test.extension", "other.extension"],
            disabled.EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Create_IncludesTheActionLibraryAndBindingReferences()
    {
        var loadedConfig = TestData.Loaded(DefaultGestureConfig.Create());

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(loadedConfig));

        var actions = document.RootElement.GetProperty("actions");
        Assert.True(actions.GetArrayLength() > 0);
        var firstAction = actions[0];
        Assert.False(string.IsNullOrWhiteSpace(firstAction.GetProperty("id").GetString()));
        Assert.True(firstAction.TryGetProperty("type", out _));

        var firstRule = document.RootElement.GetProperty("rules")[0];
        Assert.False(string.IsNullOrWhiteSpace(firstRule.GetProperty("actionId").GetString()));
        Assert.Equal(0, firstRule.GetProperty("trajectory").GetArrayLength());

        var firstEdgeAction = document.RootElement.GetProperty("edgeActions")[0];
        Assert.False(string.IsNullOrWhiteSpace(firstEdgeAction.GetProperty("actionId").GetString()));
    }

    [Fact]
    public void Create_DoesNotIncludeUnusedHostAppInfo()
    {
        var loadedConfig = TestData.Loaded(DefaultGestureConfig.Create());

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(loadedConfig));

        Assert.Equal(WebViewMessageTypes.Rules, document.RootElement.GetProperty("type").GetString());
        Assert.False(document.RootElement.TryGetProperty("appInfo", out _));
    }

    [Fact]
    public void Create_IncludesKeyDisplayNames()
    {
        var loadedConfig = TestData.Loaded(DefaultGestureConfig.Create());

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(loadedConfig));

        var keyDisplayNames = document.RootElement.GetProperty("keyDisplayNames");
        Assert.Equal("Ctrl", keyDisplayNames.GetProperty("Control").GetString());
    }

    [Fact]
    public void Create_IncludesApplicationVersion()
    {
        var loadedConfig = TestData.Loaded(DefaultGestureConfig.Create());

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(loadedConfig));

        Assert.Equal(
            AppIdentity.GetDisplayVersion(),
            document.RootElement.GetProperty("appVersion").GetString());
    }

    [Fact]
    public void Create_IncludesExplicitCategories()
    {
        var config = DefaultGestureConfig.Create();
        config.Categories = ["浏览器"];

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.Equal("浏览器", document.RootElement.GetProperty("categories")[0].GetString());
    }

    [Fact]
    public void Create_IncludesNormalizedAppearanceTheme()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.Theme = GestureConfigContract.AppearanceThemes.Dark));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.Equal(
            GestureConfigContract.AppearanceThemes.Dark,
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appearance")
                .GetProperty("theme")
                .GetString());
    }

    [Fact]
    public void Create_IncludesTitleBarConfiguration()
    {
        var config = GestureConfigNormalizer.Normalize(TestData.ConfigWithUi(ui =>
        {
            ui.Appearance.LightTitleBarColor = "#112233";
            ui.Appearance.LightTitleBarTextColor = "#445566";
            ui.Appearance.DarkTitleBarColor = "#778899";
            ui.Appearance.DarkTitleBarTextColor = "#AABBCC";
        }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var uiSettings = document.RootElement.GetProperty("uiSettings");
        var appearance = uiSettings.GetProperty("appearance");

        Assert.Equal("#112233", appearance.GetProperty("lightTitleBarColor").GetString());
        Assert.Equal("#445566", appearance.GetProperty("lightTitleBarTextColor").GetString());
        Assert.Equal("#778899", appearance.GetProperty("darkTitleBarColor").GetString());
        Assert.Equal("#AABBCC", appearance.GetProperty("darkTitleBarTextColor").GetString());
    }

    [Fact]
    public void Create_IncludesAppearanceHideTitleBar()
    {
        var defaultConfig = DefaultGestureConfig.Create();
        using (var defaultDocument = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(defaultConfig))))
        {
            var defaultAppearance = defaultDocument.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appearance");
            Assert.False(defaultAppearance.GetProperty("hideTitleBar").GetBoolean());
        }

        var hiddenConfig = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.HideTitleBar = true));
        using var hiddenDocument = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(hiddenConfig)));
        var hiddenAppearance = hiddenDocument.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appearance");
        Assert.True(hiddenAppearance.GetProperty("hideTitleBar").GetBoolean());
    }

    [Fact]
    public void Create_IncludesAppearanceColorSourceAndSystemAccent()
    {
        var config = GestureConfigNormalizer.Normalize(TestData.ConfigWithUi(ui =>
        {
            ui.Appearance.ColorSource = GestureConfigContract.AppearanceColorSources.Custom;
            ui.Appearance.SeedColor = "#009688";
            ui.Appearance.SchemeVariant = GestureConfigContract.AppearanceSchemeVariants.Vibrant;
        }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config), "#123456"));
        var appearance = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appearance");

        Assert.Equal(
            GestureConfigContract.AppearanceColorSources.Custom,
            appearance.GetProperty("colorSource").GetString());
        Assert.Equal("#009688", appearance.GetProperty("seedColor").GetString());
        Assert.Equal(
            GestureConfigContract.AppearanceSchemeVariants.Vibrant,
            appearance.GetProperty("schemeVariant").GetString());
        Assert.Equal(
            GestureConfigContract.AppearanceUiStyles.Default,
            appearance.GetProperty("uiStyle").GetString());
        Assert.Equal("#123456", appearance.GetProperty("systemAccent").GetString());
    }

    [Fact]
    public void Create_IncludesConfiguredUiStyle()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = " fluent "));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var appearance = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appearance");

        Assert.Equal("fluent", appearance.GetProperty("uiStyle").GetString());
    }

    [Fact]
    public void Create_IncludesConfiguredIconVariant()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = " FILLED "));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var appearance = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appearance");

        Assert.Equal(GestureConfigContract.IconVariants.Filled, appearance.GetProperty("iconVariant").GetString());
    }

    [Fact]
    public void Create_DefaultsIconVariantToDefault()
    {
        var config = DefaultGestureConfig.Create();

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var appearance = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appearance");

        Assert.Equal(GestureConfigContract.IconVariants.Default, appearance.GetProperty("iconVariant").GetString());
    }

    [Fact]
    public void Create_IncludesSidebarCollapsedState()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Sidebar.Collapsed = true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.True(
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("sidebar")
                .GetProperty("collapsed")
                .GetBoolean());
    }

    [Fact]
    public void Create_IncludesWheelModifierAndTriggerModeForWheelRules()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up", "Right"],
            TestData.Volume(GestureConfigContract.Operations.Increase),
            actionName: "音量 +",
            wheelModifier: GestureConfigContract.WheelDirections.Up,
            executeOnWheel: true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(GestureConfigContract.WheelDirections.Up, rule.GetProperty("wheelModifier").GetString());
        Assert.True(rule.GetProperty("executeOnWheel").GetBoolean());
        Assert.Equal(["Up", "Right"], rule.GetProperty("pattern").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Create_KeepsHoldAndScrollRulesWithoutAPattern()
    {
        var config = TestData.Config(TestData.Rule(
            [],
            TestData.Volume(GestureConfigContract.Operations.Mute),
            actionName: "静音",
            wheelModifier: GestureConfigContract.WheelDirections.Down));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(GestureConfigContract.WheelDirections.Down, rule.GetProperty("wheelModifier").GetString());
        Assert.False(rule.GetProperty("executeOnWheel").GetBoolean());
        Assert.Equal(0, rule.GetProperty("pattern").GetArrayLength());
    }

    [Fact]
    public void Create_IncludesModifierButtons()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Hotkey("Control", "C"),
            actionName: "修饰",
            modifierButtons: [GestureConfigContract.MouseButtons.Left]));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(
            ["left"],
            rule.GetProperty("modifierButtons").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Create_IncludesTrajectoryAndUsesEmptyArrayWhenMissing()
    {
        var config = TestData.Config(
            TestData.Rule(["Up"], actionName: "上"),
            TestData.Rule(["Down"], actionName: "下"));
        config.Rules[0].Trajectory = [[70, 500], [930, 500]];
        config.Rules[1].Trajectory = [];
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        var rules = document.RootElement.GetProperty("rules");
        var trajectory = rules[0].GetProperty("trajectory");
        Assert.Equal(2, trajectory.GetArrayLength());
        Assert.Equal([70, 500], trajectory[0].EnumerateArray().Select(item => item.GetInt32()));
        Assert.Equal([930, 500], trajectory[1].EnumerateArray().Select(item => item.GetInt32()));
        var missing = rules[1].GetProperty("trajectory");
        Assert.Equal(JsonValueKind.Array, missing.ValueKind);
        Assert.Equal(0, missing.GetArrayLength());
    }

    [Fact]
    public void Create_IncludesOnboardingState()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Onboarding.WelcomeCompleted = true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.True(
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("onboarding")
                .GetProperty("welcomeCompleted")
                .GetBoolean());
    }

    [Fact]
    public void Create_IncludesDesktopGestureDisableSetting()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.AppBehavior.DisableGesturesOnDesktop = true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.True(
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appBehavior")
                .GetProperty("disableGesturesOnDesktop")
                .GetBoolean());
    }

    [Fact]
    public void Create_IncludesEdgeClickThickness()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.AppBehavior.EdgeClickThickness = 9));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        Assert.Equal(
            9,
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appBehavior")
                .GetProperty("edgeClickThickness")
                .GetInt32());
    }

    [Fact]
    public void Create_IncludesEdgeClickHintSettings()
    {
        var config = TestData.ConfigWithEdgeActions(
            TestData.Edge(
                GestureConfigContract.EdgeTriggerTypes.Click,
                GestureConfigContract.EdgeLocations.Right,
                mouseButton: GestureConfigContract.MouseButtons.Right),
            TestData.Edge(
                GestureConfigContract.EdgeTriggerTypes.Click,
                GestureConfigContract.EdgeLocations.Left,
                mouseButton: GestureConfigContract.MouseButtons.Left,
                hintEnabled: true));
        config.UiSettings.AppBehavior.EdgeClickHintEnabled = false;
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        Assert.False(
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appBehavior")
                .GetProperty("edgeClickHintEnabled")
                .GetBoolean());
        var actions = document.RootElement.GetProperty("edgeActions");
        Assert.Equal(JsonValueKind.Null, actions[0].GetProperty("hintEnabled").ValueKind);
        Assert.True(actions[1].GetProperty("hintEnabled").GetBoolean());
    }

    [Fact]
    public void Create_IncludesGestureHintShowGesturePath()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.GestureHint.ShowGesturePath = false));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var gestureHint = document.RootElement.GetProperty("uiSettings").GetProperty("gestureHint");
        // gestureHint 直接序列化配置模型，键名按模型属性名输出，由前端 normalizeObjectKeys 转驼峰。
        Assert.False(gestureHint.GetProperty("ShowGesturePath").GetBoolean());
    }

    [Fact]
    public void Create_IncludesGestureHintEasterEggEnabled()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.GestureHint.EasterEggEnabled = false));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var gestureHint = document.RootElement.GetProperty("uiSettings").GetProperty("gestureHint");
        Assert.False(gestureHint.GetProperty("EasterEggEnabled").GetBoolean());
    }

    [Fact]
    public void Create_IncludesGestureHintEasterEggSoundEnabled()
    {
        var defaultConfig = GestureConfigNormalizer.Normalize(new GestureConfig());
        using (var defaultDocument = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(defaultConfig))))
        {
            var defaultGestureHint = defaultDocument.RootElement.GetProperty("uiSettings").GetProperty("gestureHint");
            Assert.False(defaultGestureHint.GetProperty("EasterEggSoundEnabled").GetBoolean());
            Assert.True(defaultGestureHint.GetProperty("EasterEggEnabled").GetBoolean());
        }

        var enabledConfig = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.GestureHint.EasterEggSoundEnabled = true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(enabledConfig)));

        var gestureHint = document.RootElement.GetProperty("uiSettings").GetProperty("gestureHint");
        Assert.True(gestureHint.GetProperty("EasterEggSoundEnabled").GetBoolean());
    }

    [Fact]
    public void Create_IncludesGestureHintPaddingAndCornerRadiusFollowPreset()
    {
        var config = GestureConfigNormalizer.Normalize(TestData.ConfigWithUi(ui =>
        {
            ui.GestureHint.HorizontalPadding = 36;
            ui.GestureHint.CornerRadiusFollowPreset = false;
            ui.GestureHint.CornerRadius = 24f;
            ui.LevelOsd.Volume.CornerRadiusFollowPreset = false;
            ui.LevelOsd.Volume.CornerRadius = 12;
        }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var uiSettings = document.RootElement.GetProperty("uiSettings");
        var gestureHint = uiSettings.GetProperty("gestureHint");
        Assert.Equal(36, gestureHint.GetProperty("HorizontalPadding").GetInt32());
        Assert.False(gestureHint.GetProperty("CornerRadiusFollowPreset").GetBoolean());
        Assert.Equal(24f, gestureHint.GetProperty("CornerRadius").GetSingle());

        var levelOsd = uiSettings.GetProperty("levelOsd");
        var volume = levelOsd.GetProperty("Volume");
        Assert.False(volume.GetProperty("CornerRadiusFollowPreset").GetBoolean());
        Assert.Equal(12, volume.GetProperty("CornerRadius").GetInt32());
        var brightness = levelOsd.GetProperty("Brightness");
        Assert.True(brightness.GetProperty("CornerRadiusFollowPreset").GetBoolean());
        Assert.Equal(20, brightness.GetProperty("CornerRadius").GetInt32());
    }

    [Fact]
    public void Create_IncludesLevelOsdAutoWidthAndHeightPercentWithoutLegacyFields()
    {
        var config = GestureConfigNormalizer.Normalize(TestData.ConfigWithUi(ui =>
        {
            ui.LevelOsd.Volume.AutoWidth = false;
            ui.LevelOsd.Volume.Width = 333;
            ui.LevelOsd.Volume.HeightPercent = 150;
        }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var levelOsd = document.RootElement.GetProperty("uiSettings").GetProperty("levelOsd");
        var volume = levelOsd.GetProperty("Volume");
        Assert.False(volume.GetProperty("AutoWidth").GetBoolean());
        Assert.Equal(333, volume.GetProperty("Width").GetInt32());
        Assert.Equal(150, volume.GetProperty("HeightPercent").GetInt32());
        Assert.False(volume.TryGetProperty("autoSize", out _));
        Assert.False(volume.TryGetProperty("LegacyAutoSize", out _));
        Assert.False(volume.TryGetProperty("Height", out _));

        var brightness = levelOsd.GetProperty("Brightness");
        Assert.True(brightness.GetProperty("AutoWidth").GetBoolean());
        Assert.Equal(100, brightness.GetProperty("HeightPercent").GetInt32());
        Assert.False(brightness.TryGetProperty("autoSize", out _));
        Assert.False(brightness.TryGetProperty("Height", out _));
    }

    [Fact]
    public void Create_IncludesEdgeScrollHintSettings()
    {
        var config = TestData.ConfigWithEdgeActions(
            TestData.Edge(
                GestureConfigContract.EdgeTriggerTypes.Wheel,
                GestureConfigContract.EdgeLocations.Left,
                wheelDirection: GestureConfigContract.WheelDirections.Up),
            TestData.Edge(
                GestureConfigContract.EdgeTriggerTypes.Wheel,
                GestureConfigContract.EdgeLocations.Left,
                wheelDirection: GestureConfigContract.WheelDirections.Down,
                hintEnabled: false));
        config.UiSettings.AppBehavior.EdgeScrollHintEnabled = false;
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        Assert.False(
            document.RootElement
                .GetProperty("uiSettings")
                .GetProperty("appBehavior")
                .GetProperty("edgeScrollHintEnabled")
                .GetBoolean());
        var actions = document.RootElement.GetProperty("edgeActions");
        Assert.Equal(JsonValueKind.Null, actions[0].GetProperty("hintEnabled").ValueKind);
        Assert.False(actions[1].GetProperty("hintEnabled").GetBoolean());
    }

    [Fact]
    public void Create_IncludesBothExcludedApplicationSwitches()
    {
        var config = DefaultGestureConfig.Create();
        config.UiSettings.AppBehavior.ExcludedApplications =
        [
            new ExcludedApplicationConfig
            {
                Name = "notepad",
                DisplayName = "记事本",
                Path = @"C:\Windows\notepad.exe"
            },
            new ExcludedApplicationConfig
            {
                Name = "code",
                DisplayName = "Visual Studio Code",
                Path = @"C:\Tools\code.exe",
                DisableGestures = false,
                DisableEdgeActions = true
            }
        ];
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        var excluded = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appBehavior")
            .GetProperty("excludedApplications");
        Assert.Equal(2, excluded.GetArrayLength());
        Assert.True(excluded[0].GetProperty("disableGestures").GetBoolean());
        Assert.False(excluded[0].GetProperty("disableEdgeActions").GetBoolean());
        Assert.False(excluded[1].GetProperty("disableGestures").GetBoolean());
        Assert.True(excluded[1].GetProperty("disableEdgeActions").GetBoolean());
    }

    [Fact]
    public void Create_IncludesClickEdgeActionsWithMouseButtonAndProgram()
    {
        var config = TestData.ConfigWithEdgeActions(TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Click,
            GestureConfigContract.EdgeLocations.Right,
            TestData.Program(@"C:\Tools\a.exe", "--flag"),
            mouseButton: GestureConfigContract.MouseButtons.Middle,
            actionName: "任务视图"));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var action = document.RootElement.GetProperty("edgeActions")[0];
        Assert.Equal("任务视图", action.GetProperty("actionName").GetString());
        Assert.Equal(GestureConfigContract.MouseButtons.Middle, action.GetProperty("mouseButton").GetString());
        Assert.Equal(@"C:\Tools\a.exe", action.GetProperty("action").GetProperty("path").GetString());
        Assert.Equal(
            ["--flag"],
            action.GetProperty("action").GetProperty("arguments").EnumerateArray().Select(item => item.GetString()));
    }
}
