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
