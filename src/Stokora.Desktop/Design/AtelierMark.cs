namespace Stokora.Desktop.Design;

internal static class AtelierMark
{
    // Coordinates follow the same 400-unit artboard as the application icon.
    public static void Draw(Graphics g, float x, float y, float side)
    {
        var state = g.Save();
        try
        {
            g.TranslateTransform(x, y);
            g.ScaleTransform(side / 400f, side / 400f);
            g.TranslateTransform(60, 65);
            g.FillPolygon(Brushes.White, new Point[]
            {
                new(10, 140), new(10, 74), new(114, 1), new(280, 1),
                new(197, 75), new(120, 75), new(70, 108), new(164, 171), new(70, 171)
            });
            g.FillPolygon(Brushes.White, new Point[]
            {
                new(143, 99), new(205, 99), new(277, 141), new(277, 202), new(174, 270),
                new(0, 270), new(79, 197), new(176, 197), new(234, 153)
            });
        }
        finally { g.Restore(state); }
    }
}
