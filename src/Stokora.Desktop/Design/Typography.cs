namespace Stokora.Desktop.Design;

/// <summary>
/// Centralized font cache for consistent typography hierarchy across Arabic (RTL), Turkish, and English.
/// </summary>
internal static class Typography
{
    private static readonly Dictionary<(float Size, bool Bold), Font> Cache = [];

    public static Font Display => Get(23f, bold: true);
    public static Font PageTitle => Get(20f, bold: true);
    public static Font SectionTitle => Get(13.5f, bold: true);
    public static Font CardTitle => Get(12f, bold: true);
    public static Font MetricValue => Get(22f, bold: true);
    public static Font Body => Get(10f, bold: false);
    public static Font BodyBold => Get(10f, bold: true);
    public static Font NavItem => Get(10f, bold: true);
    public static Font Caption => Get(8.75f, bold: false);
    public static Font Badge => Get(8.75f, bold: true);

    public static Font Get(float size = 10f, bool bold = false)
    {
        if (Cache.TryGetValue((size, bold), out var font)) return font;
        font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        Cache.Add((size, bold), font);
        return font;
    }
}
