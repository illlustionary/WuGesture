using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewOutboundPayloadFactoryTests
{
    [Fact]
    public void UpdateMessages_CoverAvailableProgressAndStatusStates()
    {
        using var available = Parse(WebViewOutboundPayloadFactory.UpdateAvailable(
            "1.0.0",
            "v1.1.0",
            "github",
            "gitee",
            "notes",
            "2026-12-16",
            "https://example.com/release",
            "WuGesture-v1.1.0-windows-x64.zip",
            2048,
            true));
        var availableRoot = available.RootElement;
        Assert.Equal(WebViewMessageTypes.UpdateAvailable, availableRoot.GetProperty("type").GetString());
        Assert.Equal("1.0.0", availableRoot.GetProperty("currentVersion").GetString());
        Assert.Equal("v1.1.0", availableRoot.GetProperty("latestVersion").GetString());
        Assert.Equal("github", availableRoot.GetProperty("source").GetString());
        Assert.Equal("gitee", availableRoot.GetProperty("preferredSource").GetString());
        Assert.Equal("notes", availableRoot.GetProperty("notes").GetString());
        Assert.Equal("2026-12-16", availableRoot.GetProperty("publishedAt").GetString());
        Assert.Equal("https://example.com/release", availableRoot.GetProperty("htmlUrl").GetString());
        Assert.Equal("WuGesture-v1.1.0-windows-x64.zip", availableRoot.GetProperty("assetName").GetString());
        Assert.Equal(2048, availableRoot.GetProperty("assetSize").GetInt64());
        Assert.True(availableRoot.GetProperty("manual").GetBoolean());
        Assert.False(availableRoot.GetProperty("openAbout").GetBoolean());

        using var availableFromNotification = Parse(WebViewOutboundPayloadFactory.UpdateAvailable(
            "1.0.0",
            "v1.1.0",
            "github",
            "gitee",
            "notes",
            "2026-12-16",
            "https://example.com/release",
            "WuGesture-v1.1.0-windows-x64.zip",
            2048,
            false,
            openAbout: true));
        Assert.True(availableFromNotification.RootElement.GetProperty("openAbout").GetBoolean());

        using var progress = Parse(WebViewOutboundPayloadFactory.UpdateProgress("downloading", 42, 420, 1000));
        Assert.Equal(WebViewMessageTypes.UpdateProgress, progress.RootElement.GetProperty("type").GetString());
        Assert.Equal("downloading", progress.RootElement.GetProperty("phase").GetString());
        Assert.Equal(42, progress.RootElement.GetProperty("percent").GetInt32());
        Assert.Equal(420, progress.RootElement.GetProperty("receivedBytes").GetInt64());
        Assert.Equal(1000, progress.RootElement.GetProperty("totalBytes").GetInt64());

        using var none = Parse(WebViewOutboundPayloadFactory.UpdateNone("1.0.0"));
        Assert.Equal(WebViewMessageTypes.UpdateNone, none.RootElement.GetProperty("type").GetString());
        Assert.Equal("1.0.0", none.RootElement.GetProperty("currentVersion").GetString());

        using var error = Parse(WebViewOutboundPayloadFactory.UpdateError("network"));
        Assert.Equal(WebViewMessageTypes.UpdateError, error.RootElement.GetProperty("type").GetString());
        Assert.Equal("network", error.RootElement.GetProperty("message").GetString());

        using var failed = Parse(WebViewOutboundPayloadFactory.UpdateFailed("hash"));
        Assert.Equal(WebViewMessageTypes.UpdateFailed, failed.RootElement.GetProperty("type").GetString());
        Assert.Equal("hash", failed.RootElement.GetProperty("message").GetString());

        using var restarting = Parse(WebViewOutboundPayloadFactory.UpdateRestarting());
        Assert.Equal(WebViewMessageTypes.UpdateRestarting, restarting.RootElement.GetProperty("type").GetString());
        Assert.Equal("更新已准备就绪，WuGesture 正在重启。", restarting.RootElement.GetProperty("message").GetString());

        using var completed = Parse(WebViewOutboundPayloadFactory.UpdateCompleted("1.1.0"));
        Assert.Equal(WebViewMessageTypes.UpdateCompleted, completed.RootElement.GetProperty("type").GetString());
        Assert.Equal("1.1.0", completed.RootElement.GetProperty("version").GetString());
        Assert.Equal("已更新到 1.1.0。", completed.RootElement.GetProperty("message").GetString());
    }
}
