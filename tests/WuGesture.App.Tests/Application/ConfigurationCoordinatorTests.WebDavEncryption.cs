using System.Text.Json;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
    private static string BuildEncryptedExportJson(
        string directoryPath,
        string encryptionPassword,
        string webDavPassword)
    {
        var sourcePath = Path.Combine(directoryPath, "source.settings.json");
        var store = new GestureConfigStore(sourcePath);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Address = "https://dav.example.com/";
        config.UiSettings.WebDav.UserName = "wu";
        config.UiSettings.WebDav.Password = webDavPassword;
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;
        config.UiSettings.WebDav.EncryptionPassword = encryptionPassword;
        store.SaveAndLoad(config);
        return ConfigurationCoordinator.BuildExportDocument(File.ReadAllText(sourcePath));
    }

    [Fact]
    public void BuildExportDocument_KeepsEncryptedWebDavPasswordAndRemovesLocalKey()
    {
        var ciphertext = WebDavPasswordProtector.Encrypt("dav-secret", "enc-key");
        var protectedKey = WebDavPasswordProtector.ProtectKey("enc-key");
        var json = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            uiSettings = new
            {
                webDav = new
                {
                    address = "https://dav.example.com/",
                    password = ciphertext,
                    passwordEncryptionEnabled = true,
                    encryptionKeyProtected = protectedKey,
                    encryptionPassword = "enc-key"
                }
            },
            windowState = new { maximized = true }
        });

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
        Assert.Equal(ciphertext, webDav.GetProperty("password").GetString());
        Assert.True(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
        Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
        Assert.False(webDav.TryGetProperty("encryptionPassword", out _));
        Assert.False(document.RootElement.TryGetProperty("windowState", out _));
    }

    [Fact]
    public void BuildExportDocument_ClearsWebDavPasswordWhenEncryptionEnabledButValueIsPlaintext()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "uiSettings": {
                "webDav": {
                  "password": "dav-secret",
                  "passwordEncryptionEnabled": true,
                  "encryptionKeyProtected": "blob"
                }
              }
            }
            """;

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
        Assert.Equal("", webDav.GetProperty("password").GetString());
        Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
    }

    [Fact]
    public async Task PrepareImportedWebDavJsonAsync_PromptsUntilCorrectPasswordThenRestoresImport()
    {
        using var directory = new TemporaryDirectory();
        var exported = BuildEncryptedExportJson(directory.Path, "enc-key", "dav-secret");
        Assert.DoesNotContain("encryptionKeyProtected", exported);

        var errors = new List<string?>();
        var responses = new Queue<string?>(["wrong", "enc-key"]);
        var result = await ConfigurationCoordinator.PrepareImportedWebDavJsonAsync(
            exported,
            error =>
            {
                errors.Add(error);
                return Task.FromResult(responses.Dequeue());
            });

        Assert.Null(result.Notice);
        Assert.Equal(2, errors.Count);
        Assert.Null(errors[0]);
        Assert.Contains("不正确", errors[1]);
        using (var document = JsonDocument.Parse(result.Json))
        {
            var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
            Assert.True(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
            var protectedKey = webDav.GetProperty("encryptionKeyProtected").GetString();
            Assert.True(WebDavPasswordProtector.TryUnprotectKey(protectedKey!, out var unprotectedKey));
            Assert.Equal("enc-key", unprotectedKey);
            var ciphertext = webDav.GetProperty("password").GetString();
            Assert.True(WebDavPasswordProtector.TryDecrypt(ciphertext!, "enc-key", out var plaintext));
            Assert.Equal("dav-secret", plaintext);
        }

        var importedPath = Path.Combine(directory.Path, "imported.settings.json");
        var loaded = new GestureConfigStore(importedPath).SaveJsonAndLoad(result.Json);
        Assert.Equal("dav-secret", loaded.Config.UiSettings.WebDav.Password);
        Assert.True(loaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled);
        var importedText = File.ReadAllText(importedPath);
        Assert.DoesNotContain("dav-secret", importedText);
        Assert.DoesNotContain("enc-key", importedText);
    }

    [Fact]
    public async Task PrepareImportedWebDavJsonAsync_UsesLocalProtectedKeyWithoutPrompting()
    {
        using var directory = new TemporaryDirectory();
        var sourcePath = Path.Combine(directory.Path, "source.settings.json");
        var store = new GestureConfigStore(sourcePath);
        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Password = "dav-secret";
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;
        config.UiSettings.WebDav.EncryptionPassword = "enc-key";
        store.SaveAndLoad(config);
        var localJson = File.ReadAllText(sourcePath);
        var promptCount = 0;

        var result = await ConfigurationCoordinator.PrepareImportedWebDavJsonAsync(
            localJson,
            _ =>
            {
                promptCount++;
                return Task.FromResult<string?>(null);
            });

        Assert.Equal(0, promptCount);
        Assert.Null(result.Notice);
        Assert.Equal(localJson, result.Json);
    }

    [Fact]
    public async Task PrepareImportedWebDavJsonAsync_CancelClearsPasswordAndDisablesEncryption()
    {
        using var directory = new TemporaryDirectory();
        var exported = BuildEncryptedExportJson(directory.Path, "enc-key", "dav-secret");

        var result = await ConfigurationCoordinator.PrepareImportedWebDavJsonAsync(
            exported,
            _ => Task.FromResult<string?>(null));

        Assert.NotNull(result.Notice);
        using (var document = JsonDocument.Parse(result.Json))
        {
            var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
            Assert.Equal("", webDav.GetProperty("password").GetString());
            Assert.False(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
            Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
        }

        var loaded = new GestureConfigStore(Path.Combine(directory.Path, "imported.settings.json"))
            .SaveJsonAndLoad(result.Json);
        Assert.Equal("", loaded.Config.UiSettings.WebDav.Password);
        Assert.False(loaded.Config.UiSettings.WebDav.PasswordEncryptionEnabled);
    }

    [Fact]
    public void CreateConfig_CarriesOverProtectedEncryptionKeyUnlessANewPasswordIsProvided()
    {
        var fallback = new GestureUiSettings();
        fallback.WebDav.PasswordEncryptionEnabled = true;
        fallback.WebDav.EncryptionKeyProtected = WebDavPasswordProtector.ProtectKey("enc-key");
        const string json = """
            {
              "type": "save-rules",
              "uiSettings": {
                "webDav": {
                  "address": "https://dav.example.com/",
                  "userName": "wu",
                  "password": "dav-secret",
                  "passwordEncryptionEnabled": true,
                  "encryptionPassword": ""
                }
              }
            }
            """;

        var config = ConfigurationCoordinator.CreateConfig(json, fallback);

        Assert.Equal(fallback.WebDav.EncryptionKeyProtected, config.UiSettings.WebDav.EncryptionKeyProtected);
        Assert.Equal("", config.UiSettings.WebDav.EncryptionPassword);

        const string newPasswordJson = """
            {
              "type": "save-rules",
              "uiSettings": {
                "webDav": {
                  "address": "https://dav.example.com/",
                  "password": "dav-secret",
                  "passwordEncryptionEnabled": true,
                  "encryptionPassword": "new-enc-key"
                }
              }
            }
            """;

        var updated = ConfigurationCoordinator.CreateConfig(newPasswordJson, fallback);

        Assert.Equal("", updated.UiSettings.WebDav.EncryptionKeyProtected);
        Assert.Equal("new-enc-key", updated.UiSettings.WebDav.EncryptionPassword);
    }
}
