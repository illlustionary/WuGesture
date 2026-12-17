namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class OsdIconLibraryTests
{
    [Theory]
    [InlineData(OsdIconNames.VolumeMute, 2)]
    [InlineData(OsdIconNames.VolumeLow, 2)]
    [InlineData(OsdIconNames.VolumeMedium, 3)]
    [InlineData(OsdIconNames.VolumeHigh, 4)]
    public void EmbeddedVolumeIcons_ParseIntoDrawableGeometry(string name, int expectedShapes)
    {
        var icon = OsdIconLibrary.GetIcon(name);

        Assert.NotNull(icon);
        Assert.Equal(24f, icon!.ViewBox.Width);
        Assert.Equal(24f, icon.ViewBox.Height);
        Assert.Equal(expectedShapes, icon.Shapes.Count);
        Assert.All(icon.Shapes, shape => Assert.True(shape.Path.PointCount > 0));
        Assert.All(icon.Shapes, shape => Assert.True(shape.Style.Fill.IsCurrentColor));
        Assert.All(icon.Shapes, shape => Assert.True(shape.Style.Stroke.IsNone));
    }

    [Theory]
    [InlineData(0, false, OsdIconNames.VolumeMute)]
    [InlineData(0, true, OsdIconNames.VolumeMute)]
    [InlineData(38, true, OsdIconNames.VolumeMute)]
    [InlineData(-5, false, OsdIconNames.VolumeMute)]
    [InlineData(1, false, OsdIconNames.VolumeLow)]
    [InlineData(33, false, OsdIconNames.VolumeLow)]
    [InlineData(34, false, OsdIconNames.VolumeMedium)]
    [InlineData(66, false, OsdIconNames.VolumeMedium)]
    [InlineData(67, false, OsdIconNames.VolumeHigh)]
    [InlineData(100, false, OsdIconNames.VolumeHigh)]
    [InlineData(150, false, OsdIconNames.VolumeHigh)]
    public void GetVolumeIconName_MapsVolumeBands(int value, bool muted, string expected)
    {
        Assert.Equal(expected, OsdIconLibrary.GetVolumeIconName(value, muted));
    }

    [Fact]
    public void TryDraw_RendersPixelsWithTheRequestedColor()
    {
        using var bitmap = new Bitmap(48, 48);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);

        var drew = OsdIconLibrary.TryDraw(
            graphics,
            new Rectangle(0, 0, 48, 48),
            Color.Red,
            OsdIconNames.VolumeHigh);

        Assert.True(drew);
        Assert.True(CountPixels(bitmap, pixel => pixel.A > 200 && pixel.R > 200 && pixel.G < 60 && pixel.B < 60) > 0);
        Assert.Equal(0, CountPixels(bitmap, pixel => pixel.A > 0 && pixel.R < 40 && pixel.G < 40 && pixel.B < 40));
    }

    [Fact]
    public void TryDraw_LeavesPaddingSoOuterStrokesAreNotClipped()
    {
        using var bitmap = new Bitmap(48, 48);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);

        Assert.True(OsdIconLibrary.TryDraw(
            graphics,
            new Rectangle(0, 0, 48, 48),
            Color.White,
            OsdIconNames.VolumeHigh));

        Assert.Equal(0, CountBorderPixels(bitmap, 2));
    }

    [Fact]
    public void TryDraw_ReturnsFalseForUnknownIcon()
    {
        using var bitmap = new Bitmap(48, 48);
        using var graphics = Graphics.FromImage(bitmap);

        Assert.False(OsdIconLibrary.TryDraw(graphics, new Rectangle(0, 0, 48, 48), Color.White, "not-an-icon"));
    }

    [Fact]
    public void ParseSvg_RejectsDocumentWithoutDrawableShapes()
    {
        Assert.Throws<FormatException>(() => OsdSvgParser.Parse(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"></svg>"));
    }

    [Fact]
    public void Parse_HandlesAbsoluteRelativeAndCloseCommands()
    {
        using var path = SvgPathParser.Parse("M2 2 L12 2 v8 h-4 l-2 2 Z");
        var bounds = path.GetBounds();

        Assert.Equal(2f, bounds.Left, 3);
        Assert.Equal(2f, bounds.Top, 3);
        Assert.Equal(12f, bounds.Right, 3);
        Assert.Equal(12f, bounds.Bottom, 3);
    }

    [Fact]
    public void Parse_ApproximatesEllipticalArc()
    {
        using var path = SvgPathParser.Parse("M0 0 A5 5 0 0 1 10 0");
        var bounds = path.GetBounds();

        Assert.Equal(10f, bounds.Width, 2);
        Assert.Equal(5f, bounds.Height, 2);
    }

    [Fact]
    public void Parse_RejectsUnsupportedPathCommand()
    {
        Assert.Throws<FormatException>(() => SvgPathParser.Parse("M0 0 X 5 5"));
    }

    private static int CountBorderPixels(Bitmap bitmap, int thickness)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (x >= thickness && x < bitmap.Width - thickness &&
                    y >= thickness && y < bitmap.Height - thickness)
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

    private static int CountPixels(Bitmap bitmap, Func<Color, bool> predicate)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (predicate(bitmap.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }
}
