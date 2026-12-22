using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed class WebViewExtensionsPayloadFactoryTests
{
    private const string ExtensionsDirectory = @"C:\Users\tester\AppData\Roaming\WuGesture\extensions";

    [Fact]
    public void Extensions_EmptyList_SerializesTypeDirectoryAndEmptyArray()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.Extensions([], ExtensionsDirectory));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
        Assert.Equal("extensions", root.GetProperty("type").GetString());
        var extensions = root.GetProperty("extensions");
        Assert.Equal(JsonValueKind.Array, extensions.ValueKind);
        Assert.Equal(0, extensions.GetArrayLength());
        Assert.Equal(ExtensionsDirectory, root.GetProperty("extensionsDirectory").GetString());
    }

    [Fact]
    public void Extensions_MultipleExtensionsAndActions_SerializeAllFieldsWithNullOptionals()
    {
        var snapshots = new ExtensionSnapshot[]
        {
            new(
                "wugesture.taskbar-control",
                "任务栏控制",
                "1.0.0",
                "illlustionary",
                "完全隐藏任务栏，并在需要时通过手势恢复",
                "MIT",
                ExtensionStatus.Loaded,
                Enabled: true,
                ApiVersion: 1,
                MinHostVersion: "1.18.0",
                Error: null,
                Actions:
                [
                    new ExtensionActionSnapshot("hide", "隐藏任务栏", "隐藏任务栏及底部残留白线"),
                    new ExtensionActionSnapshot("show", "显示任务栏", null),
                    new ExtensionActionSnapshot("toggle", "切换任务栏", "")
                ]),
            new(
                "broken.extension",
                "损坏的扩展",
                "",
                "",
                "",
                "",
                ExtensionStatus.ManifestInvalid,
                Enabled: true,
                ApiVersion: 0,
                MinHostVersion: "",
                Error: "缺少清单文件：extension.json",
                Actions: [])
        };

        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.Extensions(snapshots, ExtensionsDirectory));

        var root = document.RootElement;
        Assert.Equal(ExtensionsDirectory, root.GetProperty("extensionsDirectory").GetString());
        var items = root.GetProperty("extensions").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);

        var first = items[0];
        Assert.Equal("wugesture.taskbar-control", first.GetProperty("id").GetString());
        Assert.Equal("任务栏控制", first.GetProperty("name").GetString());
        Assert.Equal("1.0.0", first.GetProperty("version").GetString());
        Assert.Equal("illlustionary", first.GetProperty("author").GetString());
        Assert.Equal("完全隐藏任务栏，并在需要时通过手势恢复", first.GetProperty("description").GetString());
        Assert.Equal("MIT", first.GetProperty("license").GetString());
        Assert.Equal("loaded", first.GetProperty("status").GetString());
        Assert.True(first.GetProperty("enabled").GetBoolean());
        Assert.Equal(1, first.GetProperty("apiVersion").GetInt32());
        Assert.Equal("1.18.0", first.GetProperty("minHostVersion").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("error").ValueKind);

        var actions = first.GetProperty("actions").EnumerateArray().ToArray();
        Assert.Equal(3, actions.Length);
        Assert.Equal("hide", actions[0].GetProperty("id").GetString());
        Assert.Equal("隐藏任务栏", actions[0].GetProperty("displayName").GetString());
        Assert.Equal("隐藏任务栏及底部残留白线", actions[0].GetProperty("description").GetString());
        Assert.Equal("show", actions[1].GetProperty("id").GetString());
        Assert.Equal("显示任务栏", actions[1].GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, actions[1].GetProperty("description").ValueKind);
        Assert.Equal("toggle", actions[2].GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, actions[2].GetProperty("description").ValueKind);

        var second = items[1];
        Assert.Equal("broken.extension", second.GetProperty("id").GetString());
        Assert.Equal("manifestInvalid", second.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("description").ValueKind);
        Assert.Equal("缺少清单文件：extension.json", second.GetProperty("error").GetString());
        Assert.Equal(0, second.GetProperty("actions").GetArrayLength());
    }

    [Fact]
    public void Extensions_DisabledExtension_SerializesEnabledFalseAndStatusDisabled()
    {
        var snapshots = new ExtensionSnapshot[]
        {
            new(
                "disabled.extension",
                "已禁用扩展",
                "2.0.0",
                "tester",
                "描述",
                "MIT",
                ExtensionStatus.Disabled,
                Enabled: false,
                ApiVersion: 1,
                MinHostVersion: "1.0.0",
                Error: null,
                Actions: [])
        };

        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.Extensions(snapshots, ExtensionsDirectory));

        var extension = document.RootElement.GetProperty("extensions").EnumerateArray().Single();
        Assert.Equal("disabled", extension.GetProperty("status").GetString());
        Assert.False(extension.GetProperty("enabled").GetBoolean());
    }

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
