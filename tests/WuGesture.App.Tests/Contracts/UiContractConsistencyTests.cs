using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

/// <summary>
/// 锁定前后端共享契约：WebView 消息类型、配置枚举和界面数值边界与
/// <c>Web/src/constants/uiContract.snapshot.json</c> 保持一致。前端同名测试读取同一份快照。
/// </summary>
public sealed class UiContractConsistencyTests
{
    private static readonly (string Key, Type ContractType)[] ContractEnums =
    [
        ("scopes", typeof(GestureConfigContract.Scopes)),
        ("mouseButtons", typeof(GestureConfigContract.MouseButtons)),
        ("actionTypes", typeof(GestureConfigContract.ActionTypes)),
        ("operations", typeof(GestureConfigContract.Operations)),
        ("edgeTriggerTypes", typeof(GestureConfigContract.EdgeTriggerTypes)),
        ("edgeLocations", typeof(GestureConfigContract.EdgeLocations)),
        ("wheelDirections", typeof(GestureConfigContract.WheelDirections)),
        ("closeButtonBehaviors", typeof(GestureConfigContract.CloseButtonBehaviors)),
        ("windowTargetModes", typeof(GestureConfigContract.WindowTargetModes)),
        ("webViewReleaseModes", typeof(GestureConfigContract.WebViewReleaseModes)),
        ("appStartModes", typeof(GestureConfigContract.AppStartModes)),
        ("appearanceThemes", typeof(GestureConfigContract.AppearanceThemes)),
        ("appearanceColorSources", typeof(GestureConfigContract.AppearanceColorSources)),
        ("appearanceSchemeVariants", typeof(GestureConfigContract.AppearanceSchemeVariants)),
        ("updateSources", typeof(GestureConfigContract.UpdateSources)),
        ("overlayAppearanceThemes", typeof(GestureConfigContract.OverlayAppearanceThemes)),
        ("iconVariants", typeof(GestureConfigContract.IconVariants))
    ];

    private static readonly (string Key, Action<GestureUiSettings, int> Apply, Func<GestureUiSettings, int> Read)[] EnforcedLimits =
    [
        ("sidebarRevealDistance", (ui, value) => ui.Sidebar.RevealDistance = value, ui => ui.Sidebar.RevealDistance),
        ("mouseTrailThickness", (ui, value) => ui.MouseTrail.InactiveThickness = value, ui => (int)ui.MouseTrail.InactiveThickness),
        ("opacityPercent", (ui, value) => ui.MouseTrail.ActiveOpacity = value, ui => ui.MouseTrail.ActiveOpacity),
        ("hintFontSize", (ui, value) => ui.GestureHint.FontSize = value, ui => (int)ui.GestureHint.FontSize),
        ("hintDisplayDuration", (ui, value) => ui.GestureHint.DisplayDurationMs = value, ui => ui.GestureHint.DisplayDurationMs),
        ("hintFadeDuration", (ui, value) => ui.GestureHint.FadeDurationMs = value, ui => ui.GestureHint.FadeDurationMs),
        ("hintHorizontalPadding", (ui, value) => ui.GestureHint.HorizontalPadding = value, ui => ui.GestureHint.HorizontalPadding),
        ("hintHeightPercent", (ui, value) => ui.GestureHint.HeightPercent = value, ui => ui.GestureHint.HeightPercent),
        ("hintCornerRadius", (ui, value) =>
        {
            ui.GestureHint.CornerRadiusFollowPreset = false;
            ui.GestureHint.CornerRadius = value;
        }, ui => (int)ui.GestureHint.CornerRadius),
        ("hintOffset", (ui, value) => ui.GestureHint.OffsetX = value, ui => ui.GestureHint.OffsetX),
        ("levelOsdDisplayDuration", (ui, value) => ui.LevelOsd.Volume.DisplayDurationMs = value, ui => ui.LevelOsd.Volume.DisplayDurationMs),
        ("levelOsdFadeDuration", (ui, value) => ui.LevelOsd.Volume.FadeDurationMs = value, ui => ui.LevelOsd.Volume.FadeDurationMs),
        ("levelOsdWidth", (ui, value) => ui.LevelOsd.Volume.Width = value, ui => ui.LevelOsd.Volume.Width),
        ("levelOsdHeightPercent", (ui, value) => ui.LevelOsd.Volume.HeightPercent = value, ui => ui.LevelOsd.Volume.HeightPercent),
        ("levelOsdCornerRadius", (ui, value) =>
        {
            ui.LevelOsd.Volume.Width = 480;
            ui.LevelOsd.Volume.CornerRadiusFollowPreset = false;
            ui.LevelOsd.Volume.CornerRadius = value;
        }, ui => ui.LevelOsd.Volume.CornerRadius),
        ("levelOsdOffset", (ui, value) => ui.LevelOsd.Volume.OffsetX = value, ui => ui.LevelOsd.Volume.OffsetX),
        ("levelOsdClassicRowGap", (ui, value) => ui.LevelOsd.Volume.ClassicRowGap = value, ui => ui.LevelOsd.Volume.ClassicRowGap),
        ("levelOsdTextScale", (ui, value) => ui.LevelOsd.Volume.TextScale = value, ui => ui.LevelOsd.Volume.TextScale),
        ("levelOsdIconScale", (ui, value) => ui.LevelOsd.Volume.IconScale = value, ui => ui.LevelOsd.Volume.IconScale),
        ("gestureSensitivityPercent", (ui, value) => ui.GestureSensitivity.Percent = value, ui => ui.GestureSensitivity.Percent),
        ("webViewReleaseMinutes", (ui, value) => ui.AppBehavior.WebViewReleaseMinutes = value, ui => ui.AppBehavior.WebViewReleaseMinutes),
        ("edgeClickThickness", (ui, value) => ui.AppBehavior.EdgeClickThickness = value, ui => ui.AppBehavior.EdgeClickThickness)
    ];

    /// <summary>
    /// 只有前端编辑器的输入范围，后端运行时只保底正数/非负，没有对应的裁剪上限。
    /// 新增这类边界时需要在这里登记，避免快照与后端实现悄悄脱节。
    /// </summary>
    private static readonly string[] FrontendOnlyLimits = ["amount", "frictionCount"];

    private static readonly Lazy<JsonNode> Snapshot = new(LoadSnapshot);

    private static readonly JsonSerializerOptions CamelCaseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public void WebViewMessageTypes_MatchContractSnapshot()
    {
        var backendValues = typeof(WebViewMessageTypes)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
        var snapshotValues = Snapshot.Value["webViewMessageTypes"]!
            .AsArray()
            .Select(node => node!.GetValue<string>())
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(snapshotValues, backendValues);
    }

    [Fact]
    public void ConfigContractEnums_MatchContractSnapshot()
    {
        var snapshotEnums = Snapshot.Value["enums"]!.AsObject();
        Assert.Equal(
            ContractEnums.Select(entry => entry.Key).OrderBy(key => key, StringComparer.Ordinal),
            snapshotEnums.Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal));

        foreach (var (key, contractType) in ContractEnums)
        {
            var backendValues = ReadStringConstants(contractType);
            var snapshotValues = snapshotEnums[key]!
                .AsArray()
                .Select(node => node!.GetValue<string>())
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(snapshotValues, backendValues);
        }
    }

    [Fact]
    public void NormalizerClampsUiLimits_ToContractSnapshot()
    {
        var snapshotLimits = Snapshot.Value["limits"]!.AsObject();
        foreach (var (key, apply, read) in EnforcedLimits)
        {
            var limit = snapshotLimits[key] ?? throw new InvalidOperationException($"Contract snapshot is missing limit '{key}'.");
            var min = limit["min"]!.GetValue<int>();
            var max = limit["max"]!.GetValue<int>();

            Assert.Equal(min, NormalizeBoundary(apply, read, min - 1));
            Assert.Equal(max, NormalizeBoundary(apply, read, max + 1));
        }
    }

    [Fact]
    public void ContractSnapshotLimits_AreAllBackedByBackendOrDocumentedAsFrontendOnly()
    {
        var snapshotKeys = Snapshot.Value["limits"]!
            .AsObject()
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        var enforcedKeys = EnforcedLimits.Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            FrontendOnlyLimits.OrderBy(key => key, StringComparer.Ordinal),
            snapshotKeys.Except(enforcedKeys).OrderBy(key => key, StringComparer.Ordinal));
        Assert.All(EnforcedLimits, entry => Assert.Contains(entry.Key, snapshotKeys));
    }

    [Fact]
    public void UiDefaults_MatchContractSnapshot()
    {
        // 比较归一化后的默认 UI 设置：CornerRadiusFollowPreset 在归一化后固定为非 null 布尔值。
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig());
        var actual = JsonNode.Parse(JsonSerializer.Serialize(normalized.UiSettings, CamelCaseJsonOptions));

        Assert.True(
            JsonNode.DeepEquals(Snapshot.Value["uiDefaults"], actual),
            $"Default UI settings drifted from the contract snapshot: {actual?.ToJsonString()}");
    }

    [Fact]
    public void ContractSnapshot_RemovesLegacyHintWidthFields()
    {
        var gestureHint = Snapshot.Value["uiDefaults"]!["gestureHint"]!.AsObject();
        Assert.False(gestureHint.ContainsKey("widthPercent"));
        Assert.False(gestureHint.ContainsKey("autoWidth"));
        Assert.True(gestureHint.ContainsKey("horizontalPadding"));
        Assert.True(gestureHint.ContainsKey("cornerRadiusFollowPreset"));
        Assert.False(Snapshot.Value["limits"]!.AsObject().ContainsKey("hintWidthPercent"));
    }

    [Fact]
    public void ContractSnapshot_GestureHintEasterEggSwitchesDefaults()
    {
        var gestureHint = Snapshot.Value["uiDefaults"]!["gestureHint"]!.AsObject();
        Assert.True(gestureHint["easterEggEnabled"]!.GetValue<bool>());
        Assert.False(gestureHint["easterEggSoundEnabled"]!.GetValue<bool>());
    }

    [Fact]
    public void ContractSnapshot_AppearanceHideTitleBarDefaultsFalse()
    {
        var appearance = Snapshot.Value["uiDefaults"]!["appearance"]!.AsObject();
        Assert.True(appearance.ContainsKey("hideTitleBar"));
        Assert.False(appearance["hideTitleBar"]!.GetValue<bool>());
        Assert.Contains("window-state", Snapshot.Value["webViewMessageTypes"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    [Fact]
    public void ContractSnapshot_LevelOsdUsesAutoWidthAndHeightPercent()
    {
        var levelOsd = Snapshot.Value["uiDefaults"]!["levelOsd"]!.AsObject();
        foreach (var cardName in new[] { "volume", "brightness" })
        {
            var card = levelOsd[cardName]!.AsObject();
            Assert.False(card.ContainsKey("height"));
            Assert.False(card.ContainsKey("autoSize"));
            Assert.True(card["autoWidth"]!.GetValue<bool>());
            Assert.Equal(100, card["heightPercent"]!.GetValue<int>());
        }

        var limits = Snapshot.Value["limits"]!.AsObject();
        Assert.False(limits.ContainsKey("levelOsdHeight"));
        var heightPercent = limits["levelOsdHeightPercent"]!.AsObject();
        Assert.Equal(50, heightPercent["min"]!.GetValue<int>());
        Assert.Equal(200, heightPercent["max"]!.GetValue<int>());
    }

    [Fact]
    public void ContractSnapshot_LevelOsdDisplayDurationDefaultsTo300WithinFiveSecondLimit()
    {
        var levelOsd = Snapshot.Value["uiDefaults"]!["levelOsd"]!.AsObject();
        foreach (var cardName in new[] { "volume", "brightness" })
        {
            Assert.Equal(300, levelOsd[cardName]!["displayDurationMs"]!.GetValue<int>());
        }

        var limit = Snapshot.Value["limits"]!["levelOsdDisplayDuration"]!.AsObject();
        Assert.Equal(0, limit["min"]!.GetValue<int>());
        Assert.Equal(5000, limit["max"]!.GetValue<int>());
    }

    private static int NormalizeBoundary(
        Action<GestureUiSettings, int> apply,
        Func<GestureUiSettings, int> read,
        int value)
    {
        var config = new GestureConfig();
        apply(config.UiSettings, value);
        var normalized = GestureConfigNormalizer.Normalize(config);
        return read(normalized.UiSettings);
    }

    private static string[] ReadStringConstants(Type contractType)
    {
        return contractType
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
    }

    private static JsonNode LoadSnapshot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WuGesture.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var path = Path.Combine(
            directory!.FullName,
            "src",
            "WuGesture.App",
            "Web",
            "src",
            "constants",
            "uiContract.snapshot.json");
        return JsonNode.Parse(File.ReadAllText(path))!;
    }
}
