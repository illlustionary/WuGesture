using System.Text.Json;

namespace WuGesture.App.Tests;

public sealed partial class WebViewRulesPayloadFactoryTests
{
    [Fact]
    public void Create_IncludesWebDavPasswordEncryptionStateButNotProtectedSecrets()
    {
        using (var defaultDocument = JsonDocument.Parse(
            WebViewRulesPayloadFactory.Create(TestData.Loaded(DefaultGestureConfig.Create()))))
        {
            var defaultWebDav = defaultDocument.RootElement
                .GetProperty("uiSettings")
                .GetProperty("webDav");
            Assert.False(defaultWebDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
        }

        var config = DefaultGestureConfig.Create();
        config.UiSettings.WebDav.Address = "https://dav.example.com/";
        config.UiSettings.WebDav.UserName = "wu";
        config.UiSettings.WebDav.Password = "dav-secret";
        config.UiSettings.WebDav.PasswordEncryptionEnabled = true;
        config.UiSettings.WebDav.EncryptionPassword = "enc-key";
        config.UiSettings.WebDav.EncryptionKeyProtected = WebDavPasswordProtector.ProtectKey("enc-key");

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));
        var webDav = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("webDav");

        Assert.Equal("https://dav.example.com/", webDav.GetProperty("address").GetString());
        Assert.Equal("wu", webDav.GetProperty("userName").GetString());
        Assert.Equal("dav-secret", webDav.GetProperty("password").GetString());
        Assert.True(webDav.GetProperty("passwordEncryptionEnabled").GetBoolean());
        Assert.False(webDav.TryGetProperty("encryptionPassword", out _));
        Assert.False(webDav.TryGetProperty("encryptionKeyProtected", out _));
    }
}
