using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigStoreTests
{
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
    public void LoadOrCreate_MigratesLegacyDefaultShadowToCssBoxShadowDefaults()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"levelOsd\":{\"volume\":{\"shadowSize\":8,\"shadowBlur\":8,\"shadowColor\":\"#000000\"}}}}");

        var store = new GestureConfigStore(path);
        var loaded = store.LoadOrCreate();

        var volume = loaded.Config.UiSettings.LevelOsd.Volume;
        Assert.Equal(0, volume.ShadowSpread);
        Assert.Equal(29, volume.ShadowBlur);
        Assert.Equal(20, volume.ShadowOpacity);
        Assert.Equal(0, volume.ShadowOffsetX);
        Assert.Equal(7, volume.ShadowOffsetY);
        Assert.Equal("#64646F", volume.ShadowColor);
        Assert.True(loaded.Config.UiSettings.LevelOsd.ShareConfig);
        Assert.Equal(29, loaded.Config.UiSettings.LevelOsd.Brightness.ShadowBlur);

        store.Save(loaded.Config);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var savedVolume = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("levelOsd")
            .GetProperty("volume");
        Assert.False(savedVolume.TryGetProperty("shadowSize", out _));
        Assert.Equal(0, savedVolume.GetProperty("shadowSpread").GetInt32());
        Assert.Equal(29, savedVolume.GetProperty("shadowBlur").GetInt32());
        Assert.Equal(20, savedVolume.GetProperty("shadowOpacity").GetInt32());
        Assert.Equal(0, savedVolume.GetProperty("shadowOffsetX").GetInt32());
        Assert.Equal(7, savedVolume.GetProperty("shadowOffsetY").GetInt32());
        Assert.Equal("#64646F", savedVolume.GetProperty("shadowColor").GetString());
    }

    [Fact]
    public void LoadOrCreate_MigratesCustomizedLegacyShadowAndKeepsZeroSizeDisabled()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"levelOsd\":{\"shareConfig\":false," +
            "\"volume\":{\"shadowSize\":12,\"shadowBlur\":16,\"shadowColor\":\"#112233\"}," +
            "\"brightness\":{\"shadowSize\":0,\"shadowBlur\":8,\"shadowColor\":\"#222222\"}}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var levelOsd = loaded.Config.UiSettings.LevelOsd;
        Assert.False(levelOsd.ShareConfig);
        var volume = levelOsd.Volume;
        Assert.Equal(12, volume.ShadowSpread);
        Assert.Equal(16, volume.ShadowBlur);
        Assert.Equal(20, volume.ShadowOpacity);
        Assert.Equal(0, volume.ShadowOffsetX);
        Assert.Equal(7, volume.ShadowOffsetY);
        Assert.Equal("#112233", volume.ShadowColor);

        var brightness = levelOsd.Brightness;
        Assert.Equal(0, brightness.ShadowSpread);
        Assert.Equal(8, brightness.ShadowBlur);
        Assert.Equal(0, brightness.ShadowOpacity);
        Assert.Equal(0, brightness.ShadowOffsetX);
        Assert.Equal(7, brightness.ShadowOffsetY);
        Assert.Equal("#222222", brightness.ShadowColor);
    }

    [Fact]
    public void LoadOrCreate_PreservesExplicitNewShadowFields()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        File.WriteAllText(
            path,
            "{\"schemaVersion\":1,\"uiSettings\":{\"levelOsd\":{\"volume\":{\"shadowSpread\":5," +
            "\"shadowBlur\":10,\"shadowOpacity\":30,\"shadowOffsetX\":-4,\"shadowOffsetY\":6," +
            "\"shadowColor\":\"#123456\"}}}}");

        var loaded = new GestureConfigStore(path).LoadOrCreate();

        var volume = loaded.Config.UiSettings.LevelOsd.Volume;
        Assert.Equal(5, volume.ShadowSpread);
        Assert.Equal(10, volume.ShadowBlur);
        Assert.Equal(30, volume.ShadowOpacity);
        Assert.Equal(-4, volume.ShadowOffsetX);
        Assert.Equal(6, volume.ShadowOffsetY);
        Assert.Equal("#123456", volume.ShadowColor);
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
}
