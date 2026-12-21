using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;

namespace Stokora.Desktop.Design;

/// <summary>Shared heading for the workspace and its dialogs.</summary>
internal sealed class WorkspaceBanner : Panel
{
    private readonly string title;
    private readonly string subtitle;
    private readonly bool large;
    private readonly int actionsWidth;

    public WorkspaceBanner(string title, string subtitle, bool large = false, params Control[] actions)
    {
        this.title = title;
        this.subtitle = subtitle;
        this.large = large;
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 0, 11);
        AccessibleName = title + ". " + subtitle;
        DoubleBuffered = true;
        actionsWidth = actions.Sum(action => action.Width + 9);
        if (actions.Length == 0) return;
        var strip = Theme.Flow();
        strip.BackColor = Color.Transparent;
        strip.Dock = DockStyle.None;
        strip.Size = new Size(actionsWidth, 40);
        foreach (var action in actions)
        {
            if (!large && action is StoreCommand)
            {
                var command = (StoreCommand)action;
                command.Appearance.BackColor = ThemeTokens.AccentHover;
            }
            action.Margin = new Padding(0, 0, 9, 0);
            strip.Controls.Add(action);
        }
        Controls.Add(strip);
        void Arrange()
        {
            int pad = LogicalToDeviceUnits(21);
            var left = large != Appearance.Arabic;
            strip.Left = left ? pad : Width - pad - strip.Width;
            strip.Top = large ? Height - strip.Height - LogicalToDeviceUnits(14) : (Height - strip.Height) / 2;
        }
        Resize += (_, _) => Arrange();
        Arrange();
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
        var start = dark ? Color.FromArgb(43, 40, 101) : Color.FromArgb(60, 49, 151);
        var end = dark ? Color.FromArgb(80, 57, 156) : Color.FromArgb(119, 87, 220);
        using var brush = new LinearGradientBrush(ClientRectangle, start, end, rtl ? 182f : 2f);
        using var shape = Theme.Rounded(ClientRectangle, 14*s);
        g.FillPath(brush, shape);
        var state = g.Save();
        g.SetClip(shape);
        var center = rtl ? Width * .2f : Width * .8f;
        using var stroke = new Pen(Color.FromArgb(23, Color.White), 1.2f*s);
        for (int i = 0; i < 9; ++i)
        {
            float r = (140 + 16*i)*s;
            g.DrawEllipse(stroke, center - r, Height*.65f - r*.65f, 2*r, 2*r);
        }
        var art = large && Width > (actionsWidth + 293)*s;
        if (art)
        {
            var scale = Height/146f;
            g.TranslateTransform(rtl ? Math.Min(Width*.18f, 208*s) : Width-Math.Min(Width*.18f, 208*s), Height*.5f);
            g.ScaleTransform(scale, scale);
            DrawShop(g);
        }
        g.Restore(state);
        int inset = (int)((large ? 24 : 18)*s);
        var rightPad = large ? (art ? (int)(320*s) : 0) : (int)(actionsWidth*s);
        int available = Math.Max(0, Width-inset*2-rightPad);
        var x = rtl ? Width-inset-available : inset;
        var align = rtl ? TextFormatFlags.Right : TextFormatFlags.Left;
        int middle = large ? (Height - LogicalToDeviceUnits(48))/2 : Height/2;
        int line = (int)((large ? 36 : 28)*s);
        Theme.Text(g, title, Theme.Font(large ? 20 : 14, true),
            new Rectangle(x, middle-line+3, available, line), Color.White, align);
        Theme.Text(g, subtitle, Theme.Font(large ? 10 : 9),
            new Rectangle(x, middle+3, available, (int)(23*s)), Color.FromArgb(233,231,255), align);
    }

    private static void DrawShop(Graphics g)
    {
        static Color C(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
        void Poly(int rgb, params PointF[] points)
        {
            using var b = new SolidBrush(C(rgb));
            g.FillPolygon(b, points);
        }
        void Box(float x, float y, float w, float h, int color, float r=2) =>
            Theme.Fill(g, new RectangleF(x,y,w,h), r, C(color));
        void Parcel(int x, int y)
        {
            Poly(0xE48C56,new(x,y),new(x+19,y-6),new(x+19,y+12),new(x,y+18));
            Poly(0xFFD184,new(x,y),new(x-15,y-8),new(x-15,y+10),new(x,y+18));
            Poly(0xFFE5AA,new(x,y),new(x+19,y-6),new(x+4,y-14),new(x-15,y-8));
            Poly(0xFFFAE3,new(x-8,y-4),new(x+11,y-10),new(x+7,y-12),new(x-12,y-6),new(x-12,y+1),new(x-8,y+3));
        }
        using var shadow = new SolidBrush(Color.FromArgb(60, 24,16,102));
        g.FillEllipse(shadow, -132,37,262,22);
        Box(-76,41,163,9,0xA89CED,4);
        Box(-76,38,163,7,0xEDE9FF,3);
        Box(-59,-39,128,77,0xF5F4FF);
        Box(56,-39,19,77,0xB8B4F4);
        Box(-51,-12,59,42,0x817AD5);
        Box(-48,-9,53,35,0xB8E6FC);
        Box(16,-12,33,50,0x514C9D);
        Box(19,-9,27,40,0x8CC4F5);
        Box(22,10,3,9,0xFFFFFF);
        Box(-50,10,58,3,0xFFFFFF);
        for(int i=0;i<5;i++)
        {
            Box(-46+i*10, i%2==0 ? 1 : -4, 8, i%2==0 ? 9 : 14, i%2==0 ? 0xFF937E : 0x776ADF);
            Box(-46+i*10,17,8,9,i%2==0 ? 0x5162BB : 0xFFB454);
        }
        Box(-61,-49,139,14,0xCEC9FF,5);
        for (int i=0;i<9;i++)
        {
            int x=-60+15*i;
            Poly(i%2==0 ? 0xFAFAFF : 0xACA1FF,new(x,-45),new(x+15,-45),new(x+6,-20),new(x-9,-20));
            Box(x-9,-24,15,13,i%2==0 ? 0xECE9FF : 0x8971EC,6);
        }
        Parcel(-84,27); Parcel(-61,34); Parcel(-77,12); Parcel(92,25);
        for(int i=0;i<5;i++)
        {
            int x=new[]{-117,-85,101,121,82}[i], y=new[]{-13,-46,-20,10,-51}[i];
            Box(x-4,y-1,9,2,0xEBDEFF);
            Box(x,y-5,2,10,0xEBDEFF);
        }
    }
}

internal sealed class StoreCommand : SimpleButton
{
    private readonly Bitmap? glyph;
    public StoreCommand(string title, int width, string icon = "", string kind = "secondary")
    {
        Text = AccessibleName = title;
        Width = width;
        Height = 37;
        Cursor = Cursors.Hand;
        Margin = new Padding(0,0,8,0);
        var colors = kind switch
        {
            "primary" => (ThemeTokens.AccentSolid, Color.White),
            "receive" => (Color.FromArgb(6,123,102), Color.White),
            "hero" => (Color.White, Color.FromArgb(65,48,157)),
            "glass" => (Color.FromArgb(88,71,176), Color.White),
            "link" => (Theme.Surface, Theme.Primary),
            _ => (ThemeTokens.AccentSoft, Theme.Primary)
        };
        Appearance.BackColor = colors.Item1;
        Appearance.ForeColor = colors.Item2;
        Appearance.Font = Theme.Font(9.5f,true);
        AllowFocus = true;
        if (icon == "") return;
        glyph = new Bitmap(18,18);
        using var g = Graphics.FromImage(glyph);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Glyph(g, icon, 1, 1, 16, colors.Item2);
        ImageOptions.Image = glyph;
        ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
        ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) glyph?.Dispose();
    }
}
