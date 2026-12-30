using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
    [Fact]
    public void CreateConfig_MapsEverySectionFromTheEditorMessage()
    {
        const string json = """
            {
              "type": "save-rules",
              "rules": [
                {
                  "scope": "global",
                  "mouseButton": "right",
                  "pattern": ["Left"],
                  "actionName": "返回",
                  "actionId": "act_saved",
                  "action": { "type": "hotkey", "keys": ["Alt", "Left"], "operation": "", "amount": 5, "path": "", "arguments": [] }
                }
              ],
              "actions": [
                {
                  "id": "act_saved",
                  "name": "切换任务",
                  "type": "hotkey",
                  "keys": ["Win", "Tab"],
                  "operation": "",
                  "amount": 5,
                  "path": "",
                  "arguments": []
                }
              ],
              "applications": [
                { "name": "notepad", "displayName": "记事本", "path": "C:\\Windows\\notepad.exe", "disableEdgeActions": false }
              ],
              "categories": ["浏览器"],
              "edgeActions": [
                {
                  "enabled": true,
                  "triggerType": "corner",
                  "location": "top-left",
                  "wheelDirection": "",
                  "frictionCount": 4,
                  "action": { "type": "hotkey", "keys": ["Win", "Tab"], "operation": "", "amount": 5, "path": "", "arguments": [] }
                }
              ],
              "uiSettings": { "appearance": { "theme": "dark" } }
            }
            """;

        var config = ConfigurationCoordinator.CreateConfig(json, new GestureUiSettings());

        Assert.Equal(GestureConfigContract.Schema.CurrentVersion, config.SchemaVersion);
        Assert.Single(config.Rules);
        Assert.Equal(["Left"], config.Rules[0].Pattern);
        Assert.Equal("act_saved", config.Rules[0].ActionId);
        var action = Assert.Single(config.Actions);
        Assert.Equal("act_saved", action.Id);
        Assert.Equal("切换任务", action.Name);
        Assert.Equal(["Win", "Tab"], action.Keys);
        Assert.Single(config.Applications);
        Assert.Equal("notepad", config.Applications[0].Name);
        Assert.Equal(["浏览器"], config.Categories);
        Assert.Single(config.EdgeActions);
        Assert.Equal("top-left", config.EdgeActions[0].Location);
        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, config.UiSettings.Appearance.Theme);
    }

    [Fact]
    public void CreateConfig_TreatsMissingSectionsAsEmptyAndKeepsFallbackUiSettings()
    {
        var fallback = new GestureUiSettings
        {
            Appearance = new AppearanceUiSettings { Theme = GestureConfigContract.AppearanceThemes.Light }
        };

        var config = ConfigurationCoordinator.CreateConfig("""{"type":"save-rules"}""", fallback);

        Assert.Empty(config.Rules);
        Assert.Empty(config.Actions);
        Assert.Empty(config.Applications);
        Assert.Empty(config.Categories);
        Assert.Empty(config.EdgeActions);
        Assert.Same(fallback, config.UiSettings);
    }

    [Fact]
    public void CreateConfig_UsesDefaultUiSettingsWhenTheMessageAndFallbackAreMissing()
    {
        var config = ConfigurationCoordinator.CreateConfig("""{"type":"save-rules"}""", null);

        Assert.NotNull(config.UiSettings);
        Assert.NotNull(config.UiSettings.AppBehavior);
    }

    [Fact]
    public void CreateConfig_KeepsExistingExtensionDisabledListWhenTheMessageOmitsIt()
    {
        var fallback = new GestureUiSettings
        {
            Extensions = new ExtensionsUiSettings { Disabled = ["test.extension"] }
        };

        var config = ConfigurationCoordinator.CreateConfig(
            """{"type":"save-rules","uiSettings":{"appearance":{"theme":"dark"}}}""",
            fallback);

        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, config.UiSettings.Appearance.Theme);
        Assert.Equal(["test.extension"], config.UiSettings.Extensions.Disabled);
    }

    [Fact]
    public void CreateConfig_UsesMessageExtensionDisabledListWhenPresent()
    {
        var fallback = new GestureUiSettings
        {
            Extensions = new ExtensionsUiSettings { Disabled = ["test.extension"] }
        };

        var config = ConfigurationCoordinator.CreateConfig(
            """{"type":"save-rules","uiSettings":{"extensions":{"disabled":[]}}}""",
            fallback);

        Assert.Empty(config.UiSettings.Extensions.Disabled);
    }

    [Fact]
    public void CreateConfig_KeepsHostTaskbarHiddenStateWhenEditorSendsExtensions()
    {
        var fallback = new GestureUiSettings
        {
            Extensions = new ExtensionsUiSettings
            {
                Disabled = ["test.extension"],
                TaskbarHidden = true
            }
        };

        var config = ConfigurationCoordinator.CreateConfig(
            """{"type":"save-rules","uiSettings":{"extensions":{"disabled":[]}}}""",
            fallback);

        Assert.Empty(config.UiSettings.Extensions.Disabled);
        Assert.True(config.UiSettings.Extensions.TaskbarHidden);
    }

    [Fact]
    public void CreateConfig_KeepsHostTaskbarHiddenStateWhenEditorOmitsExtensions()
    {
        var fallback = new GestureUiSettings
        {
            Extensions = new ExtensionsUiSettings
            {
                Disabled = ["test.extension"],
                TaskbarHidden = true
            }
        };

        var config = ConfigurationCoordinator.CreateConfig(
            """{"type":"save-rules","uiSettings":{"appearance":{"theme":"dark"}}}""",
            fallback);

        Assert.Equal(["test.extension"], config.UiSettings.Extensions.Disabled);
        Assert.True(config.UiSettings.Extensions.TaskbarHidden);
    }
}
