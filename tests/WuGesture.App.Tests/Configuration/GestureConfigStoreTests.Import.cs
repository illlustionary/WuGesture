using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigStoreTests
{
    [Fact]
    public void LoadOrCreate_PromotesInlineActionsWithoutLeakingDefaultActions()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            """
            {
              "schemaVersion": 1,
              "rules": [
                {
                  "scope": "global",
                  "mouseButton": "right",
                  "modifierButtons": [],
                  "pattern": ["Left"],
                  "wheelModifier": "",
                  "executeOnWheel": false,
                  "actionName": "自定义",
                  "action": { "type": "hotkey", "keys": ["Alt", "Left"], "operation": "", "amount": 5, "path": "", "arguments": [] }
                }
              ],
              "applications": [],
              "categories": [],
              "edgeActions": []
            }
            """);

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var action = Assert.Single(loaded.Config.Actions);
        Assert.Equal("自定义", action.Name);
        Assert.Equal(["Alt", "Left"], action.Keys);
        Assert.Equal(action.Id, loaded.Config.Rules[0].ActionId);
        Assert.Empty(loaded.Config.EdgeActions);
    }

    [Fact]
    public void SaveJsonAndLoad_PromotesImportedInlineActions()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        store.SaveAndLoad(DefaultGestureConfig.Create());

        var loaded = store.SaveJsonAndLoad(
            """
            {
              "rules": [
                {
                  "pattern": ["Left"],
                  "actionName": "导入的动作",
                  "action": { "type": "hotkey", "keys": ["Ctrl", "C"] }
                }
              ],
              "edgeActions": []
            }
            """);

        var action = Assert.Single(loaded.Config.Actions);
        Assert.Equal("导入的动作", action.Name);
        Assert.Equal(loaded.Config.Rules[0].ActionId, action.Id);
        Assert.Equal(["Ctrl", "C"], action.Keys);
    }

    [Fact]
    public void Save_KeepsThePreviousConfigWhenTheContentIsInvalid()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        store.Save(DefaultGestureConfig.Create());
        var original = File.ReadAllText(path);

        var invalid = DefaultGestureConfig.Create();
        invalid.SchemaVersion = GestureConfigContract.Schema.CurrentVersion - 1;

        Assert.Throws<InvalidOperationException>(() => store.Save(invalid));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));
    }

    [Fact]
    public void SaveJsonAndLoad_MigratesLegacyImport()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        store.SaveAndLoad(DefaultGestureConfig.Create());
        var loaded = store.SaveJsonAndLoad("{\"rules\":[{\"actionName\":\"导入的手势\"}]}");

        Assert.Equal(GestureConfigContract.Schema.CurrentVersion, loaded.Config.SchemaVersion);
        Assert.Equal("导入的手势", loaded.Config.Rules[0].ActionName);
        Assert.Empty(Directory.GetFiles(directory.Path, "wugesture.settings.backup-*.json"));
    }

    [Fact]
    public void SaveJsonAndLoad_RejectsFutureImportWithoutTouchingLocalConfig()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        store.SaveAndLoad(DefaultGestureConfig.Create());
        var originalJson = File.ReadAllText(path);

        Assert.Throws<InvalidOperationException>(() => store.SaveJsonAndLoad("{\"schemaVersion\":2}"));

        Assert.Equal(originalJson, File.ReadAllText(path));
    }

    [Fact]
    public void SaveAndLoad_RoundTripsExtensionActionsThroughSaveLoadAndImport()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.Rules.Add(TestData.Rule(
            ["Left"],
            TestData.Extension("test.extension", "hide"),
            actionName: "隐藏任务栏"));
        config.UiSettings.Extensions.Disabled = [" test.extension ", "test.extension", "other.extension"];

        store.SaveAndLoad(config);

        var reloaded = store.LoadOrCreate();
        var rule = reloaded.Config.Rules.Single(item => item.ActionName == "隐藏任务栏");
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, rule.Action.Type);
        Assert.Equal("test.extension", rule.Action.ExtensionId);
        Assert.Equal("hide", rule.Action.ExtensionActionId);
        Assert.True(GestureConfigMapper.ToAction(rule.Action) is ExtensionAction);

        var libraryEntry = Assert.Single(reloaded.Config.Actions, action => action.Id == rule.ActionId);
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, libraryEntry.Type);
        Assert.Equal("test.extension", libraryEntry.ExtensionId);
        Assert.Equal("hide", libraryEntry.ExtensionActionId);
        Assert.Equal(["test.extension", "other.extension"], reloaded.Config.UiSettings.Extensions.Disabled);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var persistedAction = document.RootElement
            .GetProperty("rules")
            .EnumerateArray()
            .Single(item => item.GetProperty("actionName").GetString() == "隐藏任务栏")
            .GetProperty("action");
        Assert.Equal("extension", persistedAction.GetProperty("type").GetString());
        Assert.Equal("test.extension", persistedAction.GetProperty("extensionId").GetString());
        Assert.Equal("hide", persistedAction.GetProperty("extensionActionId").GetString());
        var persistedDisabled = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("extensions")
            .GetProperty("disabled");
        Assert.Equal(
            new[] { "test.extension", "other.extension" },
            persistedDisabled.EnumerateArray().Select(item => item.GetString() ?? ""));

        // 导入与 WebDAV 恢复都走 SaveJsonAndLoad，导出文件同样需要保留扩展动作与禁用列表。
        var importedPath = Path.Combine(directory.Path, "imported.settings.json");
        var importedStore = new GestureConfigStore(importedPath);
        var exportedJson = ConfigurationCoordinator.BuildExportDocument(File.ReadAllText(path));
        var imported = importedStore.SaveJsonAndLoad(exportedJson);

        var importedRule = imported.Config.Rules.Single(item => item.ActionName == "隐藏任务栏");
        Assert.Equal("test.extension", importedRule.Action.ExtensionId);
        Assert.Equal("hide", importedRule.Action.ExtensionActionId);
        Assert.Equal(["test.extension", "other.extension"], imported.Config.UiSettings.Extensions.Disabled);
    }

    [Fact]
    public void LoadOrCreate_DefaultsMissingExtensionDisabledListToAllEnabled()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"rules\":[{\"actionName\":\"保留的手势\"}],\"uiSettings\":{\"appearance\":{\"theme\":\"dark\"}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        Assert.NotNull(loaded.Config.UiSettings.Extensions);
        Assert.Empty(loaded.Config.UiSettings.Extensions.Disabled);
    }
}
