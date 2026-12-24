using System.Drawing.Drawing2D;

namespace Stokora.Desktop.Design;

/// <summary>
/// High-DPI vector glyph renderer supporting existing v1 icons and v2 commercial module icons.
/// </summary>
internal static class IconRegistry
{
    public static void Draw(Graphics graphics, string icon, float x, float y, float size, Color color, float strokeWidth = 1.65f)
    {
        var state = graphics.Save();
        graphics.TranslateTransform(x, y);
        graphics.ScaleTransform(size / 24f, size / 24f);
        using var pen = new Pen(color, strokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        void Line(params PointF[] points) => graphics.DrawLines(pen, points);
        void Rect(float left, float top, float width, float height) => graphics.DrawRectangle(pen, left, top, width, height);
        void Circle(float left, float top, float diameter) => graphics.DrawEllipse(pen, left, top, diameter, diameter);

        switch (icon)
        {
            case "sun":
                Circle(7.5f, 7.5f, 9);
                for (var i = 0; i < 8; i++)
                {
                    float angle = i * MathF.PI / 4f, dx = MathF.Cos(angle), dy = MathF.Sin(angle);
                    Line(new(12 + 7 * dx, 12 + 7 * dy), new(12 + 10 * dx, 12 + 10 * dy));
                }
                break;
            case "moon":
                graphics.DrawBezier(pen, 10, 2.8f, -2, 6, 3, 24, 15, 21);
                graphics.DrawBezier(pen, 15, 21, 18, 20, 20, 18, 21, 15);
                graphics.DrawBezier(pen, 21, 15, 13, 17, 7, 10, 10, 2.8f);
                break;
            case "home":
                Rect(3, 3, 7, 7); Rect(14, 3, 7, 7); Rect(3, 14, 7, 7); Rect(14, 14, 7, 7);
                break;
            case "box":
                Line(new(3, 7), new(12, 2.8f), new(21, 7), new(21, 17), new(12, 21.3f), new(3, 17), new(3, 7),
                    new(12, 11), new(21, 7));
                Line(new(12, 11), new(12, 21));
                break;
            case "stack":
                Line(new(3, 7), new(12, 3), new(21, 7), new(12, 11), new(3, 7));
                Line(new(3, 12), new(12, 16), new(21, 12));
                Line(new(3, 17), new(12, 21), new(21, 17));
                break;
            case "swap":
                Line(new(3, 7), new(20, 7), new(16, 3)); Line(new(20, 7), new(16, 11));
                Line(new(21, 17), new(4, 17), new(8, 13)); Line(new(4, 17), new(8, 21));
                break;
            case "trend":
                Line(new(3, 3), new(3, 20), new(21, 20));
                Line(new(6, 15), new(11, 10), new(15, 13), new(21, 5));
                Line(new(16, 5), new(21, 5), new(21, 10));
                break;
            case "spark":
                Line(new(12, 2), new(14.8f, 9), new(22, 12), new(14.8f, 15), new(12, 22),
                    new(9.2f, 15), new(2, 12), new(9.2f, 9), new(12, 2));
                break;
            case "alert":
                Line(new(12, 3), new(22, 20), new(2, 20), new(12, 3));
                Line(new(12, 9), new(12, 13));
                Line(new(12, 16), new(12, 16.5f));
                break;
            case "plus":
                Line(new(12, 5), new(12, 19)); Line(new(5, 12), new(19, 12));
                break;
            case "right":
                Line(new(5, 12), new(19, 12), new(14, 7)); Line(new(19, 12), new(14, 17));
                break;
            case "refresh":
                graphics.DrawArc(pen, 4, 4, 16, 16, 35, 294);
                Line(new(20, 4), new(20, 10), new(14, 10));
                break;
            case "calendar":
                Rect(4, 6, 16, 15); Line(new(4, 10), new(20, 10));
                Line(new(8, 3), new(8, 8)); Line(new(16, 3), new(16, 8));
                break;
            case "file":
                Line(new(6, 3), new(14, 3), new(19, 8), new(19, 21), new(6, 21), new(6, 3));
                Line(new(14, 3), new(14, 8), new(19, 8));
                Line(new(9, 12), new(16, 12)); Line(new(9, 16), new(16, 16));
                break;
            case "check":
                Line(new(5, 12), new(10, 17), new(19, 7));
                break;
            case "edit":
                Line(new(4, 20), new(5, 15), new(16, 4), new(20, 8), new(9, 19), new(4, 20));
                break;
            case "disk":
                Line(new(4, 4), new(17, 4), new(20, 7), new(20, 20), new(4, 20), new(4, 4));
                Rect(8, 4, 7, 5); Rect(8, 13, 8, 7);
                break;
            case "pos":
                Rect(3, 5, 18, 14);
                Line(new(7, 9), new(17, 9));
                Line(new(7, 13), new(12, 13));
                Line(new(7, 16), new(10, 16));
                break;
            case "returns":
                Line(new(9, 14), new(4, 9), new(9, 4));
                Line(new(4, 9), new(15, 9), new(19, 11), new(19, 16), new(15, 19), new(8, 19));
                break;
            case "truck":
                Rect(2, 6, 13, 10);
                Line(new(15, 10), new(19, 10), new(22, 13), new(22, 16), new(15, 16));
                Circle(5, 16, 3.5f); Circle(16.5f, 16, 3.5f);
                break;
            case "users":
                Circle(6, 4, 5);
                Line(new(3, 20), new(5, 15), new(12, 15), new(14, 20));
                Circle(14, 5.5f, 4);
                Line(new(16, 15), new(19.5f, 15), new(21, 20));
                break;
            case "wallet":
                Rect(3, 6, 18, 13);
                Line(new(3, 10), new(21, 10));
                Rect(15, 12.5f, 4, 3);
                break;
            case "shield":
                Line(new(12, 2.5f), new(20, 6), new(20, 12), new(12, 21), new(4, 12), new(4, 6), new(12, 2.5f));
                break;
            case "settings":
                Circle(8.5f, 8.5f, 7);
                for (var i = 0; i < 6; i++)
                {
                    float a = i * MathF.PI / 3f, dx = MathF.Cos(a), dy = MathF.Sin(a);
                    Line(new(12 + 6 * dx, 12 + 6 * dy), new(12 + 9.2f * dx, 12 + 9.2f * dy));
                }
                break;
            case "collapse":
                Line(new(15, 6), new(9, 12), new(15, 18));
                Line(new(6, 5), new(6, 19));
                break;
            case "expand":
                Line(new(9, 6), new(15, 12), new(9, 18));
                Line(new(18, 5), new(18, 19));
                break;
            case "lock":
                Rect(5, 11, 14, 10);
                graphics.DrawArc(pen, 8, 4, 8, 12, 180, 180);
                break;
            case "search":
                Circle(4, 4, 12);
                Line(new(14.5f, 14.5f), new(20.5f, 20.5f));
                break;
            case "close":
                Line(new(6, 6), new(18, 18));
                Line(new(18, 6), new(6, 18));
                break;
            case "logout":
                Line(new(15, 4), new(20, 4), new(20, 20), new(15, 20));
                Line(new(16, 12), new(4, 12), new(8, 8));
                Line(new(4, 12), new(8, 16));
                break;
            default:
                Circle(6, 6, 12);
                break;
        }

        graphics.Restore(state);
    }
}
