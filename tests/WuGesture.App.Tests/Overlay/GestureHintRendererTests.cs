using System.Drawing;

namespace WuGesture.App.Tests;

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
