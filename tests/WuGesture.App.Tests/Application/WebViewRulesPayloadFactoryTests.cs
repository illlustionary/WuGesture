using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewRulesPayloadFactoryTests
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
            var defaultExtensions = defaultDocument.RootElement
                .GetProperty("uiSettings")
                .GetProperty("extensions");
            var defaultDisabled = defaultExtensions.GetProperty("disabled");
            Assert.Equal(JsonValueKind.Array, defaultDisabled.ValueKind);
            Assert.Equal(0, defaultDisabled.GetArrayLength());
            Assert.False(defaultExtensions.TryGetProperty("hideTaskbarOnLaunch", out _));
            Assert.False(defaultExtensions.TryGetProperty("taskbarHidden", out _));
        }

        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui =>
            {
                ui.Extensions.Disabled = ["test.extension", " other.extension "];
                ui.Extensions.TaskbarHidden = true;
            }));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var extensions = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("extensions");
        var disabled = extensions.GetProperty("disabled");
        Assert.Equal(
            ["test.extension", "other.extension"],
            disabled.EnumerateArray().Select(item => item.GetString()));
        Assert.False(extensions.TryGetProperty("hideTaskbarOnLaunch", out _));
        Assert.False(extensions.TryGetProperty("taskbarHidden", out _));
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
}
