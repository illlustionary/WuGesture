using System.Drawing.Drawing2D;

namespace WuGesture.App;

internal static class OsdIconNames
{
    public const string VolumeMute = "volume-mute";
    public const string VolumeLow = "volume-low";
    public const string VolumeMedium = "volume-medium";
    public const string VolumeHigh = "volume-high";
}

internal sealed class OsdIcon : IDisposable
{
    public OsdIcon(RectangleF viewBox, IReadOnlyList<OsdShape> shapes)
    {
        ViewBox = viewBox;
        Shapes = shapes;
        ContentBounds = ComputeContentBounds(shapes, viewBox);
    }

    public RectangleF ViewBox { get; }

    public IReadOnlyList<OsdShape> Shapes { get; }

    public RectangleF ContentBounds { get; }

    private static RectangleF ComputeContentBounds(IReadOnlyList<OsdShape> shapes, RectangleF viewBox)
    {
        RectangleF? union = null;
        foreach (var shape in shapes)
        {
            var bounds = shape.Path.GetBounds();
            var strokeInset = shape.Style.Stroke.IsNone ? 0f : shape.Style.StrokeWidth / 2f;
            bounds.Inflate(strokeInset, strokeInset);
            union = union is { } current ? RectangleF.Union(current, bounds) : bounds;
        }

        return union ?? viewBox;
    }

    public void Dispose()
    {
        foreach (var shape in Shapes)
        {
            shape.Dispose();
        }
    }
}

internal sealed class OsdShape : IDisposable
{
    private readonly GraphicsPath path;

    public OsdShape(GraphicsPath path, SvgStyle style)
    {
        this.path = path;
        Style = style;
    }

    public SvgStyle Style { get; }

    public GraphicsPath Path => path;

    public void Draw(Graphics graphics, Color currentColor)
    {
        if (!Style.Fill.IsNone)
        {
            using var brush = new SolidBrush(Style.Fill.Resolve(currentColor));
            graphics.FillPath(brush, path);
        }

        if (!Style.Stroke.IsNone && Style.StrokeWidth > 0)
        {
            using var pen = new Pen(Style.Stroke.Resolve(currentColor), Style.StrokeWidth)
            {
                StartCap = Style.LineCap,
                EndCap = Style.LineCap,
                LineJoin = Style.LineJoin
            };
            graphics.DrawPath(pen, path);
        }
    }

    public void Dispose() => path.Dispose();
}

internal readonly record struct SvgStyle(OsdPaint Fill, OsdPaint Stroke, float StrokeWidth, LineCap LineCap, LineJoin LineJoin)
{
    public static SvgStyle Default { get; } = new(
        OsdPaint.FromColor(Color.Black),
        OsdPaint.None,
        1f,
        LineCap.Flat,
        LineJoin.Miter);
}

internal readonly record struct OsdPaint(bool IsNone, bool IsCurrentColor, Color Color)
{
    public static OsdPaint None { get; } = new(true, false, Color.Empty);

    public static OsdPaint Current { get; } = new(false, true, Color.Empty);

    public static OsdPaint FromColor(Color color) => new(false, false, color);

    public Color Resolve(Color currentColor) => IsCurrentColor ? currentColor : Color;
}
