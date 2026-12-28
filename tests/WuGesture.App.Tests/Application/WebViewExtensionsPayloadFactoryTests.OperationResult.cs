using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class WebViewExtensionsPayloadFactoryTests
{
    [Fact]
    public void ExtensionOperationResult_Success_SerializesNullError()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionOperationResult("install", "test.extension", true, ""));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("extension-operation-result", root.GetProperty("type").GetString());
        Assert.Equal("install", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
    }

    [Fact]
    public void ExtensionOperationResult_Failure_CarriesError()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                "uninstall",
                "test.extension",
                false,
                "卸载扩展需要二次确认。"));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("uninstall", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("卸载扩展需要二次确认。", root.GetProperty("error").GetString());
        Assert.False(root.TryGetProperty("changed", out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExtensionOperationResult_Reload_SerializesChangedFlag(bool changed)
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionOperationResult("reload", "", true, null, changed));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("reload", root.GetProperty("operation").GetString());
        Assert.Equal("", root.GetProperty("extensionId").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        Assert.Equal(changed, root.GetProperty("changed").GetBoolean());
    }

    [Fact]
    public void ExtensionOperationResult_WithoutChanged_OmitsChangedField()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionOperationResult("install", "test.extension", true, null));

        var root = document.RootElement;
        Assert.False(root.TryGetProperty("changed", out _));
    }

    [Fact]
    public void ExtensionOperationResult_Update_HasOperationFieldsWithoutChanged()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                "update",
                "test.extension",
                false,
                "当前已是最新版本，无需更新。"));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("update", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("当前已是最新版本，无需更新。", root.GetProperty("error").GetString());
        Assert.False(root.TryGetProperty("changed", out _));
    }
}
