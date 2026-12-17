using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class GestureHintRendererTests
{
    private static readonly Rectangle Screen = new(0, 0, 800, 600);

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    public void ResolveBounds_ShrinksWhenGesturePathIsHidden(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);

        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme, ShowGesturePath = true });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var shownBounds = renderer.ResolveBounds(graphics, Screen, Screen);

        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme, ShowGesturePath = false });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var hiddenBounds = renderer.ResolveBounds(graphics, Screen, Screen);

        Assert.True(shownBounds.Width > hiddenBounds.Width, $"expected {shownBounds.Width} > {hiddenBounds.Width}");
        Assert.Equal(shownBounds.Height, hiddenBounds.Height);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    public void Draw_WithGesturePathHidden_RendersOnlyInsideShrunkBounds(string theme)
    {
        using var shownBitmap = new Bitmap(Screen.Width, Screen.Height);
        using var shownGraphics = Graphics.FromImage(shownBitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme, ShowGesturePath = true });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var shownBounds = renderer.ResolveBounds(shownGraphics, Screen, Screen);
        renderer.Render(shownGraphics, shownBounds);
        var shownPixels = CountOpaquePixels(shownBitmap, Rectangle.Inflate(shownBounds, 4, 4));

        using var hiddenBitmap = new Bitmap(Screen.Width, Screen.Height);
        using var hiddenGraphics = Graphics.FromImage(hiddenBitmap);
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme, ShowGesturePath = false });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var hiddenBounds = renderer.ResolveBounds(hiddenGraphics, Screen, Screen);
        renderer.Render(hiddenGraphics, hiddenBounds);
        var allowedBounds = Rectangle.Inflate(hiddenBounds, 4, 4);
        var hiddenPixels = CountOpaquePixels(hiddenBitmap, allowedBounds);

        Assert.True(shownPixels > 0, $"shown={shownPixels} hidden={hiddenPixels} bounds={shownBounds}");
        Assert.True(hiddenPixels > 0, $"shown={shownPixels} hidden={hiddenPixels} bounds={hiddenBounds}");
        Assert.True(shownPixels > hiddenPixels, $"expected {shownPixels} > {hiddenPixels}");
        Assert.Equal(0, CountOpaquePixelsOutside(hiddenBitmap, Rectangle.Inflate(shownBounds, 4, 4), allowedBounds));
    }

    [Fact]
    public void Clear_RemovesPreviewHintImmediatelyAndStopsTiming()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { DisplayDurationMs = 5000, FadeDurationMs = 1000 });
        renderer.Show("未执行的预览规则", new Point(400, 300), autoHide: false, "↗");

        Assert.True(renderer.HasHint);
        Assert.NotNull(renderer.GetBounds(graphics, Screen));

        Assert.True(renderer.Clear());
        Assert.False(renderer.HasHint);
        Assert.Null(renderer.GetBounds(graphics, Screen));
        Assert.False(renderer.IsTiming);
        Assert.Equal(byte.MaxValue, renderer.Opacity);
        Assert.False(renderer.Clear());
    }

    [Fact]
    public void Clear_WhileAutoHideScheduled_StopsTimingWithoutWaitingConfiguredDuration()
    {
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { DisplayDurationMs = 5000, FadeDurationMs = 1000 });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: true, "↗");

        Assert.True(renderer.HasHint);
        Assert.True(renderer.IsTiming);

        Assert.True(renderer.Clear());
        Assert.False(renderer.HasHint);
        Assert.False(renderer.IsTiming);
        Assert.Equal(byte.MaxValue, renderer.Opacity);
    }

    [Fact]
    public void ShowWithAutoHide_KeepsConfiguredDisplayTimingForNormalHints()
    {
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { DisplayDurationMs = 1800, FadeDurationMs = 240 });

        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: true, "↗");
        Assert.True(renderer.HasHint);
        Assert.True(renderer.IsTiming);
        Assert.True(renderer.TryExtendAutoHide());

        renderer.Show("切换下一个标签页", new Point(400, 300), autoHide: false, "↘");
        Assert.True(renderer.HasHint);
        Assert.False(renderer.IsTiming);
        Assert.False(renderer.IsDirectionSymbolsHint);
    }

    [Fact]
    public void ShowDirectionSymbols_MarksDirectionHintWithoutAutoHide()
    {
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { DisplayDurationMs = 5000, FadeDurationMs = 1000 });

        renderer.ShowDirectionSymbols("↑→", new Point(400, 300));

        Assert.True(renderer.HasHint);
        Assert.True(renderer.IsDirectionSymbolsHint);
        Assert.False(renderer.IsTiming);
        Assert.True(renderer.Clear());
        Assert.False(renderer.HasHint);
        Assert.False(renderer.IsDirectionSymbolsHint);

        renderer.ShowDirectionSymbols("←", new Point(400, 300));
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        Assert.False(renderer.IsDirectionSymbolsHint);
    }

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

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HorizontalPaddingExpandsWidth(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        const string title = "切换上一个标签页水平内边距测试";

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = 4,
            ShowGesturePath = false
        });
        renderer.Show(title, new Point(400, 300), autoHide: false);
        var narrow = renderer.ResolveBounds(graphics, Screen, Screen);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = 36,
            ShowGesturePath = false
        });
        renderer.Show(title, new Point(400, 300), autoHide: false);
        var wide = renderer.ResolveBounds(graphics, Screen, Screen);

        // 左右各增加 32 DIP，总宽度至少增加 60（留出取整容差）。
        Assert.True(
            wide.Width >= narrow.Width + 60,
            $"theme={theme} narrow={narrow.Width} wide={wide.Width}");
    }

    [Fact]
    public void Draw_HorizontalPaddingMovesTextInsideBounds()
    {
        const string title = "测试水平内边距";
        var narrowBounds = RenderRuleHint("classic", 4, title, out var narrowMinTextX);
        var wideBounds = RenderRuleHint("classic", 40, title, out var wideMinTextX);

        var narrowInset = narrowMinTextX - narrowBounds.Left;
        var wideInset = wideMinTextX - wideBounds.Left;

        Assert.True(narrowInset >= 0, $"narrow inset={narrowInset} bounds={narrowBounds}");
        Assert.True(wideInset >= 30, $"wide inset={wideInset} bounds={wideBounds}");
        Assert.True(wideInset > narrowInset, $"narrow inset={narrowInset} wide inset={wideInset}");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HeightPercentProducesMonotonicHeightAcrossRange(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        var percents = new[] { 2, 5, 10, 15, 20, 25 };
        var heights = new List<int>();

        foreach (var percent in percents)
        {
            renderer.ApplySettings(new GestureHintUiSettings
            {
                AppearanceTheme = theme,
                HeightPercent = percent
            });
            renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
            heights.Add(renderer.ResolveBounds(graphics, Screen, workArea).Height);
        }

        for (var index = 1; index < heights.Count; index++)
        {
            Assert.True(
                heights[index] > heights[index - 1],
                $"theme={theme} percent={percents[index]} height={heights[index]} previous={heights[index - 1]}");
        }

        // 默认高度百分比 5 与显式 5 一致，约等于工作区高度的 5%。
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var defaultHeight = renderer.ResolveBounds(graphics, Screen, workArea).Height;
        Assert.Equal(heights[1], defaultHeight);
        Assert.InRange(defaultHeight, 50, 58);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HeightPercentClampsToTwoThroughTwentyFive(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);

        int ResolveHeight(int percent)
        {
            renderer.ApplySettings(new GestureHintUiSettings
            {
                AppearanceTheme = theme,
                HeightPercent = percent
            });
            renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
            return renderer.ResolveBounds(graphics, Screen, workArea).Height;
        }

        Assert.Equal(ResolveHeight(2), ResolveHeight(1));
        Assert.Equal(ResolveHeight(25), ResolveHeight(26));
        Assert.Equal(ResolveHeight(25), ResolveHeight(99));
    }

    [Theory]
    [InlineData("classic", 16f)]
    [InlineData("expressive", 32f)]
    [InlineData("fluent", 8f)]
    public void ResolveCornerRadius_FollowPresetUsesPresetRadius(string theme, float expected)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            CornerRadiusFollowPreset = true,
            CornerRadius = 60f,
            HeightPercent = 20
        });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var bounds = renderer.ResolveBounds(graphics, Screen, workArea);

        Assert.Equal(expected, renderer.ResolveCornerRadius(bounds, renderer.ResolveCardStyle()), 3);
    }

    [Fact]
    public void ResolveCornerRadius_CustomValueUsesConfiguredRadiusIncludingZero()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        var bounds = new Rectangle(0, 0, 300, 100);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            CornerRadiusFollowPreset = false,
            CornerRadius = 42f
        });
        Assert.Equal(42f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            CornerRadiusFollowPreset = false,
            CornerRadius = 0f
        });
        Assert.Equal(0f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);

        // 旧配置 0 哨兵归一化为跟随预设；极简胶囊仍为高度一半。
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "minimal",
            CornerRadius = 0f,
            HeightPercent = 20
        });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false);
        var minimalBounds = renderer.ResolveBounds(graphics, Screen, workArea);
        Assert.Equal(minimalBounds.Height / 2f, renderer.ResolveCornerRadius(minimalBounds, OverlayCardStyle.Minimal), 3);
    }

    private static Rectangle RenderRuleHint(string theme, int horizontalPadding, string title, out int minTextX)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = horizontalPadding,
            ShowGesturePath = false,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100
        });
        renderer.Show(title, new Point(400, 300), autoHide: false);
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        renderer.Render(graphics, bounds);

        minTextX = int.MaxValue;
        for (var y = Math.Max(0, bounds.Top); y < Math.Min(bitmap.Height, bounds.Bottom); y++)
        {
            for (var x = Math.Max(0, bounds.Left); x < Math.Min(bitmap.Width, bounds.Right); x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 0 && pixel.G > 120 && pixel.R < 100 && pixel.B < 100)
                {
                    minTextX = Math.Min(minTextX, x);
                }
            }
        }

        Assert.True(minTextX != int.MaxValue, $"expected rendered text pixels for theme={theme} padding={horizontalPadding}");
        return bounds;
    }

    private static int ResolvePresetHeight(string theme)
    {
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme });
        return OverlayMetrics.GetGestureHintPreset(renderer.ResolveCardStyle()).Height;
    }

    private static Rectangle RenderDirectionSymbols(string theme, string symbols, out int greenPixels)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HeightPercent = 5,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100
        });
        renderer.ShowDirectionSymbols(symbols, new Point(400, 300));
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        renderer.Render(graphics, bounds);
        greenPixels = CountGreenTextPixels(bitmap, bounds);
        return bounds;
    }

    private static string BuildArrowString(int count)
    {
        const string arrows = "↑↗→↘↓↙←↖";
        return new string(Enumerable.Range(0, count).Select(index => arrows[index % arrows.Length]).ToArray());
    }

    private static int CountGreenTextPixels(Bitmap bitmap, Rectangle bounds)
    {
        var count = 0;
        for (var y = Math.Max(0, bounds.Top); y < Math.Min(bitmap.Height, bounds.Bottom); y++)
        {
            for (var x = Math.Max(0, bounds.Left); x < Math.Min(bitmap.Width, bounds.Right); x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 0 && pixel.G > 120 && pixel.R < 100 && pixel.B < 100)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountOpaquePixels(Bitmap bitmap, Rectangle searchBounds)
    {
        return CountOpaquePixelsOutside(bitmap, searchBounds, Rectangle.Empty);
    }

    private static int CountOpaquePixelsOutside(Bitmap bitmap, Rectangle searchBounds, Rectangle allowed)
    {
        var count = 0;
        for (var y = Math.Max(0, searchBounds.Top); y < Math.Min(bitmap.Height, searchBounds.Bottom); y++)
        {
            for (var x = Math.Max(0, searchBounds.Left); x < Math.Min(bitmap.Width, searchBounds.Right); x++)
            {
                if (allowed.Contains(x, y))
                {
                    continue;
                }

                if (bitmap.GetPixel(x, y).A > 0)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
