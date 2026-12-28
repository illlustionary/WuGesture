using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class GestureHintRendererTests
{
    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void Draw_DirectionSymbols_RendersVisibleArrowsInsideBounds(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100
        });
        renderer.ShowDirectionSymbols("↑→↓←", new Point(400, 300));

        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        renderer.Render(graphics, bounds);

        Assert.True(bounds.Width > 0 && bounds.Height > 0);
        Assert.Equal(0, CountOpaquePixelsOutside(bitmap, Rectangle.Inflate(bounds, 4, 4), Rectangle.Inflate(bounds, 4, 4)));
        Assert.True(CountGreenTextPixels(bitmap, bounds) > 0, $"theme={theme} bounds={bounds}");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void Draw_LongDirectionSymbols_ExpandsHorizontallyWithoutTruncation(string theme)
    {
        var presetHeight = ResolvePresetHeight(theme);
        var shortBounds = RenderDirectionSymbols(theme, BuildArrowString(10), out var shortPixels);
        var longBounds = RenderDirectionSymbols(theme, BuildArrowString(20), out var longPixels);

        Assert.True(longBounds.Width > shortBounds.Width, $"theme={theme} long={longBounds.Width} short={shortBounds.Width}");
        Assert.True(longBounds.Width > Screen.Width / 10, $"hint width should adapt to content; theme={theme} long={longBounds.Width}");
        Assert.True(longBounds.Height >= presetHeight, $"theme={theme} height={longBounds.Height} preset={presetHeight}");
        Assert.True(longPixels > shortPixels * 1.5, $"arrows must not be ellipsized; theme={theme} long={longPixels} short={shortPixels}");
        Assert.True(
            longBounds.Left >= 0 && longBounds.Top >= 0 && longBounds.Right <= Screen.Width && longBounds.Bottom <= Screen.Height,
            $"theme={theme} bounds={longBounds}");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_LargeFontDirectionSymbols_AdaptsHeightAtLeastPreset(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HeightPercent = 5,
            FontSize = 48f,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100
        });
        renderer.ShowDirectionSymbols(BuildArrowString(20), new Point(400, 300));

        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        var style = renderer.ResolveCardStyle();
        var presetHeight = OverlayMetrics.GetGestureHintPreset(style).Height;

        Assert.True(bounds.Height >= presetHeight, $"theme={theme} height={bounds.Height} preset={presetHeight}");
        if (presetHeight < 80)
        {
            Assert.True(bounds.Height > presetHeight, $"large font should grow height; theme={theme} height={bounds.Height} preset={presetHeight}");
        }

        renderer.Render(graphics, bounds);
        Assert.True(CountGreenTextPixels(bitmap, bounds) > 0, $"theme={theme} bounds={bounds}");
    }

    [Fact]
    public void ResolveBounds_DirectionSymbols_ClampsAdaptiveSizeToWorkArea()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            HeightPercent = 5,
            FontSize = 48f
        });
        renderer.ShowDirectionSymbols(BuildArrowString(20), new Point(150, 150));
        var workArea = new Rectangle(50, 40, 300, 200);

        var bounds = renderer.ResolveBounds(graphics, Screen, workArea);

        Assert.True(bounds.Width <= workArea.Width, $"bounds={bounds} workArea={workArea}");
        Assert.True(bounds.Height <= workArea.Height, $"bounds={bounds} workArea={workArea}");
        Assert.True(
            bounds.Left >= workArea.Left && bounds.Top >= workArea.Top &&
            bounds.Right <= workArea.Right && bounds.Bottom <= workArea.Bottom,
            $"bounds={bounds} workArea={workArea}");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void Draw_EasterEggPhrase_RendersChineseTextWithAdaptiveBoundsAndNonSymbolFont(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100,
            HeightPercent = 5
        });
        renderer.ShowEasterEggPhrase(UnmatchedGestureHint.EasterEggPhrases[0], new Point(400, 300));

        Assert.True(renderer.IsDirectionSymbolsHint);
        Assert.True(renderer.IsEasterEggPhraseHint);
        Assert.False(renderer.IsTiming);
        Assert.NotEqual("Segoe UI Symbol", renderer.ActiveTitleFontFamily);

        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        var presetHeight = OverlayMetrics.GetGestureHintPreset(renderer.ResolveCardStyle()).Height;
        Assert.True(bounds.Width > Screen.Width / 10, $"theme={theme} bounds={bounds}");
        Assert.True(bounds.Height >= presetHeight, $"theme={theme} bounds={bounds}");
        Assert.True(bounds.Width < Screen.Width, $"theme={theme} bounds={bounds}");

        renderer.Render(graphics, bounds);

        Assert.Equal(0, CountOpaquePixelsOutside(bitmap, Rectangle.Inflate(bounds, 4, 4), Rectangle.Inflate(bounds, 4, 4)));
        Assert.True(CountGreenTextPixels(bitmap, bounds) > 0, $"theme={theme} bounds={bounds}");
        Assert.True(renderer.Clear());
        Assert.False(renderer.IsDirectionSymbolsHint);
        Assert.False(renderer.IsEasterEggPhraseHint);
    }

    [Fact]
    public void ResolveBounds_EasterEggPhrase_IgnoresFixedWidthHeightAndFitsAllPhrases()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            HeightPercent = 5,
            FontSize = 22f
        });

        var widths = new List<int>();
        foreach (var phrase in UnmatchedGestureHint.EasterEggPhrases)
        {
            renderer.ShowEasterEggPhrase(phrase, new Point(400, 300));
            var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
            widths.Add(bounds.Width);
            Assert.True(bounds.Width > Screen.Width / 10, $"phrase={phrase} bounds={bounds}");
            Assert.True(bounds.Right <= Screen.Width && bounds.Bottom <= Screen.Height, $"phrase={phrase} bounds={bounds}");
        }

        Assert.True(widths[0] > 0 && widths[1] > 0);
    }
}
