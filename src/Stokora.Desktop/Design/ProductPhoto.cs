using System.Drawing.Drawing2D;

namespace Stokora.Desktop.Design;

// Cards and checkout share the same square photo frame. The view owns the bitmap.
internal sealed class ProductPhoto : PictureBox
{
    public ProductPhoto()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        BackColor = ThemeTokens.Surface;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var side = Math.Min(ClientSize.Width, ClientSize.Height);
        if (side < 4) return;
        var bounds = new Rectangle((Width - side) / 2, (Height - side) / 2, side, side);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float radius = Math.Min(side / 4f, 10f * DeviceDpi / 96f);
        if (Image is not { } photo)
        {
            Theme.Fill(g, bounds, radius, ThemeTokens.SurfaceSubtle);
            Theme.Glyph(g, "box", (Width - 22) / 2f, (Height - 22) / 2f, 22, ThemeTokens.Accent);
            return;
        }
        var state = g.Save();
        using var frame = Theme.Rounded(bounds, radius);
        g.SetClip(frame, CombineMode.Intersect);
        g.FillRectangle(Brushes.White, bounds);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var scale = (float)side / Math.Max(photo.Width, photo.Height);
        float w = photo.Width * scale, h = photo.Height * scale;
        g.DrawImage(photo, (Width - w) / 2, (Height - h) / 2, w, h);
        g.Restore(state);
    }
}
