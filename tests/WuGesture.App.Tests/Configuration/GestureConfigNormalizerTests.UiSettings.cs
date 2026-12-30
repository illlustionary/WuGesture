using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigNormalizerTests
{
    [Fact]
    public void Normalize_ClampsOutOfRangeUiValuesToTheirBounds()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.DisplayDurationMs = -1;
        config.UiSettings.GestureHint.HorizontalPadding = 999;
        config.UiSettings.GestureSensitivity.Percent = 500;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 500;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(0, config.UiSettings.GestureHint.DisplayDurationMs);
        Assert.Equal(64, config.UiSettings.GestureHint.HorizontalPadding);
        Assert.Equal(200, config.UiSettings.GestureSensitivity.Percent);
        Assert.Equal(210, config.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData(-100, 0)]
    [InlineData(0, 0)]
    [InlineData(300, 300)]
    [InlineData(5000, 5000)]
    [InlineData(5001, 5000)]
    [InlineData(10000, 5000)]
    public void Normalize_ClampsLevelOsdDisplayDurationToZeroThroughFiveThousand(int input, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.DisplayDurationMs = input;
        config.UiSettings.LevelOsd.Brightness.DisplayDurationMs = input;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.LevelOsd.Volume.DisplayDurationMs);
        Assert.Equal(expected, config.UiSettings.LevelOsd.Brightness.DisplayDurationMs);
    }

    [Fact]
    public void Normalize_DefaultsLevelOsdDisplayDurationToThreeHundred()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig());

        Assert.Equal(300, normalized.UiSettings.LevelOsd.Volume.DisplayDurationMs);
        Assert.Equal(300, normalized.UiSettings.LevelOsd.Brightness.DisplayDurationMs);
    }

    [Fact]
    public void Normalize_ClampsHintHeightPercentToTwoThroughTwentyFive()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.HeightPercent = 1;

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(2, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 26;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 99;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 25;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);
    }

    [Fact]
    public void Normalize_ClampsHintHorizontalPaddingToZeroThroughSixtyFour()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.HorizontalPadding = -5;

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(0, config.UiSettings.GestureHint.HorizontalPadding);
    }

    [Fact]
    public void Normalize_KeepsCornerRadiusWithinHalfOfTheOsdSize()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.Width = 120;
        config.UiSettings.LevelOsd.Volume.HeightPercent = 50;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 50;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(50, config.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData("#ff112233", "#112233")]
    [InlineData("#FFBDBDBD", "#BDBDBD")]
    [InlineData("#FF87CEEB", "#87CEEB")]
    public void Normalize_StripsTheOpaqueAlphaPrefixFromTrailColors(string source, string expected)
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.InactiveColor = $" {source} ";
        config.UiSettings.MouseTrail.ActiveColor = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.MouseTrail.InactiveColor);
        Assert.Equal(expected, config.UiSettings.MouseTrail.ActiveColor);
    }

    [Fact]
    public void Normalize_FallsBackToTheDefaultTrailColorWhenBlank()
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.ActiveColor = "  ";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(new MouseTrailUiSettings().ActiveColor, config.UiSettings.MouseTrail.ActiveColor);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("SYSTEM")]
    public void Normalize_NormalizesInvalidAppearanceThemeToSystem(string theme)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.Theme = theme));

        Assert.Equal(GestureConfigContract.AppearanceThemes.System, config.UiSettings.Appearance.Theme);
    }

    [Theory]
    [InlineData("fluent")]
    [InlineData(" FLUENT ")]
    public void Normalize_AcceptsFluentOverlayAppearanceTheme(string theme)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui =>
            {
                ui.GestureHint.AppearanceTheme = theme;
                ui.LevelOsd.Volume.AppearanceTheme = theme;
            }));

        Assert.Equal(GestureConfigContract.OverlayAppearanceThemes.Fluent, config.UiSettings.GestureHint.AppearanceTheme);
        Assert.Equal(GestureConfigContract.OverlayAppearanceThemes.Fluent, config.UiSettings.LevelOsd.Volume.AppearanceTheme);
    }

    [Theory]
    [InlineData(0, 200)]
    [InlineData(256, 256)]
    [InlineData(999, 420)]
    public void Normalize_ClampsSidebarWidth(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Sidebar.Width = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Sidebar.Width);
    }

    [Fact]
    public void Normalize_DefaultsSidebarIconOnlyToFalse()
    {
        var config = new GestureConfig();
        config.UiSettings.Sidebar.IconOnly = true;

        GestureConfigNormalizer.Normalize(config);

        Assert.True(config.UiSettings.Sidebar.IconOnly);
        Assert.Equal(256, config.UiSettings.Sidebar.Width);

        var defaults = GestureConfigNormalizer.Normalize(new GestureConfig());
        Assert.False(defaults.UiSettings.Sidebar.IconOnly);
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(20, 20)]
    [InlineData(200, 80)]
    public void Normalize_ClampsSidebarRevealDistance(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Sidebar.RevealDistance = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Sidebar.RevealDistance);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(500, 500)]
    [InlineData(3000, 3000)]
    [InlineData(3001, 3000)]
    public void Normalize_ClampsSidebarRailHoverDelay(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Sidebar.RailHoverDelay = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Sidebar.RailHoverDelay);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 5)]
    [InlineData(16, 16)]
    [InlineData(40, 16)]
    public void Normalize_ClampsEdgeClickThickness(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.EdgeClickThickness = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.AppBehavior.EdgeClickThickness);
    }

    [Fact]
    public void Normalize_FallsBackForUnknownContractValues()
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.CloseButtonBehavior = "unknown";
        config.UiSettings.AppBehavior.StartMode = "sometimes";
        config.UiSettings.AppBehavior.TargetWindowMode = "somewhere";
        config.UiSettings.AppBehavior.WebViewRelease = "someday";
        config.UiSettings.AppBehavior.WebViewReleaseMinutes = 5000;
        config.UiSettings.Appearance.Theme = "neon";
        config.UiSettings.Update.Source = "GitHub";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTray,
            config.UiSettings.AppBehavior.CloseButtonBehavior);
        Assert.Equal(
            GestureConfigContract.AppStartModes.Normal,
            config.UiSettings.AppBehavior.StartMode);
        Assert.Equal(
            GestureConfigContract.WindowTargetModes.StartWindow,
            config.UiSettings.AppBehavior.TargetWindowMode);
        Assert.Equal(
            GestureConfigContract.WebViewReleaseModes.Immediate,
            config.UiSettings.AppBehavior.WebViewRelease);
        Assert.Equal(1440, config.UiSettings.AppBehavior.WebViewReleaseMinutes);
        Assert.Equal(GestureConfigContract.AppearanceThemes.System, config.UiSettings.Appearance.Theme);
        Assert.Equal(GestureConfigContract.UpdateSources.GitHub, config.UiSettings.Update.Source);
    }

    [Theory]
    [InlineData(GestureConfigContract.WebViewReleaseModes.FiveMinutes, 5)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.TenMinutes, 10)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.ThirtyMinutes, 30)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.Custom, 90)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.Never, 1)]
    public void Normalize_KeepsKnownWebViewReleaseModes(string mode, int minutes)
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.WebViewRelease = mode;
        config.UiSettings.AppBehavior.WebViewReleaseMinutes = minutes;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(mode, config.UiSettings.AppBehavior.WebViewRelease);
        Assert.Equal(minutes, config.UiSettings.AppBehavior.WebViewReleaseMinutes);
    }

    [Fact]
    public void Normalize_FallsBackForUnknownAppearanceColorSettings()
    {
        var config = new GestureConfig();
        config.UiSettings.Appearance.ColorSource = "wallpaper";
        config.UiSettings.Appearance.SeedColor = "#12345";
        config.UiSettings.Appearance.SchemeVariant = "rainbow";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(
            GestureConfigContract.AppearanceColorSources.Preset,
            config.UiSettings.Appearance.ColorSource);
        Assert.Equal("#529EF1", config.UiSettings.Appearance.SeedColor);
        Assert.Equal(
            GestureConfigContract.AppearanceSchemeVariants.TonalSpot,
            config.UiSettings.Appearance.SchemeVariant);
    }

    [Fact]
    public void Normalize_FallsBackToDefaultUiStyleWhenMissingOrNull()
    {
        var config = new GestureConfig();

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);

        var withNull = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = null!));
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, withNull.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("default", "default")]
    [InlineData(" DEFAULT ", "default")]
    [InlineData("line", "line")]
    [InlineData(" FILLED ", "filled")]
    [InlineData("Auto", "auto")]
    public void Normalize_AcceptsValidAppearanceIconVariants(string source, string expected)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = source));

        Assert.Equal(expected, config.UiSettings.Appearance.IconVariant);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("outline")]
    [InlineData("filled-icon")]
    [InlineData("线条")]
    public void Normalize_FallsBackToDefaultForInvalidAppearanceIconVariant(string source)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = source));

        Assert.Equal(GestureConfigContract.IconVariants.Default, config.UiSettings.Appearance.IconVariant);
    }

    [Fact]
    public void Normalize_FallsBackToDefaultWhenAppearanceIconVariantIsNull()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = null!));

        Assert.Equal(GestureConfigContract.IconVariants.Default, config.UiSettings.Appearance.IconVariant);
    }

    [Theory]
    [InlineData("fluent", "fluent")]
    [InlineData("  Expressive-2  ", "expressive-2")]
    [InlineData("my-style-2", "my-style-2")]
    public void Normalize_PreservesWellFormedUiStyleIds(string source, string expected)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = source));

        Assert.Equal(expected, config.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad style")]
    [InlineData("bad_style")]
    [InlineData("bad/style")]
    [InlineData("风格")]
    public void Normalize_FallsBackForMalformedUiStyleIds(string source)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = source));

        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);
    }

    [Fact]
    public void Normalize_FallsBackForOverlongUiStyleId()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = new string('a', 33)));

        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("#529ef1", "#529EF1")]
    [InlineData("5af", "#55AAFF")]
    [InlineData(" #009688 ", "#009688")]
    [InlineData("#GGGGGG", "#529EF1")]
    public void Normalize_ValidatesSeedColor(string source, string expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Appearance.SeedColor = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Appearance.SeedColor);
    }
}
