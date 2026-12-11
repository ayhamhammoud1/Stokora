using System.Drawing.Drawing2D;

namespace Stokora.Desktop;

internal static class Theme
{
    public static readonly Color Canvas = ColorTranslator.FromHtml("#F4F6FB");
    public static readonly Color Ink = ColorTranslator.FromHtml("#17213A");
    public static readonly Color Muted = ColorTranslator.FromHtml("#65738A");
    public static readonly Color Line = ColorTranslator.FromHtml("#E3E8F2");
    public static readonly Color Night = ColorTranslator.FromHtml("#131C32");
    public static readonly Color NightHover = ColorTranslator.FromHtml("#27334E");
    public static readonly Color NightMuted = ColorTranslator.FromHtml("#B0BED8");
    public static readonly Color Primary = ColorTranslator.FromHtml("#5142E5");
    public static readonly Color VioletTint = ColorTranslator.FromHtml("#EEEBFF");
    public static readonly Color Teal = ColorTranslator.FromHtml("#087C69");
    public static readonly Color TealTint = ColorTranslator.FromHtml("#DFF7F0");
    public static readonly Color Amber = ColorTranslator.FromHtml("#965300");
    public static readonly Color AmberTint = ColorTranslator.FromHtml("#FFF1D8");
    public static readonly Color Red = ColorTranslator.FromHtml("#AA3145");
    public static readonly Color RedTint = ColorTranslator.FromHtml("#FCE8ED");
    public static readonly Color White = Color.White;
    private static readonly Dictionary<(float, bool), Font> Fonts = [];

    public static Font Font(float size = 10, bool bold = false)
    {
        if (Fonts.TryGetValue((size, bold), out var font)) return font;
        font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        Fonts.Add((size, bold), font);
        return font;
    }

    public static Label Label(string text, float size = 10, bool bold = false, Color? color = null) => new()
    {
        Text = text, Font = Font(size, bold), ForeColor = color ?? Ink, AutoSize = true,
        Margin = Padding.Empty, UseMnemonic = false
    };

    public static TableLayoutPanel Layout(int columns, int rows)
    {
        var panel = new TableLayoutPanel
        {
        Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = Padding.Empty,
        ColumnCount = columns, RowCount = rows, GrowStyle = TableLayoutPanelGrowStyle.FixedSize
    
        };
        if (rows == 1) Rows(panel, -100);
        if (columns == 1) Columns(panel, -100);
        return panel;
    }

    public static FlowLayoutPanel Flow(bool reverse = false) => new()
    {
        Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false,
        FlowDirection = reverse ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
    };

    public static void Rows(TableLayoutPanel table, params int[] sizes)
    {
        table.RowStyles.Clear();
        foreach (var size in sizes) table.RowStyles.Add(size < 0 ?
            new RowStyle(SizeType.Percent, -size) : new RowStyle(SizeType.Absolute, size));
    }

    public static void Columns(TableLayoutPanel table, params int[] sizes)
    {
        table.ColumnStyles.Clear();
        foreach (var size in sizes) table.ColumnStyles.Add(size < 0 ?
            new ColumnStyle(SizeType.Percent, -size) : new ColumnStyle(SizeType.Absolute, size));
    }

    public static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0) return path;
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Fill(Graphics graphics, RectangleF bounds, float radius, Color color)
    {
        using var shape = Rounded(bounds, radius);
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, shape);
    }

    public static void Text(Graphics graphics, string text, Font font, Rectangle bounds, Color color,
        TextFormatFlags alignment = TextFormatFlags.Left) =>
        TextRenderer.DrawText(graphics, text, font, bounds, color, alignment | TextFormatFlags.EndEllipsis |
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

    public static void Glyph(Graphics graphics, string icon, float x, float y, float size, Color color)
    {
        var state = graphics.Save();
        graphics.TranslateTransform(x, y);
        graphics.ScaleTransform(size / 24, size / 24);
        using var pen = new Pen(color, 1.65f)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };

        void Line(params PointF[] points) => graphics.DrawLines(pen, points);
        void Rect(float left, float top, float width, float height) => graphics.DrawRectangle(pen, left, top, width, height);
        void Circle(float left, float top, float width) => graphics.DrawEllipse(pen, left, top, width, width);

        switch (icon)
        {
            case "home":
                Rect(3, 3, 7, 7); Rect(14, 3, 7, 7); Rect(3, 14, 7, 7); Rect(14, 14, 7, 7); break;
            case "box":
                Line(new(3, 7), new(12, 2.8f), new(21, 7), new(21, 17), new(12, 21.3f), new(3, 17), new(3, 7),
                    new(12, 11), new(21, 7)); Line(new(12, 11), new(12, 21)); break;
            case "stack":
                Line(new(3, 7), new(12, 3), new(21, 7), new(12, 11), new(3, 7));
                Line(new(3, 12), new(12, 16), new(21, 12)); Line(new(3, 17), new(12, 21), new(21, 17)); break;
            case "swap":
                Line(new(3, 7), new(20, 7), new(16, 3)); Line(new(20, 7), new(16, 11));
                Line(new(21, 17), new(4, 17), new(8, 13)); Line(new(4, 17), new(8, 21)); break;
            case "trend":
                Line(new(3, 3), new(3, 20), new(21, 20)); Line(new(6, 15), new(11, 10), new(15, 13), new(21, 5));
                Line(new(16, 5), new(21, 5), new(21, 10)); break;
            case "spark":
                Line(new(12, 2), new(14.8f, 9), new(22, 12), new(14.8f, 15), new(12, 22),
                    new(9.2f, 15), new(2, 12), new(9.2f, 9), new(12, 2)); break;
            case "alert":
                Line(new(12, 3), new(22, 20), new(2, 20), new(12, 3)); Line(new(12, 9), new(12, 13));
                Line(new(12, 16), new(12, 16.5f)); break;
            case "plus": Line(new(12, 5), new(12, 19)); Line(new(5, 12), new(19, 12)); break;
            case "right": Line(new(5, 12), new(19, 12), new(14, 7)); Line(new(19, 12), new(14, 17)); break;
            case "refresh": graphics.DrawArc(pen, 4, 4, 16, 16, 35, 294); Line(new(20, 4), new(20, 10), new(14, 10)); break;
            case "calendar":
                Rect(4, 6, 16, 15); Line(new(4, 10), new(20, 10)); Line(new(8, 3), new(8, 8)); Line(new(16, 3), new(16, 8)); break;
            case "file":
                Line(new(6, 3), new(14, 3), new(19, 8), new(19, 21), new(6, 21), new(6, 3));
                Line(new(14, 3), new(14, 8), new(19, 8)); Line(new(9, 12), new(16, 12)); Line(new(9, 16), new(16, 16)); break;
            case "check": Line(new(5, 12), new(10, 17), new(19, 7)); break;
            case "edit": Line(new(4, 20), new(5, 15), new(16, 4), new(20, 8), new(9, 19), new(4, 20)); break;
            case "disk":
                Line(new(4, 4), new(17, 4), new(20, 7), new(20, 20), new(4, 20), new(4, 4));
                Rect(8, 4, 7, 5); Rect(8, 13, 8, 7); break;
            default: Circle(6, 6, 12); break;
        }
        graphics.Restore(state);
    }
}

internal sealed class ActionButton : Button
{
    private readonly string _kind;
    private readonly string _icon;
    private bool _hover;
    [System.ComponentModel.DefaultValue(false)] public bool Selected { get; set; }

    public ActionButton(string text, int width, string icon = "", string kind = "secondary")
    {
        Text = text;
        AccessibleName = text;
        Width = width;
        Height = 38;
        _kind = kind;
        _icon = icon;
        TabStop = true;
        Font = Theme.Font(10, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 8, 0);
        DoubleBuffered = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        var bounds = new RectangleF(.5f, .5f, Width - 1, Height - 1);
        var (background, foreground) = _kind switch
        {
            "nav" => (Selected || _hover ? Theme.NightHover : Theme.Night, Selected ? Color.White : Theme.NightMuted),
            "primary" => (_hover ? Color.FromArgb(66, 50, 207) : Theme.Primary, Color.White),
            "link" => (_hover ? Theme.VioletTint : Parent?.BackColor ?? Theme.White, Theme.Primary),
            _ => (_hover ? Theme.Canvas : Theme.White, Theme.Ink)
        };
        if (!Enabled) (background, foreground) = (Theme.Canvas, Theme.Muted);
        Theme.Fill(g, bounds, 8 * scale, background);
        if (_kind == "secondary" || Focused && ShowFocusCues)
        {
            using var shape = Theme.Rounded(bounds, 8 * scale);
            using var pen = new Pen(Focused ? Theme.Primary : Theme.Line);
            g.DrawPath(pen, shape);
        }
        if (_kind == "nav" && Selected)
            Theme.Fill(g, new RectangleF(1, Height * .26f, 3 * scale, Height * .48f), 2, Color.FromArgb(149, 135, 255));
        var width = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        var iconGap = _icon.Length > 0 ? (int)(22 * scale) : 0;
        var left = _kind == "nav" ? (int)(15 * scale) : Math.Max((int)(8 * scale), (Width - width - iconGap) / 2);
        if (_icon.Length > 0)
            Theme.Glyph(g, _icon, left, (Height - 16 * scale) / 2, 16 * scale,
                _kind == "nav" && Selected ? Color.FromArgb(183, 172, 255) : foreground);
        Theme.Text(g, Text, Font, new Rectangle(left + iconGap, 0, Math.Max(0, Width - left - iconGap - 1), Height), foreground);
    }
}

internal sealed class Card : Panel
{
    public Card()
    {
        BackColor = Theme.White;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = new Padding(19, 17, 19, 16);
        DoubleBuffered = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), DeviceDpi / 96f * 12);
        using var brush = new SolidBrush(BackColor);
        using var pen = new Pen(Theme.Line);
        g.FillPath(brush, shape);
        g.DrawPath(pen, shape);
    }
}

internal sealed class MetricCard(string label, string value, string note, string icon, Color tone, Color tint) : Control
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        using var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 12 * s);
        using var fill = new SolidBrush(Theme.White);
        using var edge = new Pen(Theme.Line);
        g.FillPath(fill, shape);
        g.DrawPath(edge, shape);
        var spacious = Width >= 185 * s;
        if (spacious)
        {
            Theme.Fill(g, new RectangleF(Width - 54 * s, 16 * s, 36 * s, 36 * s), 9 * s, tint);
            Theme.Glyph(g, icon, Width - 45 * s, 25 * s, 18 * s, tone);
        }
        Write(label, spacious ? 10 : 9.25f, true, Theme.Muted, 19, 20, spacious ? 59 : 9);
        Write(value, 22, true, Theme.Ink, 36, 37, 19);
        Write(note, 8.5f, false, Theme.Muted, 73, 20, 19);
        void Write(string text, float size, bool bold, Color color, int y, int h, int right)
        {
            var bounds = new Rectangle((int)(18 * s), (int)(y * Height / 109f), Math.Max(0, Width - (int)((18 + right) * s)), (int)(h * Height / 109f));
            Theme.Text(g, text, Theme.Font(size, bold), bounds, color);
        }
    }
}

internal sealed class Badge(string text, Color ink, Color tint) : Control
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Fill(g, ClientRectangle, 8 * DeviceDpi / 96f, tint);
        Theme.Text(g, text, Theme.Font(9, true), ClientRectangle, ink, TextFormatFlags.HorizontalCenter);
    }
}
