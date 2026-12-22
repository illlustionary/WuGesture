using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class ConfigurationCoordinatorTests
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
    public void BuildExportDocument_RemovesTheWebDavPassword()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "uiSettings": {
                "webDav": { "address": "https://dav.example.com/", "userName": "wu", "password": "secret" },
                "update": { "checkForUpdates": true }
              }
            }
            """;

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
        Assert.Equal("", webDav.GetProperty("password").GetString());
        Assert.Equal("wu", webDav.GetProperty("userName").GetString());
        Assert.True(document.RootElement.GetProperty("uiSettings").GetProperty("update").GetProperty("checkForUpdates").GetBoolean());
    }

    [Fact]
    public void BuildExportDocument_RemovesWindowState()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "rules": [],
              "windowState": { "bounds": { "x": 1, "y": 2, "width": 1280, "height": 720 }, "maximized": true },
              "customField": "kept"
            }
            """;

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        Assert.False(document.RootElement.TryGetProperty("windowState", out _));
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("kept", document.RootElement.GetProperty("customField").GetString());
    }

    [Fact]
    public void BuildExportDocument_LeavesMalformedJsonUntouched()
    {
        const string json = "{not json";

        Assert.Equal(json, ConfigurationCoordinator.BuildExportDocument(json));
    }

    [Fact]
    public void Save_InvalidJson_ReportsFailureAndLeavesDiskUntouched()
    {
        using var harness = new CoordinatorHarness();

        harness.Coordinator.Save("{not json");

        var result = Assert.Single(harness.ConfigResults);
        Assert.False(result.Success);
        Assert.Equal("save", result.Operation);
        Assert.StartsWith("保存配置失败：", result.Message);
        Assert.Equal(0, harness.ApplyCount);
        Assert.Equal(0, harness.RulesPostCount);
        Assert.False(File.Exists(harness.ConfigPath));
    }

    [Fact]
    public void Save_ValidJson_PersistsConfigAndReportsSuccessAfterWriteCompletes()
    {
        using var harness = new CoordinatorHarness();
        const string json = """
            {
              "type": "save-rules",
              "rules": [
                {
                  "scope": "global",
                  "mouseButton": "right",
                  "pattern": ["Left"],
                  "actionName": "保存后的手势",
                  "action": { "type": "hotkey", "keys": ["Alt", "Left"], "operation": "", "amount": 5, "path": "", "arguments": [] }
                }
              ]
            }
            """;

        harness.Coordinator.Save(json);

        var result = harness.WaitForConfigResult();
        Assert.True(result.Success);
        Assert.Equal("save", result.Operation);
        Assert.Equal("配置已保存。", result.Message);
        Assert.Equal(1, harness.ApplyCount);
        using var document = JsonDocument.Parse(File.ReadAllText(harness.ConfigPath));
        Assert.Equal("保存后的手势", document.RootElement.GetProperty("rules")[0].GetProperty("actionName").GetString());
    }

    [Fact]
    public void Reload_ConfigFromNewerSchema_ReportsFailure()
    {
        using var harness = new CoordinatorHarness();
        File.WriteAllText(harness.ConfigPath, """{"schemaVersion":99,"rules":[]}""");

        harness.Coordinator.Reload();

        var result = Assert.Single(harness.ConfigResults);
        Assert.False(result.Success);
        Assert.Equal("reload", result.Operation);
        Assert.StartsWith("重新加载本地配置失败：", result.Message);
        Assert.Equal(0, harness.ApplyCount);
        Assert.Equal(0, harness.RulesPostCount);
    }

    [Fact]
    public void Export_InvalidJson_ReportsFailureBeforeOpeningDialog()
    {
        using var harness = new CoordinatorHarness();

        harness.Coordinator.Export("{not json");

        var result = Assert.Single(harness.ConfigResults);
        Assert.False(result.Success);
        Assert.Equal("export", result.Operation);
        Assert.StartsWith("导出配置失败：", result.Message);
        Assert.Equal(0, harness.ApplyCount);
    }

    [Fact]
    public void RestoreFromWebDav_InvalidJson_ReportsFailure()
    {
        using var harness = new CoordinatorHarness();

        harness.Coordinator.RestoreFromWebDav("{not json");

        var result = Assert.Single(harness.WebDavResults);
        Assert.False(result.Success);
        Assert.Equal("restore", result.Operation);
        Assert.StartsWith("从 WebDAV 恢复配置失败：", result.Message);
    }

    [Fact]
    public void SaveToWebDav_InvalidJson_ReportsLocalSaveFailure()
    {
        using var harness = new CoordinatorHarness();

        harness.Coordinator.SaveToWebDav("{not json");

        var result = Assert.Single(harness.WebDavResults);
        Assert.False(result.Success);
        Assert.Equal("save", result.Operation);
        Assert.StartsWith("备份到 WebDAV 失败：", result.Message);
        Assert.Equal(0, harness.ApplyCount);
        Assert.False(File.Exists(harness.ConfigPath));
    }

    private sealed class CoordinatorHarness : IDisposable
    {
        private readonly TemporaryDirectory directory = new();
        private readonly List<(bool Success, string Message, string Operation)> configResults = [];
        private readonly List<(string Operation, bool Success, string Message)> webDavResults = [];

        public CoordinatorHarness()
        {
            ConfigPath = Path.Combine(directory.Path, "wugesture.settings.json");
            Coordinator = new ConfigurationCoordinator(
                getConfig: () => null,
                applyConfig: _ => ApplyCount++,
                postRules: () => RulesPostCount++,
                postConfigResult: (success, message, operation) =>
                {
                    lock (configResults)
                    {
                        configResults.Add((success, message, operation));
                    }
                },
                postWebDavResult: (operation, success, message) =>
                {
                    lock (webDavResults)
                    {
                        webDavResults.Add((operation, success, message));
                    }
                },
                getDialogOwner: () => null,
                dispatch: action => action(),
                configStore: new GestureConfigStore(ConfigPath));
        }

        public string ConfigPath { get; }

        public ConfigurationCoordinator Coordinator { get; }

        public int ApplyCount { get; private set; }

        public int RulesPostCount { get; private set; }

        public IReadOnlyList<(bool Success, string Message, string Operation)> ConfigResults
        {
            get
            {
                lock (configResults)
                {
                    return [.. configResults];
                }
            }
        }

        public IReadOnlyList<(string Operation, bool Success, string Message)> WebDavResults
        {
            get
            {
                lock (webDavResults)
                {
                    return [.. webDavResults];
                }
            }
        }

        public (bool Success, string Message, string Operation) WaitForConfigResult()
        {
            var deadline = Environment.TickCount64 + 5000;
            while (Environment.TickCount64 < deadline)
            {
                lock (configResults)
                {
                    if (configResults.Count > 0)
                    {
                        return configResults[0];
                    }
                }

                Thread.Sleep(10);
            }

            throw new TimeoutException("Timed out waiting for the configuration write to complete.");
        }

        public void Dispose()
        {
            Coordinator.Dispose();
            directory.Dispose();
        }
    }
}
