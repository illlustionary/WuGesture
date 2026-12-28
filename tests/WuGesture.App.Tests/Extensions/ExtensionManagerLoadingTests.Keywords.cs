using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManagerLoadingTests
{
    [Fact]
    public void SetEnabled_UnknownId_ReturnsFalse()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        Assert.False(manager.SetEnabled("missing.extension", enabled: false));
        Assert.False(manager.SetEnabled("missing.extension", enabled: true));
    }

    [Fact]
    public void Load_ManifestKeywords_AreCarriedInSnapshot()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("  自动隐藏  ", "任务栏", "", "任务栏", "TAIL"));
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, json);
        using var manager = env.CreateManager();

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal(["自动隐藏", "任务栏", "TAIL"], snapshot.Keywords);
    }

    [Fact]
    public void Load_InitiallyDisabledExtension_KeepsKeywordsInDisabledSnapshot()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("手势", "任务栏"));
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, json);
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, snapshot.Status);
        Assert.False(snapshot.Enabled);
        Assert.Equal(["手势", "任务栏"], snapshot.Keywords);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Load_ManifestWithoutKeywords_ReturnsEmptyKeywordList()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Empty(snapshot.Keywords);
    }
}
