using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.Utils;

namespace Stokora.Desktop.Design;

internal static class LoginPalette
{
    internal static bool Dark => Appearance.Current.Dark;
    private static Color Tone(int day, int night) => Color.FromArgb(unchecked((int)0xff000000) | (Dark ? night : day));
    internal static Color Canvas => Tone(0xfffeff, 0x151324);
    internal static Color Well => Tone(0xf7f6fb, 0x211f35);
    internal static Color Ink => Tone(0x211c36, 0xfaf8ff);
    internal static Color Accent => Tone(0x6036db, 0xb69cff);
    internal static Color Muted => Tone(0x615a72, 0xc1bdd7);
    internal static Color Edge => Tone(0xdedbe9, 0x403b56);
    internal static Color Action => Tone(0xffffff, 0x17142a);
    internal static Color Start => Tone(0x7747ed, 0xc6acff);
    internal static Color End => Tone(0x5730ce, 0xa995ff);
    internal static Color Error => Tone(0xb41638, 0xffa6ba);
    internal static Font Pixels(Control owner, float pixels, bool bold = false) =>
        Theme.Font(MathF.Round(pixels * 72 / owner.DeviceDpi * 2) / 2, bold);
}

// Native buttons keep keyboard activation, accessibility and tab navigation.
internal sealed class LoginButton : Button
{
    private bool _hover;
    internal LoginButton(string name, int tab)
    {
        Name = name;
        TabIndex = tab;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        UseVisualStyleBackColor = false;
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Owner-drawn buttons share a reusable WinForms buffer. Paint every pixel
        // before compositing hover, focus and glyphs, even on a partial repaint.
        if (Name == "Eye")
            g.Clear(LoginPalette.Well);
        else if (Parent is LoginSurface surface)
        {
            var state = g.Save();
            g.TranslateTransform(-Left, -Top);
            surface.PaintBackdrop(g);
            g.Restore(state);
        }
        else g.Clear(LoginPalette.Canvas);

        var bounds = new RectangleF(1,1,Width-2,Height-2);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var primary = Name == "Submit";
        var selected = Name == Appearance.Current.Language;
        var color = primary ? LoginPalette.Action : selected || Name == "Toggle" || _hover
            ? LoginPalette.Accent : Name == "Demo" ? LoginPalette.Ink : LoginPalette.Muted;
        using var path = Theme.Rounded(bounds, Name == "Mode" ? Height/2f : Height*.22f);
        using var outline = new Pen(LoginPalette.Edge);
        if (primary)
        {
            using var fill = new LinearGradientBrush(ClientRectangle, LoginPalette.Start, LoginPalette.End, 10f);
            g.FillPath(fill,path);
        }
        if (selected || _hover)
        {
            using var highlight = new SolidBrush(Color.FromArgb(selected ? 48 : 28,primary ? Color.White : LoginPalette.Accent));
            g.FillPath(highlight,path);
        }
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(primary ? LoginPalette.Ink : LoginPalette.Accent,2);
            g.DrawPath(focus,path);
        }
        if (Name == "Mode")
        {
            g.DrawPath(outline,path);
            Theme.Glyph(g, LoginPalette.Dark ? "sun" : "moon", Width*.26f, Height*.26f, Height*.48f, LoginPalette.Accent);
            return;
        }
        if (Name == "Eye")
        {
            using var pen = new Pen(color,1.55f);
            float x=Width/2f, y=Height/2f, r=Width*.23f;
            foreach (var sign in new[] { -1, 1 })
                g.DrawBezier(pen,x-r,y,x-r*.4f,y+r*sign,x+r*.4f,y+r*sign,x+r,y);
            g.DrawEllipse(pen,x-r*.31f,y-r*.31f,r*.62f,r*.62f);
            if (Tag is true) g.DrawLine(pen,x-r,y-r,x+r,y+r);
            return;
        }
        var text = ClientRectangle;
        if (primary || Name == "Demo")
        {
            int size = (int)(Height * (primary ? .41 : .49));
            var width = TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width;
            bool left = primary == Appearance.Arabic;
            var x = (Width + (left ? -1 : 1) * (width + size/2)) / 2f - size/2f;
            var y = (Height-size)/2f;
            text.Offset((left ? 1 : -1)*size*3/4,0);
            if (primary)
            {
                var state = g.Save();
                if (left) { g.TranslateTransform(2*x+size,0); g.ScaleTransform(-1,1); }
                Theme.Glyph(g,"right",x,y,size,color);
                g.Restore(state);
            }
            else
            {
                using var pen = new Pen(color,1.6f) { LineJoin = LineJoin.Round };
                var state = g.Save();
                g.TranslateTransform(x,y);
                g.ScaleTransform(size/20f,size/20f);
                g.DrawLines(pen,new Point[]{new(2,9),new(2,18),new(18,18),new(18,9)});
                g.DrawRectangle(pen,8,12,4,6);
                g.DrawLines(pen,new Point[]{new(1,7),new(4,2),new(16,2),new(19,7)});
                for(int i=1;i<19;i+=6) g.DrawArc(pen,i,4,6,6,0,180);
                g.Restore(state);
            }
        }
        Theme.Text(g,Text,Font,text,color,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class LoginSurface : Panel
{
    internal Rectangle Brand, Motto, Error;
    internal string Message = "", Caption = "";
    internal readonly List<TextEdit> Editors = [];
    internal int Divider;

    internal LoginSurface() { DoubleBuffered = ResizeRedraw = true; }

    internal TextEdit AddField(string name, int tab)
    {
        var field = new TextEdit { Name = name, TabIndex = tab };
        field.Properties.AutoHeight = false;
        field.Properties.MaxLength = tab == 0 ? 40 : 256;
        field.Properties.BorderStyle = BorderStyles.NoBorder;
        field.Properties.UseSystemPasswordChar = tab != 0;
        field.Properties.ShowNullValuePrompt = ShowNullValuePromptOptions.NullValue |
            ShowNullValuePromptOptions.EmptyValue | ShowNullValuePromptOptions.EditorFocused;
        field.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        field.Enter += (_,_) => Invalidate();
        field.Leave += (_,_) => Invalidate();
        Editors.Add(field);
        Controls.Add(field);
        return field;
    }

    internal void Place(TextEdit field, Rectangle slot, string hint, Font font)
    {
        field.Tag = slot;
        field.RightToLeft = Appearance.Direction;
        field.Properties.Appearance.Font = font;
        field.Properties.Appearance.BackColor = LoginPalette.Well;
        field.Properties.Appearance.ForeColor = LoginPalette.Ink;
        field.Properties.AppearanceFocused.BackColor = LoginPalette.Well;
        field.Properties.AppearanceFocused.ForeColor = LoginPalette.Ink;
        field.Properties.Appearance.TextOptions.HAlignment = HorzAlignment.Near;
        field.Properties.NullValuePromptForeColor = LoginPalette.Muted;
        field.Properties.NullValuePrompt = field.AccessibleName = hint;
        slot.Inflate(-slot.Height,-3);
        field.Bounds = slot;
    }

    internal void PaintBackdrop(Graphics g)
    {
        if (Width == 0 || Height == 0) return;
        using var canvas = new SolidBrush(LoginPalette.Canvas);
        g.FillRectangle(canvas, ClientRectangle);
        using var shade = new LinearGradientBrush(ClientRectangle, LoginPalette.Accent, LoginPalette.Canvas, 148f);
        shade.InterpolationColors = new ColorBlend
        {
            Colors = [Color.FromArgb(19,LoginPalette.Accent), Color.Transparent, Color.Transparent, Color.FromArgb(19,LoginPalette.Accent)],
            Positions = [0,.35f,.65f,1]
        };
        g.FillRectangle(shade,ClientRectangle);
        for (int i=1; i<=12; i++)
        {
            using var arc = new Pen(Color.FromArgb(49-4*i,LoginPalette.Accent));
            var r = i * Height * .045f;
            g.DrawEllipse(arc,-r,Height-r,2*r,2*r);
            g.DrawEllipse(arc,Width-r,-r,2*r,2*r);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Brand.Height <= 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PaintBackdrop(g);
        var side = Brand.Height * .76f;
        using var font = new Font("Segoe UI Black",side*.96f,FontStyle.Regular,GraphicsUnit.Pixel);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        var w = TextRenderer.MeasureText(g,"Stokora",font,Size.Empty,flags).Width;
        var x = (Width - w - side * 1.28f) / 2;
        AtelierMark.DrawSymbol(g,x,Brand.Y+(Brand.Height-side)/2,side,LoginPalette.Accent);
        TextRenderer.DrawText(g,"Stokora",font,new Rectangle((int)(x+side*1.28f),Brand.Y,w+5,Brand.Height),LoginPalette.Ink,flags);
        Theme.Text(g,Caption,Font,Motto,LoginPalette.Muted,flags | TextFormatFlags.HorizontalCenter);
        if (Message.Length > 0)
            Theme.Text(g,Message,LoginPalette.Pixels(this,Math.Max(12,Error.Height*.58f),true),Error,
                LoginPalette.Error,flags | TextFormatFlags.HorizontalCenter);
        using var line = new Pen(LoginPalette.Edge);
        g.DrawLine(line,Brand.Left,Divider,Brand.Right,Divider);
        foreach (var editor in Editors)
        {
            if (editor.Tag is not Rectangle slot) continue;
            var radius = slot.Height * .23f;
            using var border = Theme.Rounded(slot, radius);
            if (editor.ContainsFocus)
            {
                using var glow = new Pen(Color.FromArgb(26,LoginPalette.Accent),7);
                g.DrawPath(glow,border);
            }
            Theme.Fill(g,slot,radius,LoginPalette.Well);
            using var stroke = new Pen(editor.ContainsFocus ? LoginPalette.Accent : LoginPalette.Edge,1.25f);
            g.DrawPath(stroke,border);
            var size = slot.Height*.42f;
            var cx = Appearance.Arabic ? slot.Right-slot.Height*.55f : slot.Left+slot.Height*.55f;
            var cy = slot.Y + slot.Height*.5f;
            if (editor.TabIndex != 0) Theme.Glyph(g,"lock",cx-size/2,cy-size/2,size,LoginPalette.Muted);
            else
            {
                using var pen = new Pen(LoginPalette.Muted,1.6f);
                g.DrawEllipse(pen,cx-size*.19f,cy-size*.45f,size*.38f,size*.38f);
                g.DrawArc(pen,cx-size*.36f,cy,size*.72f,size*.73f,180,180);
            }
        }
    }
}
