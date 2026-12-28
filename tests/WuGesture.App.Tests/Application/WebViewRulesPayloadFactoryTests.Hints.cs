using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewRulesPayloadFactoryTests
{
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
}
