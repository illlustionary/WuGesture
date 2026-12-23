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
                ])
            {
                Keywords = ["Win10", "隐藏任务栏"]
            },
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
        Assert.Equal(
            Path.Combine(ExtensionsDirectory, "wugesture.taskbar-control"),
            first.GetProperty("directory").GetString());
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
        var firstKeywords = first.GetProperty("keywords").EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToArray();
        Assert.Equal(["Win10", "隐藏任务栏"], firstKeywords);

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
        Assert.Equal(
            Path.Combine(ExtensionsDirectory, "broken.extension"),
            second.GetProperty("directory").GetString());
        Assert.Equal("manifestInvalid", second.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("description").ValueKind);
        Assert.Equal("缺少清单文件：extension.json", second.GetProperty("error").GetString());
        Assert.Equal(0, second.GetProperty("actions").GetArrayLength());
        var secondKeywords = second.GetProperty("keywords");
        Assert.Equal(JsonValueKind.Array, secondKeywords.ValueKind);
        Assert.Equal(0, secondKeywords.GetArrayLength());
    }

    [Fact]
    public void Extensions_MissingKeywords_AlwaysSerializesEmptyArray()
    {
        var snapshot = new ExtensionSnapshot(
            "test.extension",
            "测试扩展",
            "1.0.0",
            "tester",
            "描述",
            "MIT",
            ExtensionStatus.Loaded,
            Enabled: true,
            ApiVersion: 1,
            MinHostVersion: "1.18.0",
            Error: null,
            Actions: []);

        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.Extensions([snapshot], ExtensionsDirectory));

        var extension = document.RootElement.GetProperty("extensions").EnumerateArray().Single();
        var keywords = extension.GetProperty("keywords");
        Assert.Equal(JsonValueKind.Array, keywords.ValueKind);
        Assert.Equal(0, keywords.GetArrayLength());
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

    [Fact]
    public void ExtensionCatalog_SerializesEntriesWithNullOptionalsAndWithoutDownloadSecrets()
    {
        var entries = new ExtensionCatalogEntry[]
        {
            new(
                "wugesture.taskbar-control",
                "任务栏控制",
                "1.1.1",
                "illlustionary",
                "完全隐藏任务栏",
                "AGPL-3.0-only",
                "",
                ["Win10", "隐藏任务栏"],
                "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.1.1/taskbar.zip",
                new string('a', 64),
                21321,
                "1.18.0",
                1),
            new(
                "minimal.extension",
                "最小扩展",
                "1.0.0",
                "",
                "",
                "",
                "https://example.com/minimal",
                [],
                "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1/minimal.zip",
                new string('b', 64),
                0,
                "",
                0)
        };

        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionCatalog(entries, "   "));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionCatalog, root.GetProperty("type").GetString());
        Assert.Equal("extension-catalog", root.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        var items = root.GetProperty("entries").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);

        var first = items[0];
        Assert.Equal("wugesture.taskbar-control", first.GetProperty("id").GetString());
        Assert.Equal("任务栏控制", first.GetProperty("name").GetString());
        Assert.Equal("1.1.1", first.GetProperty("version").GetString());
        Assert.Equal("illlustionary", first.GetProperty("author").GetString());
        Assert.Equal("完全隐藏任务栏", first.GetProperty("description").GetString());
        Assert.Equal("AGPL-3.0-only", first.GetProperty("license").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("homepage").ValueKind);
        Assert.Equal(
            ["Win10", "隐藏任务栏"],
            first.GetProperty("keywords").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("1.18.0", first.GetProperty("minHostVersion").GetString());
        Assert.Equal(1, first.GetProperty("apiVersion").GetInt32());
        Assert.Equal(21321L, first.GetProperty("size").GetInt64());
        Assert.False(first.TryGetProperty("downloadUrl", out _));
        Assert.False(first.TryGetProperty("sha256", out _));

        var second = items[1];
        Assert.Equal("minimal.extension", second.GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("description").ValueKind);
        Assert.Equal("https://example.com/minimal", second.GetProperty("homepage").GetString());
        Assert.Equal("", second.GetProperty("author").GetString());
        Assert.Equal("", second.GetProperty("license").GetString());
        Assert.Equal("", second.GetProperty("minHostVersion").GetString());
        Assert.Equal(0, second.GetProperty("keywords").GetArrayLength());
        Assert.Equal(0L, second.GetProperty("size").GetInt64());
        Assert.Equal(0, second.GetProperty("apiVersion").GetInt32());
        Assert.False(second.TryGetProperty("downloadUrl", out _));
        Assert.False(second.TryGetProperty("sha256", out _));
    }

    [Fact]
    public void ExtensionCatalog_Error_CarriesErrorAndEmptyEntries()
    {
        using var document = JsonDocument.Parse(
            WebViewExtensionsPayloadFactory.ExtensionCatalog([], "无法获取插件索引（HTTP 500）。"));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionCatalog, root.GetProperty("type").GetString());
        Assert.Equal(0, root.GetProperty("entries").GetArrayLength());
        Assert.Equal("无法获取插件索引（HTTP 500）。", root.GetProperty("error").GetString());
    }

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
