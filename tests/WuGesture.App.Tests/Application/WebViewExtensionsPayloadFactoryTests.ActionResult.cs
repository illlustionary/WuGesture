using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class WebViewExtensionsPayloadFactoryTests
{
    [Fact]
    public void ExtensionActionResult_Success_SerializesNullError()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionActionResult("wugesture.taskbar-control", "hide", true, ""));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionActionResult, root.GetProperty("type").GetString());
        Assert.Equal("extension-action-result", root.GetProperty("type").GetString());
        Assert.Equal("wugesture.taskbar-control", root.GetProperty("extensionId").GetString());
        Assert.Equal("hide", root.GetProperty("actionId").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
    }

    [Fact]
    public void ExtensionActionResult_Failure_CarriesError()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionActionResult(
                "wugesture.taskbar-control",
                "show",
                false,
                "扩展已禁用：wugesture.taskbar-control"));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionActionResult, root.GetProperty("type").GetString());
        Assert.Equal("wugesture.taskbar-control", root.GetProperty("extensionId").GetString());
        Assert.Equal("show", root.GetProperty("actionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("扩展已禁用：wugesture.taskbar-control", root.GetProperty("error").GetString());
    }
}
