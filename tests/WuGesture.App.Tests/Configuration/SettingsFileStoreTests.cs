using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Configuration;

namespace WuGesture.App.Tests;

public sealed class SettingsFileStoreTests
{
    private const string SettingsFileName = "wugesture.settings.json";

    [Fact]
    public void ConfigAndWindowState_ShareOneFileWithoutOverwritingEachOther()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var configStore = new GestureConfigStore(settingsPath);
        var windowStore = new WindowStateStore(settingsPath);
        var workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
        var bounds = WindowStateStore.GetDefaultBounds(96, workingArea);
        var expectedBounds = WindowStateStore.NormalizeBounds(bounds, 96, workingArea);

        var config = DefaultGestureConfig.Create();
        config.Rules[0].ActionName = "shared-config";
        configStore.Save(config);
        windowStore.Save(System.Windows.Forms.FormWindowState.Maximized, bounds, bounds);

        Assert.True(windowStore.TryLoad(96, out var loadedBounds, out var maximized));
        Assert.Equal(expectedBounds, loadedBounds);
        Assert.True(maximized);
        Assert.Equal("shared-config", configStore.LoadOrCreate().Config.Rules[0].ActionName);

        var changed = DefaultGestureConfig.Create();
        changed.Rules[0].ActionName = "rewritten-config";
        configStore.Save(changed);

        Assert.Equal("rewritten-config", configStore.LoadOrCreate().Config.Rules[0].ActionName);
        Assert.True(windowStore.TryLoad(96, out var boundsAfterConfigSave, out var maximizedAfterConfigSave));
        Assert.Equal(expectedBounds, boundsAfterConfigSave);
        Assert.True(maximizedAfterConfigSave);

        var nextBounds = WindowStateStore.NormalizeBounds(
            new Rectangle(workingArea.Left, workingArea.Top, workingArea.Width, workingArea.Height),
            96,
            workingArea);
        windowStore.Save(System.Windows.Forms.FormWindowState.Normal, nextBounds, nextBounds);

        Assert.Equal("rewritten-config", configStore.LoadOrCreate().Config.Rules[0].ActionName);
        Assert.True(windowStore.TryLoad(96, out var reloadedBounds, out var reloadedMaximized));
        Assert.Equal(nextBounds, reloadedBounds);
        Assert.False(reloadedMaximized);

        using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
        Assert.True(document.RootElement.TryGetProperty("schemaVersion", out _));
        Assert.True(document.RootElement.TryGetProperty("windowState", out var windowState));
        Assert.True(windowState.TryGetProperty("bounds", out _));
        Assert.True(windowState.TryGetProperty("maximized", out _));
        Assert.Single(Directory.GetFiles(directory.Path));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));
        Assert.False(File.Exists(Path.Combine(directory.Path, "gestures.json")));
        Assert.False(File.Exists(Path.Combine(directory.Path, "window-state.json")));
    }

    [Fact]
    public void WindowStateSave_PreservesConfigurationAndUnknownTopLevelFields()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        File.WriteAllText(
            settingsPath,
            """
            {
              "schemaVersion": 1,
              "rules": [{ "actionName": "keep-me" }],
              "futureField": { "keep": true }
            }
            """);
        var windowStore = new WindowStateStore(settingsPath);
        var bounds = new Rectangle(10, 20, 1300, 800);

        windowStore.Save(System.Windows.Forms.FormWindowState.Normal, bounds, bounds);

        using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
        Assert.Equal("keep-me", document.RootElement.GetProperty("rules")[0].GetProperty("actionName").GetString());
        Assert.True(document.RootElement.GetProperty("futureField").GetProperty("keep").GetBoolean());
        Assert.True(document.RootElement.TryGetProperty("windowState", out var windowState));
        Assert.Equal(10, windowState.GetProperty("bounds").GetProperty("x").GetInt32());
        Assert.Equal(20, windowState.GetProperty("bounds").GetProperty("y").GetInt32());
        Assert.Equal(1300, windowState.GetProperty("bounds").GetProperty("width").GetInt32());
        Assert.Equal(800, windowState.GetProperty("bounds").GetProperty("height").GetInt32());
        Assert.False(windowState.GetProperty("maximized").GetBoolean());
    }

    [Fact]
    public void WindowStateLoad_ReturnsFalseForMissingOrCorruptData()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var store = new WindowStateStore(settingsPath);

        Assert.False(store.TryLoad(96, out var missingBounds, out var missingMaximized));
        Assert.Equal(Rectangle.Empty, missingBounds);
        Assert.False(missingMaximized);

        new GestureConfigStore(settingsPath).Save(DefaultGestureConfig.Create());
        Assert.False(store.TryLoad(96, out _, out _));

        File.WriteAllText(settingsPath, """{"schemaVersion":1,"windowState":{"bounds":{"x":"bad"},"maximized":true}}""");
        Assert.False(store.TryLoad(96, out _, out var malformedMaximized));
        Assert.False(malformedMaximized);

        File.WriteAllText(settingsPath, """{"windowState":{"bounds":{"x":0,"y":0,"width":0,"height":720},"maximized":true}}""");
        Assert.False(store.TryLoad(96, out _, out _));

        File.WriteAllText(settingsPath, "{not json");
        Assert.False(store.TryLoad(96, out _, out _));

        var original = File.ReadAllText(settingsPath);
        store.Save(System.Windows.Forms.FormWindowState.Maximized, new Rectangle(1, 2, 1300, 800), new Rectangle(1, 2, 1300, 800));
        Assert.Equal(original, File.ReadAllText(settingsPath));
    }

    [Fact]
    public void LegacyGesturesJson_IsRenamedWhenTheNewSettingsFileIsMissing()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var legacyPath = Path.Combine(directory.Path, "gestures.json");
        File.WriteAllText(
            legacyPath,
            """
            {
              "schemaVersion": 1,
              "rules": [{ "actionName": "legacy-rule" }],
              "uiSettings": {}
            }
            """);

        var loaded = new GestureConfigStore(settingsPath).LoadOrCreate();

        Assert.Equal("legacy-rule", loaded.Config.Rules[0].ActionName);
        Assert.True(File.Exists(settingsPath));
        Assert.False(File.Exists(legacyPath));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.backup-*.json"));
    }

    [Fact]
    public void LegacyGesturesJson_DoesNotOverrideExistingSettingsFile()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var legacyPath = Path.Combine(directory.Path, "gestures.json");
        var store = new GestureConfigStore(settingsPath);
        var config = DefaultGestureConfig.Create();
        config.Rules[0].ActionName = "current-rule";
        store.Save(config);
        File.WriteAllText(
            legacyPath,
            """{"schemaVersion":1,"rules":[{"actionName":"old-rule"}],"uiSettings":{}}""");

        var loaded = store.LoadOrCreate();

        Assert.Equal("current-rule", loaded.Config.Rules[0].ActionName);
        Assert.True(File.Exists(legacyPath));
    }

    [Fact]
    public void LegacyGesturesJson_IsAlsoMigratedWhenWindowStateReadsFirst()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var legacyPath = Path.Combine(directory.Path, "gestures.json");
        File.WriteAllText(
            legacyPath,
            """{"schemaVersion":1,"rules":[{"actionName":"renamed-by-window-store"}],"uiSettings":{}}""");

        var store = new WindowStateStore(settingsPath);
        Assert.False(store.TryLoad(96, out _, out _));

        Assert.True(File.Exists(settingsPath));
        Assert.False(File.Exists(legacyPath));
        Assert.Equal(
            "renamed-by-window-store",
            new GestureConfigStore(settingsPath).LoadOrCreate().Config.Rules[0].ActionName);
    }

    [Fact]
    public void LegacyWindowStateJson_IsIgnored()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        File.WriteAllText(
            Path.Combine(directory.Path, "window-state.json"),
            """{"x":1,"y":2,"width":1300,"height":800,"maximized":true}""");
        new GestureConfigStore(settingsPath).Save(DefaultGestureConfig.Create());

        Assert.False(new WindowStateStore(settingsPath).TryLoad(96, out _, out _));
        Assert.True(File.Exists(Path.Combine(directory.Path, "window-state.json")));
    }

    [Fact]
    public void ExportAndImport_DoNotDestroyWindowState()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var configStore = new GestureConfigStore(settingsPath);
        var windowStore = new WindowStateStore(settingsPath);
        var workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
        var bounds = WindowStateStore.GetDefaultBounds(96, workingArea);
        var expectedBounds = WindowStateStore.NormalizeBounds(bounds, 96, workingArea);
        var config = DefaultGestureConfig.Create();
        config.Rules[0].ActionName = "before-export";
        configStore.Save(config);
        windowStore.Save(System.Windows.Forms.FormWindowState.Maximized, bounds, bounds);

        var exported = ConfigurationCoordinator.BuildExportDocument(File.ReadAllText(settingsPath));
        using (var exportedDocument = JsonDocument.Parse(exported))
        {
            Assert.False(exportedDocument.RootElement.TryGetProperty("windowState", out _));
            Assert.Equal(
                "before-export",
                exportedDocument.RootElement.GetProperty("rules")[0].GetProperty("actionName").GetString());
        }

        configStore.SaveJsonAndLoad(exported);

        Assert.True(windowStore.TryLoad(96, out var boundsAfterImport, out var maximizedAfterImport));
        Assert.Equal(expectedBounds, boundsAfterImport);
        Assert.True(maximizedAfterImport);

        configStore.SaveJsonAndLoad(
            """
            {
              "schemaVersion": 1,
              "rules": [{ "actionName": "import-with-window-state" }],
              "windowState": { "bounds": { "x": 1, "y": 2, "width": 100, "height": 100 }, "maximized": false }
            }
            """);

        Assert.Equal("import-with-window-state", configStore.LoadOrCreate().Config.Rules[0].ActionName);
        Assert.True(windowStore.TryLoad(96, out var boundsAfterSecondImport, out var maximizedAfterSecondImport));
        Assert.Equal(expectedBounds, boundsAfterSecondImport);
        Assert.True(maximizedAfterSecondImport);
    }

    [Fact]
    public async Task ConcurrentConfigAndWindowStateWrites_KeepBothSectionsValid()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, SettingsFileName);
        var configStore = new GestureConfigStore(settingsPath);
        var windowStore = new WindowStateStore(settingsPath);
        configStore.Save(DefaultGestureConfig.Create());

        var tasks = new List<Task>();
        for (var index = 0; index < 24; index++)
        {
            var iteration = index;
            tasks.Add(Task.Run(() =>
            {
                var config = DefaultGestureConfig.Create();
                config.Rules[0].ActionName = $"rule-{iteration}";
                configStore.Save(config);
            }));
            tasks.Add(Task.Run(() =>
            {
                var bounds = new Rectangle(iteration, iteration, 1300, 800);
                windowStore.Save(System.Windows.Forms.FormWindowState.Normal, bounds, bounds);
            }));
        }

        await Task.WhenAll(tasks);

        using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
        Assert.True(document.RootElement.TryGetProperty("schemaVersion", out _));
        Assert.True(document.RootElement.TryGetProperty("rules", out var rules));
        Assert.StartsWith("rule-", rules[0].GetProperty("actionName").GetString());
        Assert.True(document.RootElement.TryGetProperty("windowState", out _));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));
    }
}
