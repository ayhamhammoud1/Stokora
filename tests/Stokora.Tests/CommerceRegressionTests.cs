using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task BackupBeforeIndexesCanStillBeValidatedAndRestored()
    {
        var auth = new AuthSessionService(folder);
        var user = await auth.RegisterAsync("beforeindex", Guid.NewGuid().ToString(), "Merchant");
        var service = new StoreSettingsService(auth);
        var path = auth.OpenCurrentStore(user).DatabasePath;
        var original = user.Store;
        using (var db = new InventoryDb(InventoryDb.Options(path)))
            db.GetService<IMigrator>().Migrate("20261216111123_CommerceFoundation");
        var zip = FileAt("previous.zip");
        Assert.Equal(2, (await service.BackupStoreAsync(zip)).SchemaVersion);
        new InventoryStore(path).Initialize();
        await service.SaveSettingsAsync(original with { StoreName = "Changed" });
        Assert.Equal(2, (await service.ValidateBackupAsync(zip)).SchemaVersion);
        Assert.Equal("Changed", user.Store.StoreName);
        await service.RestoreStoreAsync(zip);
        Assert.Equal(original, user.Store);
        using var restored = new InventoryDb(InventoryDb.Options(path));
        Assert.Empty(restored.Database.GetPendingMigrations());
        Assert.Equal(3, (await service.BackupStoreAsync(FileAt("after.zip"))).SchemaVersion);
    }

    [Fact]
    public async Task RestoreRetiresOnlyGeneratedImagesAndKeepsARecoveryCopy()
    {
        var auth = new AuthSessionService(folder);
        var user = await auth.RegisterAsync("imagemarket", Guid.NewGuid().ToString(), "Owner");
        var settings = new StoreSettingsService(auth);
        var dir = Directory.CreateDirectory(Path.Combine(folder, "stores", user.StoreId.ToString("N"), "images", "products"));
        string At(string name) => Path.Combine(dir.FullName, name);
        foreach (var name in new[] { "Thumbs.db", "picture.png.old" }) File.WriteAllText(At(name), "local");
        var zip = FileAt("no-images.zip");
        Assert.Equal(0, (await settings.BackupStoreAsync(zip)).IncludedImageCount);
        var id = Guid.NewGuid().ToString("N");
        foreach (var name in new[] { id + ".png", id + ".thumb.png", "local.png" }) File.WriteAllText(At(name), "bytes");
        await settings.RestoreStoreAsync(zip);
        Assert.False(File.Exists(At(id + ".png")));
        Assert.False(File.Exists(At(id + ".thumb.png")));
        foreach (var name in new[] { "Thumbs.db", "picture.png.old", "local.png" }) Assert.True(File.Exists(At(name)));
        var safety = Assert.Single(Directory.GetFiles(Path.Combine(folder, "backups"), "*.zip", SearchOption.AllDirectories));
        Assert.Equal(3, (await settings.ValidateBackupAsync(safety)).IncludedImageCount);
        await settings.RestoreStoreAsync(safety);
        Assert.Equal("bytes", File.ReadAllText(At(id + ".png")));
    }

    [Fact]
    public async Task ExactHalfCentsRoundUpAndSharesAlwaysReconcile()
    {
        var (_, store, catalog, item) = await CatalogFixture();
        int first = await catalog.SaveAsync(item with { SalePrice = 5m });
        int second = await catalog.SaveAsync(item with
        {
            Sku = "TEA-100", Barcode = null, SalePrice = 1m, RequestId = Guid.NewGuid()
        });
        using var db = new InventoryDb(InventoryDb.Options(store.DatabasePath));
        var products = db.Products.Where(p => p.Id == first || p.Id == second)
            .ToDictionary(p => p.Id, p => (p, 1L));
        var cart = new CheckoutCommand([new(first, 1), new(second, 1)], 1.53m, [], null, Guid.NewGuid());
        var receipt = CheckoutPricing.Calculate(cart, products, 0);
        Assert.Equal(1.28m, receipt.Lines[0].DiscountShare);
        Assert.Equal(.25m, receipt.Lines[1].DiscountShare);
        Assert.Equal(4.47m, receipt.Lines.Sum(x => x.LineNetTotal));
        var tax = CheckoutPricing.Calculate(cart with { DiscountAmount = 0 }, products, .255m);
        Assert.Equal(1.28m, tax.Lines[0].TaxShare);
        Assert.Equal(.25m, tax.Lines[1].TaxShare);
        var free = CheckoutPricing.Calculate(cart with { DiscountAmount = 6 }, products, .2m);
        Assert.All(free.Lines, l => Assert.Equal(0m, l.LineNetTotal));
    }

    [Fact]
    public void InvalidForecastInputIsRejectedBeforeConstantShortcutOrTraining()
    {
        var model = new SsaForecaster();
        foreach (float[] invalid in new float[][] { [], [-1, -1], [float.NaN], [float.PositiveInfinity], [1, 2] })
        {
            var error = Assert.Throws<RuleException>(() => model.Predict(invalid, 7));
            Assert.Equal(Words.Get("Forecast.InvalidHistory"), error.Message);
        }
        Assert.Throws<RuleException>(() => model.Predict([1, 1], 0));
        Assert.Equal(new float[] { 3, 3 }, model.Predict([3, 3], 2));
        foreach (var culture in new[] { "ar", "en", "tr" })
            foreach (var key in new[] { "Forecast.InvalidHistory", "Forecast.InvalidResult" })
                Assert.NotEqual(key, Words.InLanguage(key, CultureInfo.GetCultureInfo(culture)));
    }

    [Fact]
    public async Task StoreSettingsFollowSaveAndRestoreWithoutInvalidatingActiveServices()
    {
        var auth = new AuthSessionService(folder);
        var user = await auth.RegisterAsync("merchant", Guid.NewGuid().ToString(), "Merchant");
        var settings = new StoreSettingsService(auth);
        var catalog = new ProductCatalogService(auth);
        var original = user.Store;
        var backup = FileAt("original.zip");
        await settings.BackupStoreAsync(backup);
        await settings.SaveSettingsAsync(original with { StoreName = "  Market  ", CurrencyCode = "eur", CurrencySymbol = "€" });
        Assert.Equal("Market", user.Store.StoreName);
        Assert.Equal("EUR", auth.CurrentSession!.Store.CurrencyCode);
        await Assert.ThrowsAsync<RuleException>(() => settings.SaveSettingsAsync(original with { DefaultTaxRate = 2 }));
        Assert.Equal("Market", user.Store.StoreName);
        await settings.RestoreStoreAsync(backup);
        Assert.Same(user, auth.CurrentSession);
        Assert.Equal(original, user.Store);
        Assert.Empty((await catalog.QueryAsync(new())).Items);
    }

    [Fact]
    public async Task CatalogAndImagesRejectMismatchedStoreEvenForOwner()
    {
        var auth = new AuthSessionService(folder);
        var user = await auth.RegisterAsync("storeowner", Guid.NewGuid().ToString(), "Owner");
        var catalog = new ProductCatalogService(auth);
        var images = new StoreImageService(auth);
        using var db = new InventoryDb(InventoryDb.Options(auth.OpenCurrentStore(user).DatabasePath));
        db.StoreSettings.Single().StoreId = Guid.NewGuid();
        db.SaveChanges();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.QueryAsync(new()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => images.ResolveAbsolutePathAsync("images/logo/test.png"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => images.SaveImageAsync(new(FileAt("image.png"), true)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => images.DeleteUnusedImageAsync("images/products/test.png"));
    }

    [Fact]
    public async Task TurkishNameSearchWorksInRealStoresBeforePaging()
    {
        var auth = new AuthSessionService(folder);
        var user = await auth.RegisterAsync("market", Guid.NewGuid().ToString(), "Owner");
        var store = auth.OpenCurrentStore(user);
        var catalog = new ProductCatalogService(auth);
        int category = store.SaveCategory(null, "Drinks");
        int product = await catalog.SaveAsync(new(null, "Vişne Şurubu", "SRP-1", null, category, null,
            5, 1, 0, 0, null, null, Guid.NewGuid()));
        Assert.Equal(product, Assert.Single((await catalog.QueryAsync(new("VİŞNE şurubu", PageSize: 1))).Items).Id);
        store.Record(new(product, MovementKind.Receipt, 2, store.Today, "", Guid.NewGuid()));
        var ledger = new PartyLedgerService(auth);
        int customer = await ledger.SaveCustomerAsync(new(null, "Özlem Işık", null, null, Guid.NewGuid()));
        Assert.Single((await ledger.GetCustomersAsync("ışık")).Items);
        var pos = new PosCheckoutService(auth);
        await pos.CompleteSaleAsync(new([new(product, 1)], 0, [], customer, Guid.NewGuid()));
        Assert.Single((await pos.QueryInvoicesAsync(new("özlem"))).Items);
        var orders = new PurchaseOrderService(auth);
        await orders.SaveSupplierAsync(new(null, "Çınar", null, null, 1, Guid.NewGuid()));
        Assert.Single((await orders.GetSuppliersAsync("çınar")).Items);
    }
}
