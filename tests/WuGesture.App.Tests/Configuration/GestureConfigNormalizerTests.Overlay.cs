using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigNormalizerTests
{
    [Fact]
    public void Normalize_ClampsMouseTrailAndGestureHintNumbersToEditorLimits()
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.InactiveThickness = 120f;
        config.UiSettings.MouseTrail.ActiveThickness = -4f;
        config.UiSettings.MouseTrail.InactiveOpacity = 220;
        config.UiSettings.MouseTrail.ActiveOpacity = -10;
        config.UiSettings.GestureHint.FontFamily = "  ";
        config.UiSettings.GestureHint.FontSize = 400f;
        config.UiSettings.GestureHint.CornerRadius = -30f;
        config.UiSettings.GestureHint.BackgroundOpacity = 400;

        GestureConfigNormalizer.Normalize(config);

        var mouseTrail = config.UiSettings.MouseTrail;
        Assert.Equal(20f, mouseTrail.InactiveThickness);
        Assert.Equal(1f, mouseTrail.ActiveThickness);
        Assert.Equal(100, mouseTrail.InactiveOpacity);
        Assert.Equal(0, mouseTrail.ActiveOpacity);

        var gestureHint = config.UiSettings.GestureHint;
        Assert.Equal(new GestureHintUiSettings().FontFamily, gestureHint.FontFamily);
        Assert.Equal(48f, gestureHint.FontSize);
        // 旧语义：CornerRadius <= 0 视为跟随预设并回退默认 16。
        Assert.True(gestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, gestureHint.CornerRadius);
        Assert.Equal(100, gestureHint.BackgroundOpacity);
    }

    [Fact]
    public void Normalize_NormalizesGestureHintCornerRadiusFollowPreset()
    {
        var defaults = DefaultGestureConfig.Create().UiSettings.GestureHint;
        Assert.True(defaults.CornerRadiusFollowPreset);
        Assert.Equal(16f, defaults.CornerRadius);

        // 旧配置显式 0 哨兵：跟随预设，圆角回退默认 16。
        var legacyFollow = new GestureConfig();
        legacyFollow.UiSettings.GestureHint.CornerRadiusFollowPreset = null;
        legacyFollow.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(legacyFollow);
        Assert.True(legacyFollow.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, legacyFollow.UiSettings.GestureHint.CornerRadius);

        // 旧配置自定义正值：不跟随预设，保留数值。
        var legacyCustom = new GestureConfig();
        legacyCustom.UiSettings.GestureHint.CornerRadiusFollowPreset = null;
        legacyCustom.UiSettings.GestureHint.CornerRadius = 44f;
        GestureConfigNormalizer.Normalize(legacyCustom);
        Assert.False(legacyCustom.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(44f, legacyCustom.UiSettings.GestureHint.CornerRadius);

        // 明确跟随预设时保留数值，圆角为 0 时回退默认 16。
        var explicitFollow = new GestureConfig();
        explicitFollow.UiSettings.GestureHint.CornerRadiusFollowPreset = true;
        explicitFollow.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(explicitFollow);
        Assert.True(explicitFollow.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, explicitFollow.UiSettings.GestureHint.CornerRadius);

        // 明确不跟随预设时允许 0（直角）并夹紧到 0–80。
        var explicitCustom = new GestureConfig();
        explicitCustom.UiSettings.GestureHint.CornerRadiusFollowPreset = false;
        explicitCustom.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.False(explicitCustom.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(0f, explicitCustom.UiSettings.GestureHint.CornerRadius);

        explicitCustom.UiSettings.GestureHint.CornerRadius = 200f;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.Equal(80f, explicitCustom.UiSettings.GestureHint.CornerRadius);
    }

    [Fact]
    public void Normalize_NormalizesLevelOsdCornerRadiusFollowPreset()
    {
        var defaults = DefaultGestureConfig.Create().UiSettings.LevelOsd;
        Assert.True(defaults.Volume.CornerRadiusFollowPreset);
        Assert.True(defaults.Brightness.CornerRadiusFollowPreset);
        Assert.Equal(20, defaults.Volume.CornerRadius);
        Assert.Equal(20, defaults.Brightness.CornerRadius);

        // 旧配置显式 0 哨兵：跟随预设，圆角回退默认 20。
        var legacyFollow = new GestureConfig();
        legacyFollow.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset = null;
        legacyFollow.UiSettings.LevelOsd.Volume.CornerRadius = 0;
        GestureConfigNormalizer.Normalize(legacyFollow);
        Assert.True(legacyFollow.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(20, legacyFollow.UiSettings.LevelOsd.Volume.CornerRadius);

        // 旧配置自定义正值：不跟随预设，保留数值。
        var legacyCustom = new GestureConfig();
        legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadiusFollowPreset = null;
        legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadius = 36;
        GestureConfigNormalizer.Normalize(legacyCustom);
        Assert.False(legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadiusFollowPreset);
        Assert.Equal(36, legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadius);

        // 明确不跟随预设时允许 0（直角），超过 210 夹紧。
        var explicitCustom = new GestureConfig();
        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset = false;
        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius = 0;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.False(explicitCustom.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(0, explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius);

        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius = 500;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.Equal(210, explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(49, 50)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(200, 200)]
    [InlineData(201, 200)]
    [InlineData(999, 200)]
    public void Normalize_ClampsLevelOsdHeightPercentToFiftyThroughTwoHundred(int input, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.HeightPercent = input;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.LevelOsd.Volume.HeightPercent);
    }

    [Theory]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoSize\":false,\"width\":333,\"height\":240}}}}", false, 333)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoSize\":true,\"width\":222}}}}", true, 222)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"width\":222}}}}", true, 222)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{}}}}", true, 210)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":false,\"width\":444}}}}", false, 444)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":false,\"autoSize\":true,\"width\":444}}}}", false, 444)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":true,\"autoSize\":false,\"width\":444}}}}", true, 444)]
    public void Normalize_MapsLegacyOsdAutoSizeToAutoWidthAndDropsLegacyFields(
        string json,
        bool expectedAutoWidth,
        int expectedWidth)
    {
        var config = JsonSerializer.Deserialize<GestureConfig>(json, UiJsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize test config.");

        GestureConfigNormalizer.Normalize(config);

        var volume = config.UiSettings.LevelOsd.Volume;
        Assert.NotNull(volume.AutoWidth);
        Assert.Equal(expectedAutoWidth, volume.AutoWidth.Value);
        Assert.Equal(expectedWidth, volume.Width);
        Assert.Equal(100, volume.HeightPercent);
        Assert.Null(volume.LegacyAutoSize);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(config, UiJsonOptions));
        var volumeJson = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("levelOsd")
            .GetProperty("volume");
        Assert.Equal(expectedAutoWidth, volumeJson.GetProperty("autoWidth").GetBoolean());
        Assert.Equal(100, volumeJson.GetProperty("heightPercent").GetInt32());
        Assert.False(volumeJson.TryGetProperty("autoSize", out _));
        Assert.False(volumeJson.TryGetProperty("height", out _));
    }

    [Fact]
    public void Normalize_DefaultsBothOsdCardsToAutoWidthTrueAndHeightPercentHundred()
    {
        var config = GestureConfigNormalizer.Normalize(new GestureConfig());

        Assert.True(config.UiSettings.LevelOsd.Volume.AutoWidth);
        Assert.Equal(100, config.UiSettings.LevelOsd.Volume.HeightPercent);
        Assert.Null(config.UiSettings.LevelOsd.Volume.LegacyAutoSize);
        Assert.True(config.UiSettings.LevelOsd.Brightness.AutoWidth);
        Assert.Equal(100, config.UiSettings.LevelOsd.Brightness.HeightPercent);
        Assert.Null(config.UiSettings.LevelOsd.Brightness.LegacyAutoSize);
    }

    [Fact]
    public void Normalize_KeepsGestureHintEasterEggEnabledDefaultTrueAndUserFalse()
    {
        Assert.True(new GestureHintUiSettings().EasterEggEnabled);
        Assert.True(DefaultGestureConfig.Create().UiSettings.GestureHint.EasterEggEnabled);
        Assert.True(new GestureConfig().UiSettings.GestureHint.EasterEggEnabled);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.EasterEggEnabled = false;
        GestureConfigNormalizer.Normalize(config);
        Assert.False(config.UiSettings.GestureHint.EasterEggEnabled);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>("{}");
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.True(missingFieldConfig.UiSettings.GestureHint.EasterEggEnabled);
    }

    [Fact]
    public void Normalize_KeepsGestureHintEasterEggSoundEnabledDefaultFalseAndUserTrue()
    {
        var jsonOptions = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        Assert.False(new GestureHintUiSettings().EasterEggSoundEnabled);
        Assert.False(DefaultGestureConfig.Create().UiSettings.GestureHint.EasterEggSoundEnabled);
        Assert.False(new GestureConfig().UiSettings.GestureHint.EasterEggSoundEnabled);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.EasterEggSoundEnabled = true;
        GestureConfigNormalizer.Normalize(config);
        Assert.True(config.UiSettings.GestureHint.EasterEggSoundEnabled);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggEnabled\":true}}}",
            jsonOptions);
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.False(missingFieldConfig.UiSettings.GestureHint.EasterEggSoundEnabled);
        Assert.True(missingFieldConfig.UiSettings.GestureHint.EasterEggEnabled);

        var explicitFalseConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggSoundEnabled\":false}}}",
            jsonOptions);
        Assert.NotNull(explicitFalseConfig);
        GestureConfigNormalizer.Normalize(explicitFalseConfig);
        Assert.False(explicitFalseConfig.UiSettings.GestureHint.EasterEggSoundEnabled);

        var explicitTrueConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggSoundEnabled\":true}}}",
            jsonOptions);
        Assert.NotNull(explicitTrueConfig);
        GestureConfigNormalizer.Normalize(explicitTrueConfig);
        Assert.True(explicitTrueConfig.UiSettings.GestureHint.EasterEggSoundEnabled);
    }

    [Fact]
    public void Normalize_KeepsAppearanceHideTitleBarDefaultFalseAndUserTrue()
    {
        var jsonOptions = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        Assert.False(new AppearanceUiSettings().HideTitleBar);
        Assert.False(DefaultGestureConfig.Create().UiSettings.Appearance.HideTitleBar);
        Assert.False(new GestureConfig().UiSettings.Appearance.HideTitleBar);

        var config = new GestureConfig();
        config.UiSettings.Appearance.HideTitleBar = true;
        GestureConfigNormalizer.Normalize(config);
        Assert.True(config.UiSettings.Appearance.HideTitleBar);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"theme\":\"dark\"}}}",
            jsonOptions);
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.False(missingFieldConfig.UiSettings.Appearance.HideTitleBar);
        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, missingFieldConfig.UiSettings.Appearance.Theme);

        var explicitFalseConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"hideTitleBar\":false}}}",
            jsonOptions);
        Assert.NotNull(explicitFalseConfig);
        GestureConfigNormalizer.Normalize(explicitFalseConfig);
        Assert.False(explicitFalseConfig.UiSettings.Appearance.HideTitleBar);

        var explicitTrueConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"hideTitleBar\":true}}}",
            jsonOptions);
        Assert.NotNull(explicitTrueConfig);
        GestureConfigNormalizer.Normalize(explicitTrueConfig);
        Assert.True(explicitTrueConfig.UiSettings.Appearance.HideTitleBar);
    }

    [Fact]
    public void Normalize_ClampsEachOsdCardIndependentlyAndKeepsBrightnessAccentDefault()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.OffsetX = 9000;
        config.UiSettings.LevelOsd.Volume.OffsetY = -9000;
        config.UiSettings.LevelOsd.Volume.Width = 300;
        config.UiSettings.LevelOsd.Volume.HeightPercent = 240;
        config.UiSettings.LevelOsd.Volume.AutoWidth = false;
        config.UiSettings.LevelOsd.Volume.TextScale = 999;
        config.UiSettings.LevelOsd.Volume.IconScale = 1;
        config.UiSettings.LevelOsd.Volume.ShadowSpread = 999;
        config.UiSettings.LevelOsd.Volume.ShadowBlur = 999;
        config.UiSettings.LevelOsd.Volume.ShadowOpacity = 999;
        config.UiSettings.LevelOsd.Volume.ShadowOffsetX = -999;
        config.UiSettings.LevelOsd.Volume.ShadowOffsetY = 999;
        config.UiSettings.LevelOsd.Volume.ShadowColor = "  #abc ";
        config.UiSettings.LevelOsd.Volume.HideIcon = true;
        config.UiSettings.LevelOsd.Volume.HideText = true;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 22;
        config.UiSettings.LevelOsd.Brightness.OffsetX = -5000;
        config.UiSettings.LevelOsd.Brightness.OffsetY = 5000;
        config.UiSettings.LevelOsd.Brightness.AccentColor = "  ";
        config.UiSettings.LevelOsd.Brightness.BackgroundOpacity = -10;
        config.UiSettings.LevelOsd.Brightness.ShadowSpread = -10;
        config.UiSettings.LevelOsd.Brightness.ShadowBlur = -10;
        config.UiSettings.LevelOsd.Brightness.ShadowOpacity = -10;
        config.UiSettings.LevelOsd.Brightness.ShadowOffsetX = -999;
        config.UiSettings.LevelOsd.Brightness.ShadowOffsetY = 999;
        config.UiSettings.LevelOsd.Brightness.ShadowColor = "not-a-color";
        config.UiSettings.LevelOsd.Brightness.HideIcon = false;
        config.UiSettings.LevelOsd.Brightness.HideText = true;

        GestureConfigNormalizer.Normalize(config);

        var volume = config.UiSettings.LevelOsd.Volume;
        var brightness = config.UiSettings.LevelOsd.Brightness;
        Assert.Equal(2000, volume.OffsetX);
        Assert.Equal(-2000, volume.OffsetY);
        Assert.False(volume.AutoWidth);
        Assert.Equal(300, volume.Width);
        Assert.Equal(200, volume.HeightPercent);
        Assert.Equal(22, volume.CornerRadius);
        Assert.False(volume.CornerRadiusFollowPreset);
        Assert.Null(volume.LegacyAutoSize);
        Assert.Equal(400, volume.TextScale);
        Assert.Equal(25, volume.IconScale);
        Assert.Equal(32, volume.ShadowSpread);
        Assert.Equal(64, volume.ShadowBlur);
        Assert.Equal(100, volume.ShadowOpacity);
        Assert.Equal(-32, volume.ShadowOffsetX);
        Assert.Equal(32, volume.ShadowOffsetY);
        Assert.Equal("#AABBCC", volume.ShadowColor);
        Assert.True(volume.HideIcon);
        Assert.True(volume.HideText);
        Assert.Equal(-2000, brightness.OffsetX);
        Assert.Equal(2000, brightness.OffsetY);
        Assert.Equal("#FFC828", brightness.AccentColor);
        Assert.Equal(0, brightness.BackgroundOpacity);
        Assert.Equal(0, brightness.ShadowSpread);
        Assert.Equal(0, brightness.ShadowBlur);
        Assert.Equal(0, brightness.ShadowOpacity);
        Assert.Equal(-32, brightness.ShadowOffsetX);
        Assert.Equal(32, brightness.ShadowOffsetY);
        Assert.Equal("#64646F", brightness.ShadowColor);
        Assert.False(brightness.HideIcon);
        Assert.True(brightness.HideText);
        // 修改音量卡片不会影响亮度卡片的其它字段。
        Assert.True(brightness.AutoWidth);
        Assert.Equal(210, brightness.Width);
        Assert.Equal(100, brightness.HeightPercent);
        Assert.Null(brightness.LegacyAutoSize);
    }

    [Fact]
    public void Normalize_KeepsGestureHintShowGesturePathDefaultingToTrue()
    {
        Assert.True(new GestureHintUiSettings().ShowGesturePath);

        var defaults = GestureConfigNormalizer.Normalize(new GestureConfig());
        Assert.True(defaults.UiSettings.GestureHint.ShowGesturePath);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.ShowGesturePath = false;
        var normalized = GestureConfigNormalizer.Normalize(config);
        Assert.False(normalized.UiSettings.GestureHint.ShowGesturePath);
    }

    [Fact]
    public void Normalize_FillsMissingCardsWithDefaults()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume = null!;
        config.UiSettings.LevelOsd.Brightness = null!;

        var normalized = GestureConfigNormalizer.Normalize(config);

        Assert.Equal("#64C8FF", normalized.UiSettings.LevelOsd.Volume.AccentColor);
        Assert.Equal("#FFC828", normalized.UiSettings.LevelOsd.Brightness.AccentColor);
        Assert.True(normalized.UiSettings.LevelOsd.Volume.AutoWidth);
        Assert.Equal(100, normalized.UiSettings.LevelOsd.Volume.HeightPercent);
        Assert.Null(normalized.UiSettings.LevelOsd.Volume.LegacyAutoSize);
        Assert.True(normalized.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(20, normalized.UiSettings.LevelOsd.Volume.CornerRadius);
        Assert.Equal(24, normalized.UiSettings.LevelOsd.Volume.ClassicRowGap);
        Assert.True(normalized.UiSettings.LevelOsd.ShareConfig);
        Assert.Equal(0, normalized.UiSettings.LevelOsd.Volume.ShadowSpread);
        Assert.Equal(0, normalized.UiSettings.LevelOsd.Brightness.ShadowSpread);
        Assert.Equal(29, normalized.UiSettings.LevelOsd.Volume.ShadowBlur);
        Assert.Equal(29, normalized.UiSettings.LevelOsd.Brightness.ShadowBlur);
        Assert.Equal(20, normalized.UiSettings.LevelOsd.Volume.ShadowOpacity);
        Assert.Equal(20, normalized.UiSettings.LevelOsd.Brightness.ShadowOpacity);
        Assert.Equal(0, normalized.UiSettings.LevelOsd.Volume.ShadowOffsetX);
        Assert.Equal(0, normalized.UiSettings.LevelOsd.Brightness.ShadowOffsetX);
        Assert.Equal(7, normalized.UiSettings.LevelOsd.Volume.ShadowOffsetY);
        Assert.Equal(7, normalized.UiSettings.LevelOsd.Brightness.ShadowOffsetY);
        Assert.Equal("#64646F", normalized.UiSettings.LevelOsd.Volume.ShadowColor);
        Assert.Equal("#64646F", normalized.UiSettings.LevelOsd.Brightness.ShadowColor);
        Assert.False(normalized.UiSettings.LevelOsd.Volume.HideIcon);
        Assert.False(normalized.UiSettings.LevelOsd.Volume.HideText);
        Assert.False(normalized.UiSettings.LevelOsd.Brightness.HideIcon);
        Assert.False(normalized.UiSettings.LevelOsd.Brightness.HideText);
        Assert.Equal(100, normalized.UiSettings.LevelOsd.Brightness.TextScale);
    }

    [Fact]
    public void Normalize_DefaultsShareConfigToTrueAndPreservesFalse()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.ShareConfig = null;

        var defaults = GestureConfigNormalizer.Normalize(config);
        Assert.True(defaults.UiSettings.LevelOsd.ShareConfig);

        config.UiSettings.LevelOsd.ShareConfig = false;
        var independent = GestureConfigNormalizer.Normalize(config);
        Assert.False(independent.UiSettings.LevelOsd.ShareConfig);
    }
}
