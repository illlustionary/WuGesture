using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class WebViewExtensionsPayloadFactoryTests
{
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
}
