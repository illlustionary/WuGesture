using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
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
}
