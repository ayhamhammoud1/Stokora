using System.Drawing;
using System.Drawing.Imaging;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task ImageAndThumbnailStayLinkedAndAreIsolatedPerStore()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;
        var (auth, _, catalog, item) = await CatalogFixture();
        var images = new StoreImageService(auth);
        var source = FileAt("source.jpg");
        using (var bitmap = new Bitmap(600, 300)) bitmap.Save(source, ImageFormat.Jpeg);
        var saved = await images.SaveImageAsync(new(source, false));
        var file = await images.ResolveAbsolutePathAsync(saved.RelativePath);
        var thumb = await images.ResolveAbsolutePathAsync(saved.ThumbnailRelativePath);
        Assert.NotNull(file);
        Assert.NotNull(thumb);
        using (var bitmap = Image.FromFile(thumb))
        {
            Assert.Equal(240, bitmap.Width);
            Assert.Equal(120, bitmap.Height);
        }
        var id = await catalog.SaveAsync(item with { ImageRelativePath = saved.RelativePath });
        Assert.Equal(saved.ThumbnailRelativePath, (await catalog.FindByBarcodeOrSkuAsync(item.Sku))!.ThumbnailRelativePath);
        await images.DeleteUnusedImageAsync(saved.RelativePath);
        Assert.True(File.Exists(file));
        await catalog.SaveAsync(item with { Id = id, ImageRelativePath = null, RequestId = Guid.NewGuid() });
        await images.DeleteUnusedImageAsync(saved.RelativePath);
        Assert.False(File.Exists(file));
        Assert.False(File.Exists(thumb));
        Assert.True(File.Exists(source));
        var logo = await images.SaveImageAsync(new(source, true));
        Assert.Null(logo.ThumbnailRelativePath);
        await auth.RegisterAsync("another", Guid.NewGuid().ToString(), "Other owner");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => images.ResolveAbsolutePathAsync(logo.RelativePath));
        Assert.Null(await new StoreImageService(auth).ResolveAbsolutePathAsync(logo.RelativePath));
    }

    [Fact]
    public async Task InvalidImagePathsAndUnauthorizedUploadsAreRejected()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;
        var (auth, _, _, _) = await CatalogFixture();
        var images = new StoreImageService(auth);
        foreach (var path in new[] { "images/products/../file.png", "images/products/..\\logo.png", "demo.db", FileAt("file.png") })
            await Assert.ThrowsAsync<RuleException>(() => images.ResolveAbsolutePathAsync(path));
        var pathToText = FileAt("source.png");
        await File.WriteAllTextAsync(pathToText, "invalid");
        await Assert.ThrowsAsync<RuleException>(() => images.SaveImageAsync(new(pathToText, false)));
        await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        var cashier = new StoreImageService(auth);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.SaveImageAsync(new(pathToText, false)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.SaveImageAsync(new(pathToText, true)));
    }
}
