using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed partial class OverlayFluentTests
{
    private static readonly Rectangle Screen = new(0, 0, 800, 600);

    [Theory]
    [InlineData("fluent", "default", "Fluent")]
    [InlineData(" FLUENT ", "expressive", "Fluent")]
    [InlineData("follow", "fluent", "Fluent")]
    [InlineData("follow", " FLUENT ", "Fluent")]
    [InlineData("follow", "expressive", "Expressive")]
    [InlineData("follow", "default", "Classic")]
    [InlineData("follow", null, "Classic")]
    [InlineData("minimal", "fluent", "Minimal")]
    [InlineData("classic", "fluent", "Classic")]
    [InlineData("unknown", "fluent", "Fluent")]
    public void ResolveCardStyle_MapsFluentAndKeepsExistingMappings(
        string theme,
        string? uiStyle,
        string expectedStyle)
    {
        Assert.Equal(
            Enum.Parse<OverlayCardStyle>(expectedStyle),
            OverlayThemePalette.ResolveCardStyle(theme, uiStyle));
    }

    [Theory]
    [InlineData("fluent", "fluent")]
    [InlineData(" FLUENT ", "fluent")]
    [InlineData("minimal", "minimal")]
    [InlineData("unknown", "follow")]
    public void NormalizeTheme_AcceptsFluentAndFallsBackToFollow(string value, string expected)
    {
        Assert.Equal(expected, OverlayThemePalette.NormalizeTheme(value));
    }

    [Fact]
    public void FluentMetrics_MatchWebPresetsAndKeepExistingStyles()
    {
        Assert.Equal((300, 56), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Fluent));
        Assert.Equal(8, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Fluent));
        Assert.Equal((48, 8), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Fluent));

        Assert.Equal((260, 120), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Classic));
        Assert.Equal((240, 220), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Expressive));
        Assert.Equal((300, 64), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Minimal));
        Assert.Equal(20, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Classic));
        Assert.Equal(32, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Expressive));
        Assert.Equal(32, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Minimal));
        Assert.Equal((64, 16), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Classic));
        Assert.Equal((88, 32), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Expressive));
        Assert.Equal((56, 28), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Minimal));
    }
}
