using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigStoreTests
{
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
}
