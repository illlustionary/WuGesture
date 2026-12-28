using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewOutboundPayloadFactoryTests
{
    private static JsonDocument Parse(string json)
    {
        return JsonDocument.Parse(json);
    }
}
