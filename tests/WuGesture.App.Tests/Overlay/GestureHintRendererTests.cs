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
