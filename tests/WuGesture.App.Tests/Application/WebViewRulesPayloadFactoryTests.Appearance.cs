using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewRulesPayloadFactoryTests
{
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
    public void Create_IncludesSidebarIconOnlyAndWidth()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui =>
            {
                ui.Sidebar.IconOnly = true;
                ui.Sidebar.Width = 320;
            }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var sidebar = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("sidebar");

        Assert.True(sidebar.GetProperty("iconOnly").GetBoolean());
        Assert.Equal(320, sidebar.GetProperty("width").GetInt32());
    }

    [Fact]
    public void Create_IncludesSidebarRailHoverDelay()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Sidebar.RailHoverDelay = 1200));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var sidebar = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("sidebar");

        Assert.Equal(1200, sidebar.GetProperty("railHoverDelay").GetInt32());
    }
}
