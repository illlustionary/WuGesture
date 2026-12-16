using System.Drawing.Drawing2D;
using System.Globalization;

namespace WuGesture.App;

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
