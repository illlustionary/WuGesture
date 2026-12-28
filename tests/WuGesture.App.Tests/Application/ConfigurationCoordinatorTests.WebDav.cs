using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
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
}
