using System.Drawing.Drawing2D;
using System.Globalization;
using System.Xml.Linq;

namespace WuGesture.App;

/// <summary>
/// OSD SVG 解析器：把图标资源里的有限 SVG 子集（path、line、polyline、polygon、rect、circle、ellipse
/// 与 fill/stroke 继承）转换成 <see cref="OsdIcon"/>。不支持的输入抛 <see cref="FormatException"/>，
/// 由 <see cref="OsdIconLibrary"/> 统一记录一次失败日志并回退。
/// </summary>
internal static class OsdSvgParser
{
    public static OsdIcon Parse(string svg)
    {
        var document = XDocument.Parse(svg);
        var root = document.Root ?? throw new FormatException("SVG 缺少根元素。");
        var viewBox = ParseViewBox(root);
        var shapes = new List<OsdShape>();
        // <svg> 本身的 fill/stroke/stroke-width 等属性会向下继承，先合并根样式再遍历子元素。
        ParseElements(root, ApplyStyle(SvgStyle.Default, root), shapes);
        if (shapes.Count == 0)
        {
            throw new FormatException("SVG 没有可绘制的图形。");
        }

        return new OsdIcon(viewBox, shapes);
    }

    private static RectangleF ParseViewBox(XElement root)
    {
        var raw = (string?)root.Attribute("viewBox");
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var parts = raw.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 4 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) &&
                float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var height) &&
                width > 0 &&
                height > 0)
            {
                return new RectangleF(x, y, width, height);
            }

            throw new FormatException($"无法解析 viewBox=\"{raw}\"。");
        }

        var fallbackWidth = ParseFloat(root, "width", 24f);
        var fallbackHeight = ParseFloat(root, "height", 24f);
        if (fallbackWidth <= 0 || fallbackHeight <= 0)
        {
            throw new FormatException("SVG 缺少有效的 viewBox 或 width/height。");
        }

        return new RectangleF(0, 0, fallbackWidth, fallbackHeight);
    }

    private static void ParseElements(XElement parent, SvgStyle parentStyle, List<OsdShape> shapes)
    {
        foreach (var element in parent.Elements())
        {
            var style = ApplyStyle(parentStyle, element);
            switch (element.Name.LocalName)
            {
                case "g":
                    ParseElements(element, style, shapes);
                    break;
                case "path":
                    var data = (string?)element.Attribute("d");
                    if (!string.IsNullOrWhiteSpace(data))
                    {
                        AddShape(shapes, SvgPathParser.Parse(data), style);
                    }

                    break;
                case "line":
                    AddLineElement(element, style, shapes);
                    break;
                case "polyline":
                    AddPolylineElement(element, style, shapes, close: false);
                    break;
                case "polygon":
                    AddPolylineElement(element, style, shapes, close: true);
                    break;
                case "rect":
                    AddRectElement(element, style, shapes);
                    break;
                case "circle":
                    AddEllipseElement(element, style, shapes, useRadius: true);
                    break;
                case "ellipse":
                    AddEllipseElement(element, style, shapes, useRadius: false);
                    break;
                case "title":
                case "desc":
                case "defs":
                    break;
            }
        }
    }

    private static void AddLineElement(XElement element, SvgStyle style, List<OsdShape> shapes)
    {
        var path = new GraphicsPath(FillMode.Winding);
        path.StartFigure();
        path.AddLine(
            ParseFloat(element, "x1", 0f),
            ParseFloat(element, "y1", 0f),
            ParseFloat(element, "x2", 0f),
            ParseFloat(element, "y2", 0f));
        AddShape(shapes, path, style);
    }

    private static void AddPolylineElement(XElement element, SvgStyle style, List<OsdShape> shapes, bool close)
    {
        var raw = (string?)element.Attribute("points");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var numbers = raw
            .Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(value => float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();
        if (numbers.Length < 4 || numbers.Length % 2 != 0)
        {
            throw new FormatException($"无法解析 points=\"{raw}\"。");
        }

        var path = new GraphicsPath(FillMode.Winding);
        path.StartFigure();
        path.AddLine(numbers[0], numbers[1], numbers[2], numbers[3]);
        for (var i = 4; i < numbers.Length; i += 2)
        {
            path.AddLine(numbers[i - 2], numbers[i - 1], numbers[i], numbers[i + 1]);
        }

        if (close)
        {
            path.CloseFigure();
        }

        AddShape(shapes, path, style);
    }

    private static void AddRectElement(XElement element, SvgStyle style, List<OsdShape> shapes)
    {
        var width = ParseFloat(element, "width", 0f);
        var height = ParseFloat(element, "height", 0f);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var path = new GraphicsPath(FillMode.Winding);
        path.AddRectangle(new RectangleF(
            ParseFloat(element, "x", 0f),
            ParseFloat(element, "y", 0f),
            width,
            height));
        AddShape(shapes, path, style);
    }

    private static void AddEllipseElement(XElement element, SvgStyle style, List<OsdShape> shapes, bool useRadius)
    {
        var radiusX = useRadius ? ParseFloat(element, "r", 0f) : ParseFloat(element, "rx", 0f);
        var radiusY = useRadius ? radiusX : ParseFloat(element, "ry", 0f);
        if (radiusX <= 0 || radiusY <= 0)
        {
            return;
        }

        var path = new GraphicsPath(FillMode.Winding);
        path.AddEllipse(new RectangleF(
            ParseFloat(element, "cx", 0f) - radiusX,
            ParseFloat(element, "cy", 0f) - radiusY,
            radiusX * 2f,
            radiusY * 2f));
        AddShape(shapes, path, style);
    }

    private static void AddShape(List<OsdShape> shapes, GraphicsPath path, SvgStyle style)
    {
        if (style.Fill.IsNone && (style.Stroke.IsNone || style.StrokeWidth <= 0))
        {
            path.Dispose();
            return;
        }

        shapes.Add(new OsdShape(path, style));
    }

    private static SvgStyle ApplyStyle(SvgStyle parent, XElement element)
    {
        var fill = ParsePaint((string?)element.Attribute("fill"), parent.Fill);
        var stroke = ParsePaint((string?)element.Attribute("stroke"), parent.Stroke);
        var strokeWidth = Math.Max(0f, ParseFloat(element, "stroke-width", parent.StrokeWidth));
        var lineCap = ParseLineCap((string?)element.Attribute("stroke-linecap"), parent.LineCap);
        var lineJoin = ParseLineJoin((string?)element.Attribute("stroke-linejoin"), parent.LineJoin);
        return new SvgStyle(fill, stroke, strokeWidth, lineCap, lineJoin);
    }

    private static OsdPaint ParsePaint(string? raw, OsdPaint fallback)
    {
        if (raw is null)
        {
            return fallback;
        }

        var value = raw.Trim();
        if (value.Length == 0)
        {
            return fallback;
        }

        if (value.Equals("none", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("transparent", StringComparison.OrdinalIgnoreCase))
        {
            return OsdPaint.None;
        }

        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            return OsdPaint.Current;
        }

        Color color;
        try
        {
            color = ColorTranslator.FromHtml(value);
        }
        catch (Exception exception)
        {
            throw new FormatException($"无法解析颜色 \"{value}\"。", exception);
        }

        if (color.IsEmpty)
        {
            throw new FormatException($"无法解析颜色 \"{value}\"。");
        }

        return OsdPaint.FromColor(color);
    }

    private static LineCap ParseLineCap(string? raw, LineCap fallback)
    {
        if (raw is null)
        {
            return fallback;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "butt" => LineCap.Flat,
            "round" => LineCap.Round,
            "square" => LineCap.Square,
            _ => throw new FormatException($"不支持的 stroke-linecap=\"{raw}\"。")
        };
    }

    private static LineJoin ParseLineJoin(string? raw, LineJoin fallback)
    {
        if (raw is null)
        {
            return fallback;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "miter" => LineJoin.Miter,
            "round" => LineJoin.Round,
            "bevel" => LineJoin.Bevel,
            _ => throw new FormatException($"不支持的 stroke-linejoin=\"{raw}\"。")
        };
    }

    private static float ParseFloat(XElement element, string name, float fallback)
    {
        var raw = (string?)element.Attribute(name);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !float.IsFinite(value))
        {
            throw new FormatException($"无法解析属性 {name}=\"{raw}\"。");
        }

        return value;
    }
}
