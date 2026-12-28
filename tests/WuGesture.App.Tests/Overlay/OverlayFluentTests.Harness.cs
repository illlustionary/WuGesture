using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class OverlayFluentTests
{
    private static AppearanceUiSettings CreateAppearance(string uiStyle, string theme)
    {
        return new AppearanceUiSettings
        {
            UiStyle = uiStyle,
            Theme = theme,
            OverlayPalette = new OverlayPaletteUiSettings
            {
                Light = new OverlayPaletteColorsUiSettings
                {
                    Surface = "#F8F9FF",
                    OnSurface = "#191C20",
                    OnSurfaceVariant = "#43474E",
                    SurfaceContainerHigh = "#E7E8EE",
                    Primary = "#38608F",
                    OnPrimary = "#FFFFFF",
                    PrimaryContainer = "#D2E4FF",
                    OnPrimaryContainer = "#1D4875",
                    SecondaryContainer = "#D7E3F8",
                    OnSecondaryContainer = "#3C4858",
                    Tertiary = "#6C5677",
                    OnTertiary = "#FFFFFF",
                    TertiaryContainer = "#F4D9FF",
                    OnTertiaryContainer = "#533F5F"
                },
                Dark = new OverlayPaletteColorsUiSettings
                {
                    Surface = "#111418",
                    OnSurface = "#E1E2E8",
                    OnSurfaceVariant = "#C3C6CF",
                    SurfaceContainerHigh = "#272A2F",
                    Primary = "#A2C9FE",
                    OnPrimary = "#00325A",
                    PrimaryContainer = "#1D4875",
                    OnPrimaryContainer = "#D2E4FF",
                    SecondaryContainer = "#3C4858",
                    OnSecondaryContainer = "#D7E3F8",
                    Tertiary = "#D8BDE4",
                    OnTertiary = "#3C2947",
                    TertiaryContainer = "#533F5F",
                    OnTertiaryContainer = "#F4D9FF"
                }
            }
        };
    }

    private static int CountNonTransparentPixels(Bitmap bitmap, Rectangle searchBounds)
    {
        var count = 0;
        for (var y = Math.Max(0, searchBounds.Top); y < Math.Min(bitmap.Height, searchBounds.Bottom); y++)
        {
            for (var x = Math.Max(0, searchBounds.Left); x < Math.Min(bitmap.Width, searchBounds.Right); x++)
            {
                if (bitmap.GetPixel(x, y).A > 0)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
