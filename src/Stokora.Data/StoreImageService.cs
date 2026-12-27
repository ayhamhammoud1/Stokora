using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;

namespace Stokora.Data;

/// <summary>Store-relative PNGs. The desktop owns selection of a source file, never the destination.</summary>
public sealed class StoreImageService(AuthSessionService auth) : IStoreImageService
{
    private readonly CommerceSession scope = new(auth);
    private static RuleException InvalidImage() => CheckoutPricing.Error("Image");

    internal static string? Thumbnail(string? path) =>
        path != null && path.StartsWith("images/products/", StringComparison.Ordinal) &&
        path.EndsWith(".png", StringComparison.Ordinal) &&
        Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)
            ? path[..^4] + ".thumb.png" : null;

    public Task<StoredImageDto> SaveImageAsync(StoreImageUploadCommand cmd, CancellationToken cancellationToken = default) =>
        auth.InSessionAsync(scope.User, store =>
        {
            Require(cmd.IsLogo ? scope.Access.CanManageStoreSettings : scope.Access.CanManageCatalogAndPrices);
            using (var db = store.Open()) scope.CheckAccess(db);
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            var key = $"images/{(cmd.IsLogo ? "logo" : "products")}/{Guid.NewGuid():N}.png";
            var small = Thumbnail(key);
            var path = Resolve(store, key);
            var thumb = small == null ? null : Resolve(store, small);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                SavePng(cmd.SourceFilePath, path, thumb);
                return new StoredImageDto(key, small);
            }
            catch
            {
                File.Delete(path);
                if (thumb != null) File.Delete(thumb);
                throw;
            }
        }, cancellationToken);

    public Task<string?> ResolveAbsolutePathAsync(string? relativePath, CancellationToken cancellationToken = default) =>
        auth.InSessionAsync<string?>(scope.User, store =>
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return null;
            using (var db = store.Open()) scope.CheckAccess(db);
            var file = Resolve(store, relativePath);
            return File.Exists(file) ? file : null;
        }, cancellationToken);

    public Task DeleteUnusedImageAsync(string relativePath, CancellationToken cancellationToken = default) =>
        auth.InSessionAsync(scope.User, store => store.Write(db =>
        {
            scope.CheckAccess(db);
            var file = Resolve(store, relativePath);
            var logo = relativePath.StartsWith("images/logo/", StringComparison.Ordinal);
            Require(logo ? scope.Access.CanManageStoreSettings : scope.Access.CanManageCatalogAndPrices);
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(relativePath), "N", out _)) throw InvalidImage();
            var thumb = Thumbnail(relativePath);
            if (db.Products.Any(p => p.ImageRelativePath == relativePath || (thumb != null && p.ImageRelativePath == thumb)) ||
                db.StoreSettings.Any(s => s.LogoRelativePath == relativePath)) return false;
            if (thumb != null) File.Delete(Resolve(store, thumb));
            File.Delete(file);
            return true;
        }), cancellationToken);

    internal string Resolve(InventoryStore store, string key) => Resolve(store.DatabasePath, scope.User.StoreId, key);

    internal static bool IsImageFileName(string name) =>
        name.Length is > 0 and <= 128 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_') &&
        !name.StartsWith('.') && !name.Contains("..") &&
        Path.GetExtension(name).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp";

    internal static string Resolve(string dbPath, Guid storeId, string key)
    {
        var parts = key.Split('/');
        if (parts is not ["images", "products" or "logo", var name] || !IsImageFileName(name))
            throw InvalidImage();
        var path = Path.GetDirectoryName(dbPath)!;
        foreach (var part in new[] { "stores", storeId.ToString("N"), parts[0], parts[1], name })
        {
            path = Path.Combine(path, part);
            if ((Directory.Exists(path) || File.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw InvalidImage();
        }
        return path;
    }

    [SupportedOSPlatform("windows")]
    private static void SavePng(string source, string full, string? thumb)
    {
        if (!Path.IsPathFullyQualified(source) || !File.Exists(source)) throw InvalidImage();
        using var input = File.OpenRead(source);
        if (input.Length is <= 0 or > 12 * 1024 * 1024) throw InvalidImage();
        try
        {
            using var image = Image.FromStream(input, false, false);
            if ((image.RawFormat.Guid != ImageFormat.Png.Guid && image.RawFormat.Guid != ImageFormat.Jpeg.Guid)
                || (long)image.Width * image.Height > 32_000_000 || Math.Max(image.Width, image.Height) > 12000)
                throw InvalidImage();
            if (image.PropertyIdList.Contains(0x112) && image.GetPropertyItem(0x112)?.Value is { Length: >= 2 } orientation)
                image.RotateFlip(orientation[0] switch
                {
                    2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                    4 => RotateFlipType.Rotate180FlipX, 5 => RotateFlipType.Rotate90FlipX,
                    6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                    8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
                });
            Write(full, thumb == null ? 768 : 1600);
            if (thumb != null) Write(thumb, 240);

            void Write(string path, int limit)
            {
                var scale = Math.Min(1d, limit / (double)Math.Max(image.Width, image.Height));
                using var bitmap = new Bitmap(Math.Max(1, (int)Math.Round(image.Width * scale)),
                    Math.Max(1, (int)Math.Round(image.Height * scale)));
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(image, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                }
                using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                bitmap.Save(output, ImageFormat.Png);
            }
        }
        catch (Exception e) when (e is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            throw InvalidImage();
        }
    }
}
