using Stokora.Core.Contracts;
using System.Drawing.Drawing2D;

namespace Stokora.Desktop.Design;

// Cards and checkout share the same square photo frame. Each frame owns its bitmap.
internal sealed class ProductPhoto : PictureBox
{
    public ProductPhoto()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        BackColor = ThemeTokens.Surface;
    }

    private CancellationTokenSource? loading;

    internal async Task LoadThumbnailAsync(IStoreImageService images, string path)
    {
        loading?.Cancel();
        using var request = loading = new CancellationTokenSource();
        try
        {
            var absolute = await images.ResolveAbsolutePathAsync(path, request.Token);
            if (absolute == null || request.IsCancellationRequested) return;
            // Decode off the UI thread. Dispose the result if the page changed during decoding.
            var bitmap = await Task.Run(() => StoreServices.LoadBitmapNoLock(absolute), request.Token);
            if (request.IsCancellationRequested || IsDisposed)
            {
                bitmap?.Dispose();
                return;
            }
            var previous = Image;
            Image = bitmap;
            previous?.Dispose();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) { Diagnostics.Write("product-thumbnail", ex); }
        finally { if (ReferenceEquals(loading, request)) loading = null; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            loading?.Cancel();
            var old = Image;
            Image = null;
            old?.Dispose();
        }
        base.Dispose(disposing);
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
