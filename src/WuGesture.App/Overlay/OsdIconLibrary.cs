using System.Drawing.Drawing2D;
using System.Globalization;
using System.Xml.Linq;

namespace WuGesture.App;

/// <summary>
/// OSD 图标库：从嵌入的 SVG 资源解析出 <see cref="GraphicsPath"/> 并缓存。
/// 只支持这些图标用到的一小部分 SVG：path（M/L/H/V/C/S/Q/T/A/Z）、line、polyline、
/// polygon、rect、circle、ellipse，以及 fill/stroke/stroke-width/stroke-linecap/
/// stroke-linejoin 的继承。不支持 CSS 选择器、渐变、transform、clipPath 等；
/// 遇到不支持的输入会抛出异常，由调用方回退到内置绘制并记录一次日志。
/// </summary>
internal static class OsdIconLibrary
{
    private const string ResourceSuffix = ".Resources.Osd.";

    // 图标母版按 24×24 视口设计，但高音量最外圈弧线会略微超出右边界。
    // 绘制时按同一图标族的内容包围盒（含描边）缩放，四态切换时大小一致，
    // 四周再保留一点光学边距，避免弧线或圆头描边贴边。
    private const float ContentMarginRatio = 0.08f;
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, OsdIcon?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, RectangleF> FamilyFitBoxes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LoggedFailures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 按音量大小选择图标：静音或 0 为静音图标，1–33 低，34–66 中，其余为高。
    /// 大于 100 的值按高音量处理，不做上限裁剪。
    /// </summary>
    public static string GetVolumeIconName(int value, bool muted)
    {
        if (muted || value <= 0)
        {
            return OsdIconNames.VolumeMute;
        }

        if (value <= 33)
        {
            return OsdIconNames.VolumeLow;
        }

        return value <= 66 ? OsdIconNames.VolumeMedium : OsdIconNames.VolumeHigh;
    }

    /// <summary>
    /// 把指定图标绘制到 <paramref name="bounds"/> 中；资源缺失或解析失败时返回 false。
    /// </summary>
    public static bool TryDraw(Graphics graphics, Rectangle bounds, Color color, string iconName)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return false;
        }

        var icon = GetIcon(iconName);
        if (icon is null)
        {
            return false;
        }

        var source = GetFitBox(GetFamily(iconName), icon);
        var margin = Math.Min(bounds.Width, bounds.Height) * ContentMarginRatio;
        var contentWidth = Math.Max(1f, bounds.Width - (margin * 2f));
        var contentHeight = Math.Max(1f, bounds.Height - (margin * 2f));
        var scale = Math.Min(
            contentWidth / source.Width,
            contentHeight / source.Height);
        var originX = bounds.Left + margin + ((contentWidth - (source.Width * scale)) / 2f);
        var originY = bounds.Top + margin + ((contentHeight - (source.Height * scale)) / 2f);

        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(originX - (source.X * scale), originY - (source.Y * scale));
            graphics.ScaleTransform(scale, scale);
            foreach (var shape in icon.Shapes)
            {
                shape.Draw(graphics, color);
            }
        }
        finally
        {
            graphics.Restore(state);
        }

        return true;
    }

    internal static OsdIcon? GetIcon(string iconName)
    {
        lock (SyncRoot)
        {
            if (Cache.TryGetValue(iconName, out var cached))
            {
                return cached;
            }

            OsdIcon? icon = null;
            try
            {
                icon = LoadIcon(iconName);
            }
            catch (Exception exception)
            {
                LogFailure(iconName, exception.Message, exception);
            }

            Cache[iconName] = icon;
            return icon;
        }
    }

    private static string GetFamily(string iconName)
    {
        var separator = iconName.LastIndexOf('-');
        return separator > 0 ? iconName[..separator] : iconName;
    }

    private static RectangleF GetFitBox(string family, OsdIcon icon)
    {
        lock (SyncRoot)
        {
            if (FamilyFitBoxes.TryGetValue(family, out var cached))
            {
                return cached;
            }

            RectangleF? union = null;
            foreach (var name in GetFamilyIconNames(family))
            {
                var member = GetIcon(name);
                if (member is null)
                {
                    continue;
                }

                union = union is { } current
                    ? RectangleF.Union(current, member.ContentBounds)
                    : member.ContentBounds;
            }

            var result = union ?? icon.ContentBounds;
            if (result.Width <= 0 || result.Height <= 0)
            {
                result = icon.ViewBox;
            }

            FamilyFitBoxes[family] = result;
            return result;
        }
    }

    private static IEnumerable<string> GetFamilyIconNames(string family)
    {
        var assembly = typeof(OsdIconLibrary).Assembly;
        var prefix = family + "-";
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            var suffixIndex = resource.IndexOf(ResourceSuffix, StringComparison.OrdinalIgnoreCase);
            if (suffixIndex < 0 || !resource.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = resource[(suffixIndex + ResourceSuffix.Length)..^4];
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                yield return name;
            }
        }
    }

    internal static OsdIcon ParseSvg(string svg)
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

    private static OsdIcon? LoadIcon(string iconName)
    {
        var assembly = typeof(OsdIconLibrary).Assembly;
        var suffix = ResourceSuffix + iconName + ".svg";
        string? resourceName = null;
        foreach (var candidate in assembly.GetManifestResourceNames())
        {
            if (candidate.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                resourceName = candidate;
                break;
            }
        }

        if (resourceName is null)
        {
            LogFailure(iconName, "找不到嵌入资源。");
            return null;
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            LogFailure(iconName, "无法打开嵌入资源。");
            return null;
        }

        using var reader = new StreamReader(stream);
        return ParseSvg(reader.ReadToEnd());
    }

    private static void LogFailure(string iconName, string message, Exception? exception = null)
    {
        lock (SyncRoot)
        {
            if (!LoggedFailures.Add(iconName))
            {
                return;
            }
        }

        AppLogger.Warning("osd-icon", "load-failed", $"OSD 图标 {iconName} 加载失败：{message}", exception);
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

internal static class SvgPathParser
{
    public static GraphicsPath Parse(string data)
    {
        var path = new GraphicsPath(FillMode.Winding);
        try
        {
            ParseInto(path, data);
            return path;
        }
        catch
        {
            path.Dispose();
            throw;
        }
    }

    private static void ParseInto(GraphicsPath path, string data)
    {
        var tokens = Tokenize(data);
        var index = 0;
        var command = '\0';
        var lastSegmentOp = '\0';
        var current = PointF.Empty;
        var figureStart = PointF.Empty;
        var lastControl = PointF.Empty;
        var figureOpen = false;

        while (index < tokens.Count)
        {
            if (IsCommand(tokens[index][0]))
            {
                command = tokens[index][0];
                index++;
            }
            else if (command == '\0')
            {
                throw new FormatException("路径数据缺少起始命令。");
            }

            var op = char.ToUpperInvariant(command);
            var relative = char.IsLower(command);
            var previousSegmentOp = lastSegmentOp;

            switch (op)
            {
                case 'M':
                    {
                        var point = ReadPoint(relative, current);
                        path.StartFigure();
                        current = figureStart = point;
                        lastControl = point;
                        figureOpen = true;
                        lastSegmentOp = 'M';
                        command = relative ? 'l' : 'L';
                        break;
                    }

                case 'L':
                    {
                        AddLine(ReadPoint(relative, current));
                        break;
                    }

                case 'H':
                    {
                        var x = ReadNumber();
                        AddLine(new PointF(relative ? current.X + x : x, current.Y));
                        break;
                    }

                case 'V':
                    {
                        var y = ReadNumber();
                        AddLine(new PointF(current.X, relative ? current.Y + y : y));
                        break;
                    }

                case 'C':
                    {
                        var control1 = ReadPoint(relative, current);
                        var control2 = ReadPoint(relative, current);
                        var end = ReadPoint(relative, current);
                        EnsureFigure();
                        path.AddBezier(current, control1, control2, end);
                        current = end;
                        lastControl = control2;
                        lastSegmentOp = 'C';
                        break;
                    }

                case 'S':
                    {
                        var control2 = ReadPoint(relative, current);
                        var end = ReadPoint(relative, current);
                        var control1 = previousSegmentOp is 'C' or 'S' ? Reflect(lastControl, current) : current;
                        EnsureFigure();
                        path.AddBezier(current, control1, control2, end);
                        current = end;
                        lastControl = control2;
                        lastSegmentOp = 'S';
                        break;
                    }

                case 'Q':
                    {
                        var control = ReadPoint(relative, current);
                        var end = ReadPoint(relative, current);
                        AddQuadratic(control, end);
                        lastControl = control;
                        lastSegmentOp = 'Q';
                        break;
                    }

                case 'T':
                    {
                        var control = previousSegmentOp is 'Q' or 'T' ? Reflect(lastControl, current) : current;
                        var end = ReadPoint(relative, current);
                        AddQuadratic(control, end);
                        lastControl = control;
                        lastSegmentOp = 'T';
                        break;
                    }

                case 'A':
                    {
                        var radiusX = ReadNumber();
                        var radiusY = ReadNumber();
                        var rotation = ReadNumber();
                        var largeArc = ReadNumber() != 0f;
                        var sweep = ReadNumber() != 0f;
                        var end = ReadPoint(relative, current);
                        EnsureFigure();
                        AddArc(path, current, radiusX, radiusY, rotation, largeArc, sweep, end);
                        current = end;
                        lastSegmentOp = 'A';
                        break;
                    }

                case 'Z':
                    {
                        if (!figureOpen)
                        {
                            throw new FormatException("闭合命令缺少图形。");
                        }

                        path.CloseFigure();
                        current = figureStart;
                        figureOpen = false;
                        lastSegmentOp = 'Z';
                        break;
                    }

                default:
                    throw new FormatException($"不支持的路径命令 \"{command}\"。");
            }

            void EnsureFigure()
            {
                if (figureOpen)
                {
                    return;
                }

                path.StartFigure();
                figureOpen = true;
            }

            void AddLine(PointF end)
            {
                EnsureFigure();
                path.AddLine(current, end);
                current = end;
                lastControl = current;
            }

            void AddQuadratic(PointF control, PointF end)
            {
                EnsureFigure();
                var control1 = new PointF(
                    current.X + ((control.X - current.X) * 2f / 3f),
                    current.Y + ((control.Y - current.Y) * 2f / 3f));
                var control2 = new PointF(
                    end.X + ((control.X - end.X) * 2f / 3f),
                    end.Y + ((control.Y - end.Y) * 2f / 3f));
                path.AddBezier(current, control1, control2, end);
                current = end;
            }
        }

        if (index == 0)
        {
            throw new FormatException("路径数据为空。");
        }

        float ReadNumber()
        {
            if (index >= tokens.Count)
            {
                throw new FormatException("路径数据提前结束。");
            }

            if (IsCommand(tokens[index][0]))
            {
                throw new FormatException($"命令 {command} 缺少参数。");
            }

            if (!float.TryParse(tokens[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !float.IsFinite(value))
            {
                throw new FormatException($"无法解析路径数值 \"{tokens[index]}\"。");
            }

            index++;
            return value;
        }

        PointF ReadPoint(bool isRelative, PointF origin)
        {
            var x = ReadNumber();
            var y = ReadNumber();
            return isRelative
                ? new PointF(origin.X + x, origin.Y + y)
                : new PointF(x, y);
        }
    }

    private static void AddArc(
        GraphicsPath path,
        PointF from,
        float radiusX,
        float radiusY,
        float rotationDegrees,
        bool largeArc,
        bool sweep,
        PointF to)
    {
        radiusX = Math.Abs(radiusX);
        radiusY = Math.Abs(radiusY);
        if (radiusX < 1e-5f || radiusY < 1e-5f ||
            (Math.Abs(from.X - to.X) < 1e-5f && Math.Abs(from.Y - to.Y) < 1e-5f))
        {
            path.AddLine(from, to);
            return;
        }

        var phi = rotationDegrees * Math.PI / 180d;
        var cosPhi = Math.Cos(phi);
        var sinPhi = Math.Sin(phi);
        var dx = (from.X - to.X) / 2d;
        var dy = (from.Y - to.Y) / 2d;
        var x1 = (cosPhi * dx) + (sinPhi * dy);
        var y1 = (-sinPhi * dx) + (cosPhi * dy);
        var rx2 = (double)radiusX * radiusX;
        var ry2 = (double)radiusY * radiusY;
        var lambda = ((x1 * x1) / rx2) + ((y1 * y1) / ry2);
        if (lambda > 1d)
        {
            var scale = Math.Sqrt(lambda);
            radiusX = (float)(radiusX * scale);
            radiusY = (float)(radiusY * scale);
            rx2 = (double)radiusX * radiusX;
            ry2 = (double)radiusY * radiusY;
        }

        var numerator = (rx2 * ry2) - (rx2 * y1 * y1) - (ry2 * x1 * x1);
        var denominator = (rx2 * y1 * y1) + (ry2 * x1 * x1);
        var coefficient = (largeArc == sweep ? -1d : 1d) * Math.Sqrt(Math.Max(0d, numerator / denominator));
        var cx1 = coefficient * ((double)radiusX * y1 / radiusY);
        var cy1 = coefficient * (-(double)radiusY * x1 / radiusX);
        var centerX = (cosPhi * cx1) - (sinPhi * cy1) + ((from.X + to.X) / 2d);
        var centerY = (sinPhi * cx1) + (cosPhi * cy1) + ((from.Y + to.Y) / 2d);
        var ux = (x1 - cx1) / radiusX;
        var uy = (y1 - cy1) / radiusY;
        var vx = (-x1 - cx1) / radiusX;
        var vy = (-y1 - cy1) / radiusY;
        var startAngle = Math.Atan2(uy, ux);
        var deltaAngle = Math.Atan2((ux * vy) - (uy * vx), (ux * vx) + (uy * vy));
        if (!sweep && deltaAngle > 0d)
        {
            deltaAngle -= Math.PI * 2d;
        }
        else if (sweep && deltaAngle < 0d)
        {
            deltaAngle += Math.PI * 2d;
        }

        var segments = Math.Max(1, (int)Math.Ceiling(Math.Abs(deltaAngle) / (Math.PI / 2d)));
        var segmentAngle = deltaAngle / segments;
        var current = from;
        for (var i = 0; i < segments; i++)
        {
            var start = startAngle + (segmentAngle * i);
            var end = start + segmentAngle;
            var alpha = 4d / 3d * Math.Tan(segmentAngle / 4d);
            var startPoint = EllipsePoint(centerX, centerY, radiusX, radiusY, cosPhi, sinPhi, start);
            var endPoint = EllipsePoint(centerX, centerY, radiusX, radiusY, cosPhi, sinPhi, end);
            var startDerivative = EllipseDerivative(radiusX, radiusY, cosPhi, sinPhi, start);
            var endDerivative = EllipseDerivative(radiusX, radiusY, cosPhi, sinPhi, end);
            var control1 = new PointF(
                (float)(startPoint.X + (alpha * startDerivative.X)),
                (float)(startPoint.Y + (alpha * startDerivative.Y)));
            var control2 = new PointF(
                (float)(endPoint.X - (alpha * endDerivative.X)),
                (float)(endPoint.Y - (alpha * endDerivative.Y)));
            var target = new PointF((float)endPoint.X, (float)endPoint.Y);
            path.AddBezier(current, control1, control2, target);
            current = target;
        }
    }

    private static (double X, double Y) EllipsePoint(
        double centerX,
        double centerY,
        double radiusX,
        double radiusY,
        double cosPhi,
        double sinPhi,
        double angle)
    {
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        return (
            centerX + (radiusX * cosPhi * cos) - (radiusY * sinPhi * sin),
            centerY + (radiusX * sinPhi * cos) + (radiusY * cosPhi * sin));
    }

    private static (double X, double Y) EllipseDerivative(
        double radiusX,
        double radiusY,
        double cosPhi,
        double sinPhi,
        double angle)
    {
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        return (
            (-radiusX * cosPhi * sin) - (radiusY * sinPhi * cos),
            (-radiusX * sinPhi * sin) + (radiusY * cosPhi * cos));
    }

    private static PointF Reflect(PointF point, PointF around) =>
        new((2f * around.X) - point.X, (2f * around.Y) - point.Y);

    private static List<string> Tokenize(string data)
    {
        var tokens = new List<string>();
        var index = 0;
        while (index < data.Length)
        {
            var character = data[index];
            if (char.IsWhiteSpace(character) || character == ',')
            {
                index++;
                continue;
            }

            if (IsCommand(character))
            {
                tokens.Add(character.ToString());
                index++;
                continue;
            }

            var start = index;
            if (character is '+' or '-')
            {
                index++;
            }

            var sawDigit = false;
            while (index < data.Length && char.IsDigit(data[index]))
            {
                index++;
                sawDigit = true;
            }

            if (index < data.Length && data[index] == '.')
            {
                index++;
                while (index < data.Length && char.IsDigit(data[index]))
                {
                    index++;
                    sawDigit = true;
                }
            }

            if (!sawDigit)
            {
                throw new FormatException($"无法解析路径数据：\"{data[start..]}\"。");
            }

            if (index < data.Length && data[index] is 'e' or 'E')
            {
                index++;
                if (index < data.Length && data[index] is '+' or '-')
                {
                    index++;
                }

                var sawExponentDigit = false;
                while (index < data.Length && char.IsDigit(data[index]))
                {
                    index++;
                    sawExponentDigit = true;
                }

                if (!sawExponentDigit)
                {
                    throw new FormatException($"无法解析路径指数：\"{data[start..]}\"。");
                }
            }

            tokens.Add(data[start..index]);
        }

        return tokens;
    }

    private static bool IsCommand(char value) => value is
        'M' or 'm' or 'L' or 'l' or 'H' or 'h' or 'V' or 'v' or
        'C' or 'c' or 'S' or 's' or 'Q' or 'q' or 'T' or 't' or
        'A' or 'a' or 'Z' or 'z';
}
