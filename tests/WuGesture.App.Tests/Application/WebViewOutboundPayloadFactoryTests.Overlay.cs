using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewOutboundPayloadFactoryTests
{
    [Fact]
    public void OverlayPositioning_SerializesTargetPhaseAndOffsets()
    {
        using var document = Parse(WebViewOutboundPayloadFactory.OverlayPositioning("gestureHint", "moved", 120, -80));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.OverlayPositioning, root.GetProperty("type").GetString());
        Assert.Equal("gestureHint", root.GetProperty("target").GetString());
        Assert.Equal("moved", root.GetProperty("phase").GetString());
        Assert.Equal(120, root.GetProperty("offsetX").GetInt32());
        Assert.Equal(-80, root.GetProperty("offsetY").GetInt32());
    }
}
