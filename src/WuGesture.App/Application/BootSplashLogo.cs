using System.Drawing.Drawing2D;
using System.Globalization;

namespace WuGesture.App;

/// <summary>
/// WuGesture 图标的矢量几何，坐标取自 <c>Resources/wu.svg</c>（512 × 512 视口，只有 M/L/Z 折线路径）。
/// 启动动画直接在 GDI+ 里按同一套坐标重绘，避免为了两秒的淡入淡出引入 SVG 渲染依赖；
/// 图标本身变动时这里要同步更新。
/// </summary>
internal static class BootSplashLogo
{
    public const float ViewBoxSize = 512f;
    public const float CircleCenter = 256f;
    public const float CircleRadius = 243.56f;
    public const float CircleStrokeWidth = 8.87f;

    /// <summary>圆形范围内的深蓝色（#233856）。</summary>
    public static readonly Color Ink = Color.FromArgb(0x23, 0x38, 0x56);

    /// <summary>金色三角（#E8B546）。</summary>
    public static readonly Color Accent = Color.FromArgb(0xE8, 0xB5, 0x46);

    private const string LetterData =
        "M83.41 160.43L118.89 160.43L121.31 162.85L147.12 269.31L149.54 265.27L180.19 160.43L188.25 161.24" +
        "L210.03 237.85L214.87 249.14L235.84 208.82L244.71 168.49L246.32 162.04L247.13 161.24L247.93 160.43" +
        "L313.26 160.43L314.07 161.24L314.87 162.04L315.68 284.63L320.52 295.92L326.97 302.37L338.26 307.21" +
        "L350.36 307.21L360.85 303.18L370.52 293.5L373.75 285.44L374.56 162.04L375.36 161.24L376.17 160.43" +
        "L421.33 160.43L422.14 161.24L422.95 162.04L422.95 282.21L417.3 306.41L405.2 326.57L390.69 340.28" +
        "L374.56 349.15L361.65 353.18L350.36 354.8L331.81 353.99L318.91 350.76L303.58 343.51L295.52 337.86" +
        "L283.42 325.76L277.78 317.7L272.13 306.41L268.1 292.7L266.48 276.57L266.48 255.6L264.07 254.79" +
        "L238.26 351.57L206.8 352.38L204.38 349.96L185.83 283.82L183.41 279.79L163.25 350.76L160.83 352.38" +
        "L130.99 352.38L128.57 349.96L81.8 166.07L81.8 162.04L82.6 161.24Z";

    private const string AccentOneData = "M264.07 170.11L303.58 247.53L225.35 247.53Z";
    private const string AccentTwoData = "M273.74 168.49L307.62 168.49L307.62 235.43Z";
    private const string AccentThreeData =
        "M382.62 168.49L414.88 168.49L414.88 282.21L410.85 300.76L406.01 311.25L397.94 322.54L383.43 335.44" +
        "L371.33 341.89L351.17 346.73L331.81 345.93L318.1 341.89L301.16 332.21L289.87 320.92L284.23 312.86" +
        "L280.2 304.79L275.36 287.86L274.55 256.4L307.62 256.4L308.42 289.47L314.87 301.57L324.55 310.44" +
        "L337.46 315.28L351.97 315.28L360.04 312.86L368.1 308.02L376.98 298.34L381.01 289.47L382.62 280.6Z";

    public static readonly GraphicsPath Letter = CreatePath(LetterData);

    public static readonly GraphicsPath[] Accents =
    [
        CreatePath(AccentOneData),
        CreatePath(AccentTwoData),
        CreatePath(AccentThreeData)
    ];

    /// <summary>每个金色三角的缩放中心（路径包围盒中心）。</summary>
    public static readonly PointF[] AccentCenters = CreateCenters(Accents);

    public static readonly RectangleF LetterBounds = Letter.GetBounds();

    private static PointF[] CreateCenters(GraphicsPath[] paths) =>
        [.. paths.Select(path =>
        {
            var bounds = path.GetBounds();
            return new PointF(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        })];

    /// <summary>
    /// 只解析图标里实际出现的 M/L/Z 折线路径。SVG 默认用 nonzero 填充规则，
    /// 这里必须显式设成 <see cref="FillMode.Winding"/>，否则自相交的笔画会被挖空。
    /// </summary>
    private static GraphicsPath CreatePath(string data)
    {
        var path = new GraphicsPath(FillMode.Winding);
        var points = new List<PointF>();
        float? pendingX = null;
        var index = 0;
        while (index < data.Length)
        {
            var current = data[index];
            if (char.IsAsciiLetter(current))
            {
                if (current is 'z' or 'Z')
                {
                    Flush(points, path);
                }

                index++;
                continue;
            }

            if (char.IsWhiteSpace(current) || current == ',')
            {
                index++;
                continue;
            }

            var start = index;
            if (data[index] is '+' or '-' or '.')
            {
                index++;
            }

            while (index < data.Length && (char.IsAsciiDigit(data[index]) || data[index] == '.'))
            {
                index++;
            }

            if (index == start)
            {
                // 无法识别的字符：跳过，避免死循环。
                index++;
                continue;
            }

            var value = float.Parse(data.AsSpan(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (pendingX is { } x)
            {
                points.Add(new PointF(x, value));
                pendingX = null;
            }
            else
            {
                pendingX = value;
            }
        }

        Flush(points, path);
        return path;
    }

    private static void Flush(List<PointF> points, GraphicsPath path)
    {
        if (points.Count >= 3)
        {
            path.AddPolygon([.. points]);
        }

        points.Clear();
    }
}
