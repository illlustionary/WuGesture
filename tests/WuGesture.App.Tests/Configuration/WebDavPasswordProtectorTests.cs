using System.Text;
using System.Text.Json.Nodes;

namespace WuGesture.App.Tests;

public sealed class WebDavPasswordProtectorTests
{
    [Fact]
    public void Encrypt_ThenDecrypt_RoundTripsUnicodePlaintext()
    {
        const string plaintext = "dav-密码-secret";

        var payload = WebDavPasswordProtector.Encrypt(plaintext, "enc-key");
        Assert.StartsWith(WebDavPasswordProtector.CipherPrefix, payload);
        Assert.NotEqual(plaintext, payload);
        Assert.DoesNotContain("secret", payload);
        Assert.True(WebDavPasswordProtector.IsEncryptedPayload(payload));
        Assert.True(WebDavPasswordProtector.TryDecrypt(payload, "enc-key", out var decrypted));
        Assert.Equal(plaintext, decrypted);
        Assert.False(WebDavPasswordProtector.TryDecrypt(payload, "other-key", out _));
    }

    [Fact]
    public void Encrypt_UsesFreshSaltAndNonce()
    {
        var first = WebDavPasswordProtector.Encrypt("secret", "enc-key");
        var second = WebDavPasswordProtector.Encrypt("secret", "enc-key");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void TryDecrypt_RejectsMalformedOrTamperedPayloads()
    {
        Assert.False(WebDavPasswordProtector.IsEncryptedPayload("plain"));
        Assert.False(WebDavPasswordProtector.TryDecrypt("plain", "enc-key", out _));
        Assert.False(WebDavPasswordProtector.TryDecrypt(WebDavPasswordProtector.CipherPrefix + "not-base64", "enc-key", out _));
        Assert.False(WebDavPasswordProtector.TryDecrypt(
            WebDavPasswordProtector.CipherPrefix + Convert.ToBase64String(new byte[8]),
            "enc-key",
            out _));

        var payload = WebDavPasswordProtector.Encrypt("secret", "enc-key");
        var blob = Convert.FromBase64String(payload[WebDavPasswordProtector.CipherPrefix.Length..]);
        blob[^1] ^= 0x1;
        var tampered = WebDavPasswordProtector.CipherPrefix + Convert.ToBase64String(blob);
        Assert.False(WebDavPasswordProtector.TryDecrypt(tampered, "enc-key", out _));
    }

    [Fact]
    public void ProtectKey_ThenUnprotectKey_RoundTrips()
    {
        var protectedKey = WebDavPasswordProtector.ProtectKey("enc-密码");

        Assert.NotEqual("enc-密码", protectedKey);
        Assert.True(WebDavPasswordProtector.TryUnprotectKey(protectedKey, out var unprotected));
        Assert.Equal("enc-密码", unprotected);
    }

    [Fact]
    public void TryUnprotectKey_RejectsInvalidProtectedBlob()
    {
        Assert.False(WebDavPasswordProtector.TryUnprotectKey("", out _));
        Assert.False(WebDavPasswordProtector.TryUnprotectKey("not-base64", out _));
        Assert.False(WebDavPasswordProtector.TryUnprotectKey(
            Convert.ToBase64String(Encoding.UTF8.GetBytes("not-dpapi")),
            out _));
    }

    [Fact]
    public void WritePersistence_EncryptsPasswordAndReusesCachedCiphertext()
    {
        var settings = new WebDavUiSettings
        {
            Password = "dav-secret",
            PasswordEncryptionEnabled = true,
            EncryptionPassword = "enc-key"
        };
        WebDavPasswordProtector.PrepareSettings(settings);

        Assert.True(settings.PasswordEncryptionEnabled);
        Assert.Equal("", settings.EncryptionPassword);
        Assert.NotEqual("", settings.EncryptionKeyProtected);

        var node = new JsonObject { ["password"] = settings.Password };
        WebDavPasswordProtector.WritePersistence(settings, node);

        var firstCiphertext = node["password"]!.GetValue<string>();
        Assert.StartsWith(WebDavPasswordProtector.CipherPrefix, firstCiphertext);
        Assert.True(node["passwordEncryptionEnabled"]!.GetValue<bool>());
        Assert.Equal(settings.EncryptionKeyProtected, node["encryptionKeyProtected"]!.GetValue<string>());
        Assert.False(node.ContainsKey("encryptionPassword"));

        var secondNode = new JsonObject { ["password"] = settings.Password };
        WebDavPasswordProtector.WritePersistence(settings, secondNode);
        Assert.Equal(firstCiphertext, secondNode["password"]!.GetValue<string>());

        var loaded = new WebDavUiSettings
        {
            Password = firstCiphertext,
            PasswordEncryptionEnabled = true,
            EncryptionKeyProtected = node["encryptionKeyProtected"]!.GetValue<string>()
        };
        WebDavPasswordProtector.TryUnlockSettings(loaded);
        Assert.Equal("dav-secret", loaded.Password);
        Assert.True(loaded.PasswordEncryptionEnabled);
        Assert.Equal("", loaded.EncryptionPassword);
    }

    [Fact]
    public void PrepareSettings_DisablingEncryptionClearsEncryptionState()
    {
        var settings = new WebDavUiSettings
        {
            Password = "dav-secret",
            PasswordEncryptionEnabled = false,
            EncryptionPassword = "enc-key",
            EncryptionKeyProtected = WebDavPasswordProtector.ProtectKey("enc-key")
        };

        WebDavPasswordProtector.PrepareSettings(settings);

        Assert.False(settings.PasswordEncryptionEnabled);
        Assert.Equal("", settings.EncryptionPassword);
        Assert.Equal("", settings.EncryptionKeyProtected);
    }

    [Fact]
    public void TryUnlockSettings_ClearsPasswordAndDisablesEncryptionWhenKeyCannotDecrypt()
    {
        var ciphertext = WebDavPasswordProtector.Encrypt("dav-secret", "enc-key");
        var settings = new WebDavUiSettings
        {
            Password = ciphertext,
            PasswordEncryptionEnabled = true,
            EncryptionKeyProtected = WebDavPasswordProtector.ProtectKey("other-key")
        };

        WebDavPasswordProtector.TryUnlockSettings(settings);

        Assert.Equal("", settings.Password);
        Assert.False(settings.PasswordEncryptionEnabled);
        Assert.Equal("", settings.EncryptionKeyProtected);
    }
}
