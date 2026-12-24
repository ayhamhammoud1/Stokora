using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task StorePackageRestoresInvoicesPhotosLogoAndMakesSafetyCopy()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6,1)) return;
        var t = await OpenTill();
        var settings = new StoreSettingsService(t.Auth);
        var images = new StoreImageService(t.Auth);
        var catalog = new ProductCatalogService(t.Auth);
        var input = FileAt("product.png");
        using (var bitmap = new Bitmap(360,240))
        {
            bitmap.SetPixel(2,3,Color.Blue);
            bitmap.Save(input, ImageFormat.Png);
        }
        var photo = await images.SaveImageAsync(new(input, false));
        var logo = await images.SaveImageAsync(new(input, true));
        var paths = new[] { photo.RelativePath, photo.ThumbnailRelativePath!, logo.RelativePath };
        var snapshots = new Dictionary<string,byte[]>();
        foreach (var key in paths) snapshots[key] = File.ReadAllBytes((await images.ResolveAbsolutePathAsync(key))!);
        var dto = (await settings.GetSettingsAsync()) with
            { StoreName = "متجر القهوة", LogoRelativePath = logo.RelativePath, DefaultTaxRate = .1m };
        await settings.SaveSettingsAsync(dto);
        await catalog.SaveAsync(t.Item with { Id = t.Product, ImageRelativePath = photo.RelativePath, RequestId = Guid.NewGuid() });
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(1,13.75m));
        var path = FileAt("shop.zip");
        var info = await settings.BackupStoreAsync(path);
        Assert.Equal(3,info.IncludedImageCount);
        Assert.Equal(dto.StoreName,info.StoreName);
        Assert.Equal(info, await settings.ValidateBackupAsync(path));
        using (var zip = ZipFile.OpenRead(path))
        {
            Assert.Null(zip.GetEntry("accounts.db"));
            Assert.NotNull(zip.GetEntry("manifest.json"));
            Assert.Equal(5,zip.Entries.Count);
        }
        await settings.SaveSettingsAsync(dto with { StoreName = "After backup", LogoRelativePath = null });
        await catalog.SaveAsync(t.Item with { Id = t.Product, ImageRelativePath = null, RequestId = Guid.NewGuid() });
        await images.DeleteUnusedImageAsync(photo.RelativePath);
        await images.DeleteUnusedImageAsync(logo.RelativePath);
        await t.Pos.CompleteSaleAsync(t.Cart(1,13.75m));
        await settings.RestoreStoreAsync(path);
        Assert.Equal(dto,await settings.GetSettingsAsync());
        Assert.Equal(sale.InvoiceId,(await t.Pos.QueryInvoicesAsync(new())).Items.Single().InvoiceId);
        Assert.Equal(9,(await catalog.FindByBarcodeOrSkuAsync(t.Item.Sku))!.Balance);
        foreach (var key in paths)
            Assert.Equal(snapshots[key],File.ReadAllBytes((await images.ResolveAbsolutePathAsync(key))!));
        var safety = Assert.Single(Directory.GetFiles(folder,"before-restore-*.zip",SearchOption.AllDirectories));
        Assert.Equal("After backup",(await settings.ValidateBackupAsync(safety)).StoreName);
        await settings.RestoreStoreAsync(safety);
        Assert.Equal(2,(await t.Pos.QueryInvoicesAsync(new())).TotalCount);
    }

    [Fact]
    public async Task CorruptOrWrongStorePackagesCannotChangeStore()
    {
        var auth = new AuthSessionService(folder);
        await auth.StartDemoSessionAsync();
        var service = new StoreSettingsService(auth);
        var intact = FileAt("intact.zip");
        await service.BackupStoreAsync(intact);
        await Assert.ThrowsAsync<RuleException>(() => service.BackupStoreAsync(intact));
        var corrupt = FileAt("corrupt.zip");
        File.Copy(intact,corrupt);
        using (var zip = ZipFile.Open(corrupt,ZipArchiveMode.Update))
        {
            zip.GetEntry("store.db")!.Delete();
            using var data = zip.CreateEntry("store.db").Open();
            data.WriteByte(0);
        }
        var before = await service.GetSettingsAsync();
        await Assert.ThrowsAsync<RuleException>(() => service.RestoreStoreAsync(corrupt));
        Assert.Equal(before,await service.GetSettingsAsync());
        var traversal = FileAt("invalid.zip");
        File.Copy(intact,traversal);
        using (var zip = ZipFile.Open(traversal,ZipArchiveMode.Update))
            zip.CreateEntry("../unexpected.txt");
        await Assert.ThrowsAsync<RuleException>(() => service.ValidateBackupAsync(traversal));
        Assert.Empty(Directory.GetFiles(folder, "before-restore-*.zip",SearchOption.AllDirectories));
        await auth.RegisterAsync("other",Guid.NewGuid().ToString(),"Other");
        var other = new StoreSettingsService(auth);
        await Assert.ThrowsAsync<RuleException>(() => other.RestoreStoreAsync(intact));
        Assert.NotEqual(before.StoreId,(await other.GetSettingsAsync()).StoreId);
    }

    [Fact]
    public async Task UnauthorizedRolesCannotBackupOrChangeSettings()
    {
        var auth = new AuthSessionService(folder);
        await auth.StartDemoSessionAsync();
        var owner = new StoreSettingsService(auth);
        var initial = await owner.GetSettingsAsync();
        await Assert.ThrowsAsync<RuleException>(() => owner.SaveSettingsAsync(initial with { DefaultTaxRate = 10 }));
        await Assert.ThrowsAsync<RuleException>(() => owner.SaveSettingsAsync(initial with { CurrencyCode = "EUR" }));
        await auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        var clerk = new StoreSettingsService(auth);
        var path = FileAt("private.zip");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => owner.BackupStoreAsync(path));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.BackupStoreAsync(path));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.ValidateBackupAsync(path));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.RestoreStoreAsync(path));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.SaveSettingsAsync(initial));
        Assert.False(File.Exists(path));
    }
}
