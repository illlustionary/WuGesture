using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class GestureHintRendererTests
{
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

    private static Rectangle RenderHintInkBounds(
        string theme,
        string title,
        string? gesturePath,
        bool showGesturePath,
        int horizontalPadding,
        out int minTextX,
        out int maxTextX)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = horizontalPadding,
            ShowGesturePath = showGesturePath,
            TextColor = "#00FF00",
            BackgroundColor = "#000000",
            BackgroundOpacity = 100
        });
        renderer.Show(title, new Point(400, 300), autoHide: false, gesturePath);
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);
        renderer.Render(graphics, bounds);

        minTextX = int.MaxValue;
        maxTextX = -1;
        for (var y = Math.Max(0, bounds.Top); y < Math.Min(bitmap.Height, bounds.Bottom); y++)
        {
            for (var x = Math.Max(0, bounds.Left); x < Math.Min(bitmap.Width, bounds.Right); x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 0 && pixel.G > 120 && pixel.R < 100 && pixel.B < 100)
                {
                    minTextX = Math.Min(minTextX, x);
                    maxTextX = Math.Max(maxTextX, x);
                }
            }
        }

        Assert.True(maxTextX >= minTextX, $"expected rendered text pixels for theme={theme}");
        return bounds;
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
