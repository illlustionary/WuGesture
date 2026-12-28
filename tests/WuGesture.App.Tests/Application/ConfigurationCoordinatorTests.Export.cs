using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
    [Fact]
    public void BuildExportDocument_RemovesTheWebDavPassword()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "uiSettings": {
                "webDav": { "address": "https://dav.example.com/", "userName": "wu", "password": "secret" },
                "update": { "checkForUpdates": true }
              }
            }
            """;

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        var webDav = document.RootElement.GetProperty("uiSettings").GetProperty("webDav");
        Assert.Equal("", webDav.GetProperty("password").GetString());
        Assert.Equal("wu", webDav.GetProperty("userName").GetString());
        Assert.True(document.RootElement.GetProperty("uiSettings").GetProperty("update").GetProperty("checkForUpdates").GetBoolean());
    }

    [Fact]
    public void BuildExportDocument_RemovesWindowState()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "rules": [],
              "windowState": { "bounds": { "x": 1, "y": 2, "width": 1280, "height": 720 }, "maximized": true },
              "customField": "kept"
            }
            """;

        var exported = ConfigurationCoordinator.BuildExportDocument(json);

        using var document = JsonDocument.Parse(exported);
        Assert.False(document.RootElement.TryGetProperty("windowState", out _));
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("kept", document.RootElement.GetProperty("customField").GetString());
    }

    [Fact]
    public void BuildExportDocument_LeavesMalformedJsonUntouched()
    {
        const string json = "{not json";

        Assert.Equal(json, ConfigurationCoordinator.BuildExportDocument(json));
    }
}
