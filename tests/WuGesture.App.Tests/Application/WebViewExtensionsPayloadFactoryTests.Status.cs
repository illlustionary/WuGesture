using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class WebViewExtensionsPayloadFactoryTests
{
    [Theory]
    [InlineData("Loaded", "loaded")]
    [InlineData("Disabled", "disabled")]
    [InlineData("ManifestInvalid", "manifestInvalid")]
    [InlineData("ApiUnsupported", "apiUnsupported")]
    [InlineData("HostTooOld", "hostTooOld")]
    [InlineData("LoadFailed", "loadFailed")]
    [InlineData("EntryNotFound", "entryNotFound")]
    [InlineData("InitFailed", "initFailed")]
    public void Extensions_Status_UsesCamelCaseWireString(string statusName, string expected)
    {
        var status = Enum.Parse<ExtensionStatus>(statusName);
        var snapshot = new ExtensionSnapshot(
            "test.extension",
            "测试扩展",
            "1.0.0",
            "tester",
            "描述",
            "MIT",
            status,
            Enabled: status is not ExtensionStatus.Disabled,
            ApiVersion: 1,
            MinHostVersion: "1.0.0",
            Error: "错误详情",
            Actions: []);

        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.Extensions([snapshot], ExtensionsDirectory));

        var extension = document.RootElement.GetProperty("extensions").EnumerateArray().Single();
        Assert.Equal(expected, extension.GetProperty("status").GetString());
        Assert.Equal("错误详情", extension.GetProperty("error").GetString());
    }
}
