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
    [InlineData("segmented", "fluent", "Segmented")]
    [InlineData("ring", "default", "Ring")]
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
    [InlineData("segmented", "segmented")]
    [InlineData(" RING ", "ring")]
    [InlineData("unknown", "follow")]
    public void NormalizeTheme_AcceptsFluentAndFallsBackToFollow(string value, string expected)
    {
        Assert.Equal(expected, OverlayThemePalette.NormalizeTheme(value));
    }

    [Fact]
    public void FluentMetrics_MatchWebPresetsAndKeepExistingStyles()
    {
        Assert.Equal((320, 64), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Fluent));
        Assert.Equal(14, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Fluent));
        Assert.Equal((48, 8), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Fluent));

        Assert.Equal((260, 120), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Classic));
        Assert.Equal((292, 156), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Expressive));
        Assert.Equal((312, 54), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Minimal));
        Assert.Equal((184, 144), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Segmented));
        Assert.Equal((168, 168), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Ring));
        Assert.Equal(20, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Classic));
        Assert.Equal(28, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Expressive));
        Assert.Equal(27, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Minimal));
        Assert.Equal(28, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Segmented));
        Assert.Equal(40, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Ring));
        Assert.Equal((64, 16), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Classic));
        Assert.Equal((88, 32), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Expressive));
        Assert.Equal((56, 28), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Minimal));
        // 极简分段与环形进度仅用于音量/亮度 OSD，手势提示回退经典单行预设。
        Assert.Equal((64, 16), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Segmented));
        Assert.Equal((64, 16), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Ring));
    }
}
