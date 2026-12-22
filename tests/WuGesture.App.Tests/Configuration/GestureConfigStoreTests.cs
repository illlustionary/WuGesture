using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureConfigStoreTests
{
    [Fact]
    public void DefaultConfig_ContainsOnlyGlobalRulesWithoutApplicationsOrCategories()
    {
        var config = DefaultGestureConfig.Create();

        Assert.Empty(config.Applications);
        Assert.Empty(config.Categories);
        Assert.All(config.Rules, rule => Assert.Equal(GestureConfigContract.Scopes.Global, rule.Scope));
        Assert.DoesNotContain(config.Rules, rule => rule.ActionName is "剪切板" or "翻译");
    }

    [Fact]
    public void LoadOrCreate_BackupsAndMigratesLegacyConfig()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        const string legacyJson = "{\"rules\":[{\"actionName\":\"保留的手势\"}],\"uiSettings\":{\"gestureHint\":{\"displayDurationMs\":\"invalid\"}}}";
        File.WriteAllText(path, legacyJson);

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        Assert.Equal(GestureConfigContract.Schema.CurrentVersion, loaded.Config.SchemaVersion);
        Assert.Equal("保留的手势", loaded.Config.Rules[0].ActionName);
        Assert.Equal(300, loaded.Config.UiSettings.GestureHint.DisplayDurationMs);
        Assert.Equal(20, loaded.Config.UiSettings.GestureHint.HorizontalPadding);
        Assert.Equal(5, loaded.Config.UiSettings.GestureHint.HeightPercent);
        Assert.True(loaded.Config.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, loaded.Config.UiSettings.GestureHint.CornerRadius);
        Assert.True(loaded.Config.UiSettings.GestureHint.EasterEggEnabled);
        Assert.False(loaded.Config.UiSettings.GestureHint.EasterEggSoundEnabled);
        Assert.True(loaded.Config.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(20, loaded.Config.UiSettings.LevelOsd.Volume.CornerRadius);
        Assert.True(loaded.Config.UiSettings.LevelOsd.Volume.AutoWidth);
        Assert.Equal(100, loaded.Config.UiSettings.LevelOsd.Volume.HeightPercent);
        Assert.Null(loaded.Config.UiSettings.LevelOsd.Volume.LegacyAutoSize);
        Assert.True(loaded.Config.UiSettings.LevelOsd.Brightness.CornerRadiusFollowPreset);
        Assert.Equal(20, loaded.Config.UiSettings.LevelOsd.Brightness.CornerRadius);
        Assert.True(loaded.Config.UiSettings.LevelOsd.Brightness.AutoWidth);
        Assert.Equal(100, loaded.Config.UiSettings.LevelOsd.Brightness.HeightPercent);
        Assert.Null(loaded.Config.UiSettings.LevelOsd.Brightness.LegacyAutoSize);
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, loaded.Config.UiSettings.Appearance.UiStyle);
        var backups = Directory.GetFiles(directory.Path, "wugesture.settings.backup-*.json");
        Assert.Single(backups);
        Assert.Equal(legacyJson, File.ReadAllText(backups[0]));

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(
            GestureConfigContract.Schema.CurrentVersion,
            document.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public void LoadOrCreate_MigratesLegacyLevelOsdAutoSizeToAutoWidthAndDropsHeight()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"rules\":[{\"actionName\":\"保留的手势\"}],\"uiSettings\":{\"levelOsd\":{\"volume\":{\"width\":333,\"height\":240,\"autoSize\":false},\"brightness\":{\"autoSize\":true}}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var volume = loaded.Config.UiSettings.LevelOsd.Volume;
        Assert.False(volume.AutoWidth);
        Assert.Equal(333, volume.Width);
        Assert.Equal(100, volume.HeightPercent);
        Assert.Null(volume.LegacyAutoSize);
        var brightness = loaded.Config.UiSettings.LevelOsd.Brightness;
        Assert.True(brightness.AutoWidth);
        Assert.Equal(100, brightness.HeightPercent);
        Assert.Null(brightness.LegacyAutoSize);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var persistedVolume = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("levelOsd")
            .GetProperty("volume");
        Assert.False(persistedVolume.GetProperty("autoWidth").GetBoolean());
        Assert.Equal(100, persistedVolume.GetProperty("heightPercent").GetInt32());
        Assert.False(persistedVolume.TryGetProperty("autoSize", out _));
        Assert.False(persistedVolume.TryGetProperty("height", out _));
    }

    [Fact]
    public void LoadOrCreate_DefaultsMissingUiStyleAndPreservesConfiguredStyle()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        File.WriteAllText(
            legacyPath,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appearance\":{\"theme\":\"dark\"}}}");

        var legacy = new GestureConfigStore(legacyPath).LoadOrCreate();

        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, legacy.Config.UiSettings.Appearance.Theme);
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, legacy.Config.UiSettings.Appearance.UiStyle);
        Assert.Equal(GestureConfigContract.IconVariants.Default, legacy.Config.UiSettings.Appearance.IconVariant);

        var customPath = Path.Combine(directory.Path, "custom.json");
        File.WriteAllText(
            customPath,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appearance\":{\"uiStyle\":\"fluent\",\"iconVariant\":\"filled\"}}}");
        var store = new GestureConfigStore(customPath);

        var loaded = store.LoadOrCreate();
        Assert.Equal("fluent", loaded.Config.UiSettings.Appearance.UiStyle);
        Assert.Equal(GestureConfigContract.IconVariants.Filled, loaded.Config.UiSettings.Appearance.IconVariant);

        store.Save(loaded.Config);
        var reloaded = store.LoadOrCreate();
        Assert.Equal("fluent", reloaded.Config.UiSettings.Appearance.UiStyle);
        Assert.Equal(GestureConfigContract.IconVariants.Filled, reloaded.Config.UiSettings.Appearance.IconVariant);
    }

    [Fact]
    public void LoadOrCreate_DefaultsLegacyExcludedApplicationsToDisableGesturesAndKeepsSwitches()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appBehavior\":{\"excludedApplications\":[{\"name\":\"notepad\",\"path\":\"C:\\\\Windows\\\\notepad.exe\",\"disableEdgeActions\":true},{\"name\":\"code\",\"disableEdgeActions\":false}]}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var applications = loaded.Config.UiSettings.AppBehavior.ExcludedApplications;
        Assert.Equal(2, applications.Count);
        // 旧配置缺少 disableGestures 时保持原有行为：仍然禁用手势。
        Assert.True(applications[0].DisableGestures);
        Assert.True(applications[0].DisableEdgeActions);
        Assert.True(applications[1].DisableGestures);
        Assert.False(applications[1].DisableEdgeActions);

        var store = new GestureConfigStore(path);
        store.Save(loaded.Config);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var persisted = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appBehavior")
            .GetProperty("excludedApplications");
        Assert.True(persisted[0].GetProperty("disableGestures").GetBoolean());
        Assert.True(persisted[0].GetProperty("disableEdgeActions").GetBoolean());
        Assert.True(persisted[1].GetProperty("disableGestures").GetBoolean());
        Assert.False(persisted[1].GetProperty("disableEdgeActions").GetBoolean());
    }

    [Fact]
    public void LoadOrCreate_PreservesExplicitlyEnabledGesturesOnExcludedApplication()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appBehavior\":{\"excludedApplications\":[{\"name\":\"notepad\",\"disableGestures\":false,\"disableEdgeActions\":true}]}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var application = Assert.Single(loaded.Config.UiSettings.AppBehavior.ExcludedApplications);
        Assert.False(application.DisableGestures);
        Assert.True(application.DisableEdgeActions);
    }

    [Fact]
    public void LoadOrCreate_MigratesLegacyRunAsAdministratorToStartMode()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appBehavior\":{\"runAsAdministrator\":true}}}");

        var store = new GestureConfigStore(path);
        var loaded = store.LoadOrCreate();

        Assert.Equal(
            GestureConfigContract.AppStartModes.Admin,
            loaded.Config.UiSettings.AppBehavior.StartMode);

        // The legacy flag must disappear from the rewritten file so it cannot override the new field.
        store.Save(loaded.Config);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var appBehavior = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("appBehavior");
        Assert.Equal(
            GestureConfigContract.AppStartModes.Admin,
            appBehavior.GetProperty("startMode").GetString());
        Assert.False(appBehavior.TryGetProperty("runAsAdministrator", out _));
    }

    [Fact]
    public void LoadOrCreate_PrefersExplicitStartModeOverLegacyRunAsAdministrator()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"appBehavior\":{\"runAsAdministrator\":true,\"startMode\":\"skip-uac\"}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        Assert.Equal(
            GestureConfigContract.AppStartModes.SkipUac,
            loaded.Config.UiSettings.AppBehavior.StartMode);
    }

    [Fact]
    public void LoadOrCreate_BackupsCorruptConfigAndWritesCurrentDefaults()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        const string corruptJson = "{\"schemaVersion\":1";
        File.WriteAllText(path, corruptJson);

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        Assert.Equal(GestureConfigContract.Schema.CurrentVersion, loaded.Config.SchemaVersion);
        var backups = Directory.GetFiles(directory.Path, "wugesture.settings.backup-*.json");
        Assert.Single(backups);
        Assert.Equal(corruptJson, File.ReadAllText(backups[0]));
    }

    [Fact]
    public void LoadOrCreate_RejectsFutureConfigWithoutChangingIt()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        const string futureJson = "{\"schemaVersion\":2,\"rules\":[]}";
        File.WriteAllText(path, futureJson);

        var exception = Assert.Throws<GestureConfigLoadException>(() => new GestureConfigStore(path).LoadOrCreate());

        Assert.Contains("高于当前支持版本", exception.Message);
        Assert.Equal(futureJson, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(directory.Path, "wugesture.settings.backup-*.json"));
    }

    [Fact]
    public void LoadOrCreate_PreservesCurrentConfigWithoutCreatingABackup()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.Rules[0].ActionName = "保留的手势";
        store.SaveAndLoad(config);

        var loaded = store.LoadOrCreate();

        Assert.Equal("保留的手势", loaded.Config.Rules[0].ActionName);
        Assert.Empty(Directory.GetFiles(directory.Path, "wugesture.settings.backup-*.json"));
    }

    [Fact]
    public void SaveAndLoad_PersistsCurrentSchemaVersion()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);

        store.SaveAndLoad(DefaultGestureConfig.Create());

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(
            GestureConfigContract.Schema.CurrentVersion,
            document.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public void SaveAndLoad_RoundTripsOnboardingCompletion()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.Onboarding.WelcomeCompleted = true;

        store.SaveAndLoad(config);
        var loaded = store.LoadOrCreate();

        Assert.True(loaded.Config.UiSettings.Onboarding.WelcomeCompleted);
    }

    [Fact]
    public void SaveAndLoad_DefaultEasterEggSoundDisabled_AndRoundTripsUserEnabled()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);

        var defaults = DefaultGestureConfig.Create();
        Assert.False(defaults.UiSettings.GestureHint.EasterEggSoundEnabled);
        store.SaveAndLoad(defaults);
        Assert.False(store.LoadOrCreate().Config.UiSettings.GestureHint.EasterEggSoundEnabled);

        defaults.UiSettings.GestureHint.EasterEggSoundEnabled = true;
        store.SaveAndLoad(defaults);
        var loaded = store.LoadOrCreate().Config;

        Assert.True(loaded.UiSettings.GestureHint.EasterEggEnabled);
        Assert.True(loaded.UiSettings.GestureHint.EasterEggSoundEnabled);
    }

    [Fact]
    public void SaveAndLoad_DefaultHideTitleBarFalse_AndRoundTripsUserEnabled()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);

        var defaults = DefaultGestureConfig.Create();
        Assert.False(defaults.UiSettings.Appearance.HideTitleBar);
        store.SaveAndLoad(defaults);
        Assert.False(store.LoadOrCreate().Config.UiSettings.Appearance.HideTitleBar);

        defaults.UiSettings.Appearance.HideTitleBar = true;
        store.SaveAndLoad(defaults);
        var loaded = store.LoadOrCreate().Config;
        Assert.True(loaded.UiSettings.Appearance.HideTitleBar);

        // 旧配置缺少 hideTitleBar 字段时保持 false（显示标题栏）。
        var legacyPath = Path.Combine(directory.Path, "legacy-hide-title-bar.json");
        File.WriteAllText(legacyPath, "{\"uiSettings\":{\"appearance\":{\"theme\":\"dark\"}}}");
        var legacy = new GestureConfigStore(legacyPath).LoadOrCreate();
        Assert.False(legacy.Config.UiSettings.Appearance.HideTitleBar);
        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, legacy.Config.UiSettings.Appearance.Theme);
    }

    [Fact]
    public void LoadOrCreate_DefaultsOnboardingToIncompleteWhenFieldIsMissing()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(path, "{\"schemaVersion\":1,\"rules\":[{\"actionName\":\"保留的手势\"}]}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        Assert.False(loaded.Config.UiSettings.Onboarding.WelcomeCompleted);
    }

    [Fact]
    public void Save_LeavesNoTemporaryFileBehindAndRewritesInPlace()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);

        store.Save(DefaultGestureConfig.Create());
        var firstWrite = File.ReadAllText(path);

        var changed = DefaultGestureConfig.Create();
        changed.Rules[0].ActionName = "rewritten-rule";
        store.Save(changed);

        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));
        Assert.Single(Directory.GetFiles(directory.Path, "wugesture.settings.json"));
        Assert.NotEqual(firstWrite, File.ReadAllText(path));
        Assert.Contains("rewritten-rule", File.ReadAllText(path));
    }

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
