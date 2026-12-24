using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Stokora.Desktop.Design;

/// <summary>Shared heading for the workspace and its dialogs.</summary>
internal sealed class WorkspaceBanner : Panel
{
    private readonly string title;
    private readonly string subtitle;
    private readonly bool large;
    private readonly FlowLayoutPanel? strip;
    private readonly Control[] actionControls;

    public WorkspaceBanner(string title, string subtitle, bool large = false, params Control[] actions)
    {
        this.title = title;
        this.subtitle = subtitle;
        this.large = large;
        actionControls = actions;
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 0, 11);
        AccessibleName = title + ". " + subtitle;
        DoubleBuffered = true;
        if (actions.Length == 0) return;

        strip = Theme.Flow();
        strip.BackColor = Color.Transparent;
        strip.Dock = DockStyle.None;
        foreach (var action in actions)
        {
            if (!large && action is StoreCommand command && command.Kind == "primary")
                command.ApplyPalette(ThemeTokens.AccentHover, Color.White);
            action.Margin = new Padding(0, 0, 8, 0);
            strip.Controls.Add(action);
        }
        Controls.Add(strip);
        Resize += (_, _) => ArrangeActions();
        ArrangeActions();
    }

    private void ArrangeActions()
    {
        if (strip is null) return;
        var pad = LogicalToDeviceUnits(20);
        var gap = LogicalToDeviceUnits(8);
        var height = LogicalToDeviceUnits(40);
        var total = 0;
        foreach (var action in actionControls)
        {
            action.Margin = new Padding(0, 0, gap, 0);
            total += action.Width + gap;
        }
        var maxStrip = Math.Max(LogicalToDeviceUnits(120), Width - pad * 2);
        var rows = total > maxStrip ? 2 : 1;
        strip.WrapContents = rows > 1;
        strip.Size = new Size(Math.Min(total, maxStrip), rows * height + (rows > 1 ? LogicalToDeviceUnits(4) : 0));
        var onLeft = large != Appearance.Arabic;
        strip.Left = onLeft ? pad : Width - pad - strip.Width;
        strip.Top = large ? Math.Max(LogicalToDeviceUnits(8), Height - strip.Height - LogicalToDeviceUnits(12))
            : (Height - strip.Height) / 2;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ArrangeActions();
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Canvas);
        if (Width < 2 || Height < 2) return;
        var rtl = Appearance.Arabic;
        var dark = Appearance.Current.Dark;
        var s = DeviceDpi / 96f;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var start = dark ? Color.FromArgb(30, 27, 75) : Color.FromArgb(60, 49, 151);
        var end = dark ? Color.FromArgb(72, 54, 148) : Color.FromArgb(119, 87, 220);
        using var brush = new LinearGradientBrush(ClientRectangle, start, end, rtl ? 182f : 2f);
        using var shape = Theme.Rounded(ClientRectangle, 14 * s);
        g.FillPath(brush, shape);

        var state = g.Save();
        g.SetClip(shape);
        var center = rtl ? Width * .2f : Width * .8f;
        using var stroke = new Pen(Color.FromArgb(24, Color.White), 1.2f * s);
        for (var i = 0; i < 9; ++i)
        {
            var r = (140 + 16 * i) * s;
            g.DrawEllipse(stroke, center - r, Height * .65f - r * .65f, 2 * r, 2 * r);
        }

        var stripWidth = strip?.Width ?? 0;
        var art = large && Width > stripWidth + LogicalToDeviceUnits(330);
        if (art)
        {
            var scale = Height / 146f;
            var artCenter = Math.Min(Width * .18f, 208 * s);
            g.TranslateTransform(rtl ? artCenter : Width - artCenter, Height * .5f);
            g.ScaleTransform(scale, scale);
            DrawShop(g);
        }
        g.Restore(state);

        var inset = (int)((large ? 24 : 18) * s);
        var reserved = large ? (art ? (int)(300 * s) : 0) : (stripWidth > 0 ? stripWidth + LogicalToDeviceUnits(16) : 0);
        var available = Math.Max(0, Width - inset * 2 - reserved);
        var x = rtl ? Width - inset - available : inset;
        var align = rtl ? TextFormatFlags.Right : TextFormatFlags.Left;
        var middle = large ? (Height - (strip?.Height ?? LogicalToDeviceUnits(42))) / 2 + LogicalToDeviceUnits(2) : Height / 2;
        var line = (int)((large ? 36 : 28) * s);
        Theme.Text(g, title, Theme.Font(large ? 20 : 14, true),
            new Rectangle(x, middle - line + 4, available, line), Color.White, align);
        Theme.Text(g, subtitle, Theme.Font(large ? 10 : 9),
            new Rectangle(x, middle + 4, available, (int)(23 * s)), Color.FromArgb(233, 231, 255), align);
    }

    private static void DrawShop(Graphics g)
    {
        static Color C(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
        void Poly(int rgb, params PointF[] points)
        {
            using var b = new SolidBrush(C(rgb));
            g.FillPolygon(b, points);
        }
        void Box(float x, float y, float w, float h, int color, float r = 2) =>
            Theme.Fill(g, new RectangleF(x, y, w, h), r, C(color));
        void Parcel(int x, int y)
        {
            Poly(0xE48C56, new(x, y), new(x + 19, y - 6), new(x + 19, y + 12), new(x, y + 18));
            Poly(0xFFD184, new(x, y), new(x - 15, y - 8), new(x - 15, y + 10), new(x, y + 18));
            Poly(0xFFE5AA, new(x, y), new(x + 19, y - 6), new(x + 4, y - 14), new(x - 15, y - 8));
            Poly(0xFFFAE3, new(x - 8, y - 4), new(x + 11, y - 10), new(x + 7, y - 12), new(x - 12, y - 6), new(x - 12, y + 1), new(x - 8, y + 3));
        }
        using var shadow = new SolidBrush(Color.FromArgb(60, 24, 16, 102));
        g.FillEllipse(shadow, -132, 37, 262, 22);
        Box(-76, 41, 163, 9, 0xA89CED, 4);
        Box(-76, 38, 163, 7, 0xEDE9FF, 3);
        Box(-59, -39, 128, 77, 0xF5F4FF);
        Box(56, -39, 19, 77, 0xB8B4F4);
        Box(-51, -12, 59, 42, 0x817AD5);
        Box(-48, -9, 53, 35, 0xB8E6FC);
        Box(16, -12, 33, 50, 0x514C9D);
        Box(19, -9, 27, 40, 0x8CC4F5);
        Box(22, 10, 3, 9, 0xFFFFFF);
        Box(-50, 10, 58, 3, 0xFFFFFF);
        for (var i = 0; i < 5; i++)
        {
            Box(-46 + i * 10, i % 2 == 0 ? 1 : -4, 8, i % 2 == 0 ? 9 : 14, i % 2 == 0 ? 0xFF937E : 0x776ADF);
            Box(-46 + i * 10, 17, 8, 9, i % 2 == 0 ? 0x5162BB : 0xFFB454);
        }
        Box(-61, -49, 139, 14, 0xCEC9FF, 5);
        for (var i = 0; i < 9; i++)
        {
            var x = -60 + 15 * i;
            Poly(i % 2 == 0 ? 0xFAFAFF : 0xACA1FF, new(x, -45), new(x + 15, -45), new(x + 6, -20), new(x - 9, -20));
            Box(x - 9, -24, 15, 13, i % 2 == 0 ? 0xECE9FF : 0x8971EC, 6);
        }
        Parcel(-84, 27); Parcel(-61, 34); Parcel(-77, 12); Parcel(92, 25);
        for (var i = 0; i < 5; i++)
        {
            var x = new[] { -117, -85, 101, 121, 82 }[i];
            var y = new[] { -13, -46, -20, 10, -51 }[i];
            Box(x - 4, y - 1, 9, 2, 0xEBDEFF);
            Box(x, y - 5, 2, 10, 0xEBDEFF);
        }
    }
}

internal sealed class StoreCommand : SimpleButton
{
    private readonly string _icon;
    private Color _foreground;
    private Bitmap? _glyph;

    private string _kind = "secondary";

    [System.ComponentModel.DefaultValue("secondary")]
    internal string Kind
    {
        get => _kind;
        set
        {
            if (_kind == value) return;
            _kind = value;
            ApplyKind(value);
        }
    }

    public StoreCommand(string title, int width, string icon = "", string kind = "secondary")
    {
        _kind = kind;
        _icon = icon;
        Text = AccessibleName = title;
        Width = width;
        Height = 37;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 8, 0);
        AllowFocus = true;

        // Keep brand colors crisp and unaffected by WXI skin surface overrides.
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
        ApplyKind(kind);
    }

    internal void RefreshPalette()
    {
        if (_kind is "secondary" or "link") ApplyKind(_kind);
        AppearanceDisabled.BackColor = ThemeTokens.SurfaceSubtle;
        AppearanceDisabled.ForeColor = ThemeTokens.TextSoft;
    }

    private void ApplyKind(string kind)
    {
        ButtonStyle = kind is "secondary" or "link" ? BorderStyles.Simple : BorderStyles.NoBorder;

        var (bg, fg, hover, pressed, border) = kind switch
        {
            "primary" => (ThemeTokens.AccentSolid, Color.White, ThemeTokens.AccentHover, Color.FromArgb(76, 56, 168), ThemeTokens.AccentSolid),
            "receive" => (Color.FromArgb(6, 123, 102), Color.White, Color.FromArgb(5, 102, 85), Color.FromArgb(4, 84, 70), Color.FromArgb(6, 123, 102)),
            "danger" => (Color.FromArgb(190, 18, 60), Color.White, Color.FromArgb(159, 18, 57), Color.FromArgb(136, 19, 55), Color.FromArgb(190, 18, 60)),
            "hero" => (Color.White, Color.FromArgb(65, 48, 157), Color.FromArgb(241, 239, 255), Color.FromArgb(227, 223, 255), Color.White),
            "glass" => (Color.FromArgb(88, 71, 176), Color.White, Color.FromArgb(105, 87, 198), Color.FromArgb(75, 59, 156), Color.FromArgb(124, 108, 214)),
            "link" => (ThemeTokens.Surface, ThemeTokens.Accent, ThemeTokens.AccentSoft, ThemeTokens.AccentSoft, ThemeTokens.Border),
            _ => (ThemeTokens.AccentSoft, ThemeTokens.Accent, ThemeTokens.SurfaceElevated, ThemeTokens.Border, ThemeTokens.Border)
        };

        ApplyPalette(bg, fg, hover, pressed, border);
    }

    internal void ApplyPalette(Color bg, Color fg, Color? hover = null, Color? pressed = null, Color? border = null)
    {
        _foreground = fg;
        Appearance.BackColor = bg;
        Appearance.ForeColor = fg;
        Appearance.BorderColor = border ?? bg;
        Appearance.Font = Theme.Font(9.5f, true);
        Appearance.Options.UseBackColor = true;
        Appearance.Options.UseForeColor = true;
        Appearance.Options.UseBorderColor = true;
        Appearance.Options.UseFont = true;

        AppearanceHovered.BackColor = hover ?? bg;
        AppearanceHovered.ForeColor = fg;
        AppearanceHovered.BorderColor = border ?? bg;
        AppearanceHovered.Options.UseBackColor = true;
        AppearanceHovered.Options.UseForeColor = true;
        AppearanceHovered.Options.UseBorderColor = true;

        AppearancePressed.BackColor = pressed ?? bg;
        AppearancePressed.ForeColor = fg;
        AppearancePressed.Options.UseBackColor = true;
        AppearancePressed.Options.UseForeColor = true;

        AppearanceDisabled.BackColor = ThemeTokens.SurfaceSubtle;
        AppearanceDisabled.ForeColor = ThemeTokens.TextSoft;
        AppearanceDisabled.Options.UseBackColor = true;
        AppearanceDisabled.Options.UseForeColor = true;
        RebuildIcon();
    }

    private void RebuildIcon()
    {
        _glyph?.Dispose();
        _glyph = null;
        if (_icon.Length == 0) return;
        var px = Math.Max(16, LogicalToDeviceUnits(18));
        var bmp = new Bitmap(px, px);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var pad = Math.Max(1f, px * 0.08f);
            Theme.Glyph(g, _icon, pad, pad, px - pad * 2f, _foreground);
        }
        _glyph = bmp;
        ImageOptions.Image = _glyph;
        var arabic = Stokora.Desktop.Appearance.Arabic;
        ImageOptions.Location = arabic ? ImageLocation.MiddleRight : ImageLocation.MiddleLeft;
        ImageOptions.ImageToTextAlignment = arabic ? ImageAlignToText.RightCenter : ImageAlignToText.LeftCenter;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        RebuildIcon();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _glyph?.Dispose();
    }
}
