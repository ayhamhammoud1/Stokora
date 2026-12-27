using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal static class Theme
{
    public static Color Canvas => ThemeTokens.Canvas;
    public static Color Ink => ThemeTokens.TextPrimary;
    public static Color Muted => ThemeTokens.TextMuted;
    public static Color Line => ThemeTokens.Border;
    public static Color Night => ThemeTokens.SidebarBg;
    public static Color NightHover => ThemeTokens.SidebarHover;
    public static Color NightMuted => ThemeTokens.SidebarMuted;
    public static Color Primary => ThemeTokens.Accent;
    public static Color VioletTint => ThemeTokens.AccentSoft;
    public static Color Teal => ThemeTokens.Emerald;
    public static Color TealTint => ThemeTokens.EmeraldSoft;
    public static Color Amber => ThemeTokens.Amber;
    public static Color AmberTint => ThemeTokens.AmberSoft;
    public static Color Red => ThemeTokens.Rose;
    public static Color RedTint => ThemeTokens.RoseSoft;
    public static Color Surface => ThemeTokens.Surface;

    public static Font Font(float size = 10, bool bold = false) => Typography.Get(size, bold);

    public static Label Label(string text, float size = 10, bool bold = false, Color? color = null) => new()
    {
        Text = text,
        Font = Typography.Get(size, bold),
        ForeColor = color ?? Ink,
        AutoSize = true,
        Margin = Padding.Empty,
        UseMnemonic = false
    };

    public static TableLayoutPanel Layout(int columns, int rows)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            ColumnCount = columns,
            RowCount = rows,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        if (rows == 1) Rows(panel, -100);
        if (columns == 1) Columns(panel, -100);
        return panel;
    }

    public static FlowLayoutPanel Flow(bool reverse = false) => new()
    {
        Dock = DockStyle.Fill,
        Margin = Padding.Empty,
        WrapContents = false,
        FlowDirection = reverse ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
    };

    public static void Rows(TableLayoutPanel table, params int[] sizes)
    {
        table.RowStyles.Clear();
        foreach (var size in sizes)
            table.RowStyles.Add(size < 0 ? new RowStyle(SizeType.Percent, -size) : new RowStyle(SizeType.Absolute, size));
    }

    public static void Columns(TableLayoutPanel table, params int[] sizes)
    {
        table.ColumnStyles.Clear();
        foreach (var size in sizes)
            table.ColumnStyles.Add(size < 0 ? new ColumnStyle(SizeType.Percent, -size) : new ColumnStyle(SizeType.Absolute, size));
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
        TextRenderer.DrawText(graphics, text, font, bounds, color,
            alignment | (Appearance.Arabic ? TextFormatFlags.RightToLeft : 0) | TextFormatFlags.EndEllipsis |
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

    public static void Glyph(Graphics graphics, string icon, float x, float y, float size, Color color) =>
        IconRegistry.Draw(graphics, icon, x, y, size, color);
}

internal sealed class ActionButton : Button
{
    private readonly string _kind;
    private readonly string _icon;
    private bool _hover;

    [DefaultValue(false)] public bool Selected { get; set; }
    [DefaultValue(false)] public bool Compact { get; set; }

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
        g.Clear(Parent?.BackColor ?? ThemeTokens.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        var bounds = new RectangleF(.5f, .5f, Width - 1, Height - 1);
        var kind = Name switch
        {
            "Day" => Appearance.Current.Dark ? "secondary" : "primary",
            "Night" => Appearance.Current.Dark ? "primary" : "secondary",
            _ => _kind
        };
        var (background, foreground) = kind switch
        {
            "nav" => (Selected ? ThemeTokens.SidebarActive : _hover ? ThemeTokens.SidebarHover : ThemeTokens.SidebarBg,
                Selected ? Color.White : _hover ? ThemeTokens.SidebarText : ThemeTokens.SidebarMuted),
            "primary" => (_hover ? ThemeTokens.AccentHover : ThemeTokens.AccentSolid, Color.White),
            "receive" => (_hover ? Color.FromArgb(5, 120, 87) : ThemeTokens.EmeraldSolid, Color.White),
            "link" => (_hover ? ThemeTokens.AccentSoft : Parent?.BackColor ?? ThemeTokens.Surface, ThemeTokens.Accent),
            "seg" => (Selected ? ThemeTokens.AccentSolid : _hover ? ThemeTokens.SurfaceSubtle : Parent?.BackColor ?? ThemeTokens.Surface,
                Selected ? Color.White : ThemeTokens.TextMuted),
            _ => (_hover ? ThemeTokens.SurfaceSubtle : ThemeTokens.Surface, ThemeTokens.TextPrimary)
        };
        if (!Enabled) (background, foreground) = (ThemeTokens.SurfaceSubtle, ThemeTokens.TextSoft);
        Theme.Fill(g, bounds, 9 * scale, background);

        if (kind == "secondary" || (_kind == "nav" && Selected) || (Focused && ShowFocusCues))
        {
            using var shape = Theme.Rounded(bounds, 9 * scale);
            var borderColor = Focused ? ThemeTokens.Accent : (_kind == "nav" && Selected) ? ThemeTokens.BorderAccent : ThemeTokens.Border;
            using var pen = new Pen(borderColor);
            g.DrawPath(pen, shape);
        }

        if (_kind == "nav" && Selected && !Compact)
        {
            Theme.Fill(g, new RectangleF(Appearance.Arabic ? Width - 4 * scale : 1.5f, Height * .24f, 3 * scale, Height * .52f),
                2, Color.FromArgb(167, 139, 250));
        }

        if ((Compact || Text.Length == 0) && _icon.Length > 0)
        {
            var size = Math.Min(18 * scale, Math.Min(Width, Height) * .62f);
            var iconColor = _kind == "nav" && Selected ? Color.FromArgb(196, 181, 253) : foreground;
            Theme.Glyph(g, _icon, (Width - size) / 2f, (Height - size) / 2f, size, iconColor);
            return;
        }

        var width = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        var rtlNav = _kind == "nav" && Appearance.Arabic;
        var iconGap = _icon.Length > 0 ? (int)(22 * scale) : 0;
        var left = _kind == "nav" ? (int)(14 * scale) : Math.Max((int)(8 * scale), (Width - width - iconGap) / 2);
        if (_icon.Length > 0)
            Theme.Glyph(g, _icon, rtlNav ? Width - left - 16 * scale : left, (Height - 16 * scale) / 2f, 16 * scale,
                _kind == "nav" && Selected ? Color.FromArgb(196, 181, 253) : foreground);

        var textLeft = rtlNav ? (int)(5 * scale) : left + iconGap;
        var available = Width - left - iconGap - (rtlNav ? textLeft : 1);
        Theme.Text(g, Text, Font, new Rectangle(textLeft, 0, Math.Max(0, available), Height), foreground,
            rtlNav ? TextFormatFlags.Right : TextFormatFlags.Left);
    }
}

internal sealed class Card : Panel
{
    [DefaultValue(false)] public bool AccentBorder { get; set; }

    public Card()
    {
        BackColor = ThemeTokens.Surface;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = new Padding(18, 16, 18, 16);
        DoubleBuffered = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? ThemeTokens.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), DeviceDpi / 96f * ThemeTokens.RadiusMd);
        using var brush = new SolidBrush(BackColor);
        using var pen = new Pen(AccentBorder ? ThemeTokens.BorderAccent : ThemeTokens.Border);
        g.FillPath(brush, shape);
        g.DrawPath(pen, shape);
    }
}

internal sealed class MetricCard : Control
{
    private readonly string _label;
    private readonly string _finalValue;
    private readonly string _note;
    private readonly string _icon;
    private readonly Color _tone;
    private readonly Color _tint;
    private readonly Action? _onClick;
    private readonly System.Windows.Forms.Timer? _timer;
    private readonly long _targetNumber;
    private readonly int _ticksTotal = 12;
    private int _tick;
    private bool _hover;
    private string _shownValue;

    public MetricCard(string label, string value, string note, string icon, Color tone, Color tint, Action? onClick = null)
    {
        _label = label;
        _finalValue = value;
        _shownValue = value;
        _note = note;
        _icon = icon;
        _tone = tone;
        _tint = tint;
        _onClick = onClick;
        DoubleBuffered = true;
        if (onClick is not null)
        {
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        if (ThemeTokens.AnimationsEnabled &&
            long.TryParse(value, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var parsed) &&
            parsed > 0)
        {
            _targetNumber = parsed;
            _shownValue = "0";
            _timer = new System.Windows.Forms.Timer { Interval = 16 };
            _timer.Tick += (_, _) =>
            {
                _tick++;
                var progress = Math.Clamp((float)_tick / _ticksTotal, 0f, 1f);
                var eased = 1f - MathF.Pow(1f - progress, 3f);
                var current = (long)Math.Round(_targetNumber * eased);
                _shownValue = current.ToString("N0", CultureInfo.CurrentCulture);
                Invalidate();
                if (_tick >= _ticksTotal)
                {
                    _shownValue = _finalValue;
                    _timer?.Stop();
                }
            };
            _timer.Start();
        }
    }

    protected override void OnMouseEnter(EventArgs e) { if (_onClick is not null) { _hover = true; Invalidate(); } base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { if (_onClick is not null) { _hover = false; Invalidate(); } base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); _onClick?.Invoke(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_onClick is not null && e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            _onClick();
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? ThemeTokens.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var s = DeviceDpi / 96f;
        using var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), ThemeTokens.RadiusMd * s);
        using var fill = new SolidBrush(_hover ? ThemeTokens.SurfaceElevated : ThemeTokens.Surface);
        using var edge = new Pen(_hover ? ThemeTokens.BorderAccent : ThemeTokens.Border);
        g.FillPath(fill, shape);
        g.DrawPath(edge, shape);
        var spacious = Width >= 185 * s;
        if (spacious)
        {
            Theme.Fill(g, new RectangleF(Appearance.Arabic ? 18 * s : Width - 54 * s, 16 * s, 36 * s, 36 * s), 9 * s, ThemeTokens.Resolve(_tint));
            Theme.Glyph(g, _icon, Appearance.Arabic ? 27 * s : Width - 45 * s, 25 * s, 18 * s, ThemeTokens.Resolve(_tone));
        }
        Write(_label, spacious ? 10 : 9.25f, true, ThemeTokens.TextMuted, 19, 20, spacious ? 59 : 9);
        // The welcome transition captures the first paint before the count-up timer ticks.
        var value = FindForm()?.Opacity == 0 ? _finalValue : _shownValue;
        var valueInset = spacious ? 59 : 12;
        var valueWidth = Width - (int)((18 + valueInset) * s);
        var valueSize = 22f;
        const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        while (valueSize > 10 && TextRenderer.MeasureText(g, _finalValue,
            Theme.Font(valueSize, true), Size.Empty, measure).Width > valueWidth)
            valueSize--;
        Write(value, valueSize, true, ThemeTokens.TextPrimary, 36, 37, valueInset);
        Write(_note, 8.5f, false, ThemeTokens.TextMuted, 73, 20, 19);

        void Write(string text, float size, bool bold, Color color, int y, int h, int right)
        {
            var bounds = new Rectangle((int)((Appearance.Arabic ? right : 18) * s), (int)(y * Height / 109f),
                Math.Max(0, Width - (int)((18 + right) * s)), (int)(h * Height / 109f));
            Theme.Text(g, text, Theme.Font(size, bold), bounds, color,
                Appearance.Arabic ? TextFormatFlags.Right : TextFormatFlags.Left);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer?.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class Badge(string text, Color ink, Color tint) : Control
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? ThemeTokens.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Fill(g, ClientRectangle, 8 * DeviceDpi / 96f, ThemeTokens.Resolve(tint));
        Theme.Text(g, text, Theme.Font(9, true), ClientRectangle, ThemeTokens.Resolve(ink), TextFormatFlags.HorizontalCenter);
    }
}
