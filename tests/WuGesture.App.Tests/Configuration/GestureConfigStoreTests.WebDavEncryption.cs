using System.Text.Json;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigStoreTests
{
    [Fact]
    public void SaveAndLoad_EncryptsWebDavPasswordAndRestoresPlaintext()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Address = "https://dav.example.com";
        config.UiSettings.WebDav.UserName = "wu";
        config.UiSettings.WebDav.Password = "dav-secret";
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;
        config.UiSettings.WebDav.EncryptionPassword = "enc-secret";

        store.SaveAndLoad(config);

        var persisted = File.ReadAllText(path);
        Assert.DoesNotContain("dav-secret", persisted);
        Assert.DoesNotContain("enc-secret", persisted);
        using (var document = JsonDocument.Parse(persisted))
        {
            var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
            Assert.True(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
            Assert.StartsWith(WebDavPasswordProtector.CipherPrefix, webDav.GetProperty("password").GetString());
            Assert.NotEqual("", webDav.GetProperty("encryptionKeyProtected").GetString());
            Assert.False(webDav.TryGetProperty("encryptionPassword", out _));
        }

        var loaded = store.LoadOrCreate();

        Assert.Equal("dav-secret", loaded.Config.UiSettings.WebDav.Password);
        Assert.True(loaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled);
        Assert.NotEqual("", loaded.Config.UiSettings.WebDav.EncryptionKeyProtected);
        Assert.Equal("", loaded.Config.UiSettings.WebDav.EncryptionPassword);
    }

    [Fact]
    public void SaveAndLoad_DisablingEncryptionRestoresPlaintextAndClearsCipherFields()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Password = "dav-secret";
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;
        config.UiSettings.WebDav.EncryptionPassword = "enc-secret";
        store.SaveAndLoad(config);

        var loaded = store.LoadOrCreate();
        loaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled = false;
        loaded.Config.UiSettings.WebDav.EncryptionPassword = "";
        store.SaveAndLoad(loaded.Config);

        var persisted = File.ReadAllText(path);
        Assert.Contains("dav-secret", persisted);
        using (var document = JsonDocument.Parse(persisted))
        {
            var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
            Assert.False(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
            Assert.Equal("dav-secret", webDav.GetProperty("password").GetString());
            Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
            Assert.False(webDav.TryGetProperty("encryptionPassword", out _));
        }

        var reloaded = store.LoadOrCreate();
        Assert.Equal("dav-secret", reloaded.Config.UiSettings.WebDav.Password);
        Assert.False(reloaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled);
    }

    [Fact]
    public void SaveAndLoad_EncryptionEnabledWithoutKeyFallsBackToPlaintext()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "wugesture.settings.json");
        var store = new GestureConfigStore(path);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Password = "dav-secret";
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;

        var loaded = store.SaveAndLoad(config);

        Assert.False(loaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
        Assert.Equal("dav-secret", webDav.GetProperty("password").GetString());
        Assert.False(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
        Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
    }
}
