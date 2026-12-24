using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;

namespace Stokora.Data;

// The demo uses the same full-size / thumbnail paths as a user-uploaded product.
// A failed seed transaction removes only files created by this attempt.
internal sealed class DemoImages(string dbPath, Guid storeId) : IDisposable
{
    private readonly List<string> created = [];
    private readonly Dictionary<int, Bitmap> sheets = [];

    [SupportedOSPlatform("windows6.1")]
    internal string Save(int index)
    {
        int page = index / 25 + 1;
        if (!sheets.TryGetValue(page, out var sheet))
        {
            using var source = typeof(DemoImages).Assembly.GetManifestResourceStream($"Stokora.Data.Demo.Products{page}.png")
                ?? throw new InvalidDataException("Missing demo product sheet.");
            using var image = Image.FromStream(source);
            sheets[page] = sheet = new Bitmap(image);
        }

        // Boundaries of the white gutters, in thousandths of the original sheets.
        int[] xs = [0, 205, 405, 601, 797, 1000];
        int[] ys = page == 1 ? [0, 207, 404, 608, 810, 1000] : [0, 206, 413, 614, 809, 1000];
        int x = index % 5, y = index % 25 / 5;
        var bounds = Rectangle.FromLTRB(sheet.Width * xs[x] / 1000, sheet.Height * ys[y] / 1000,
            sheet.Width * xs[x + 1] / 1000, sheet.Height * ys[y + 1] / 1000);
        var key = $"images/products/{Guid.NewGuid():N}.png";
        using var photo = sheet.Clone(bounds, PixelFormat.Format24bppRgb);
        Write(photo, key);
        using var thumbnail = new Bitmap(112, 112, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(thumbnail))
        {
            g.Clear(Color.White);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(photo, 2, 2, 108, 108);
        }
        Write(thumbnail, StoreImageService.Thumbnail(key)!);
        return key;
    }

    [SupportedOSPlatform("windows6.1")]
    private void Write(Bitmap bitmap, string key)
    {
        var path = StoreImageService.Resolve(dbPath, storeId, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        created.Add(path);
        bitmap.Save(stream, ImageFormat.Png);
    }

    internal void Commit() => created.Clear();

    public void Dispose()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(6, 1))
            foreach (var sheet in sheets.Values) sheet.Dispose();
        foreach (var path in created)
        {
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { System.Diagnostics.Trace.TraceWarning("Could not remove unused demo image: {0}", e.Message); }
        }
    }
}
