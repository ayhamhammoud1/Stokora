using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    private async Task<(AuthSessionService Auth, InventoryStore Store, IProductCatalogService Catalog, SaveProductCommand Item)> CatalogFixture()
    {
        var auth = new AuthSessionService(folder) { IncludeDemoCommerce = false };
        var session = await auth.StartDemoSessionAsync();
        var store = auth.OpenCurrentStore(session);
        var category = store.SaveCategory(null, "Test inventory");
        var item = new SaveProductCommand(null, "Black tea", "tea-99", "001222", category, null,
            12.50m, 7.5m, 3, 5, "images/products/tea.png", "Initial", Guid.NewGuid());
        return (auth, store, new ProductCatalogService(auth), item);
    }

    [Fact]
    public async Task CatalogKeepsPriceHistoryAcrossRetriesAndArchive()
    {
        var (_, store, catalog, item) = await CatalogFixture();
        int id = await catalog.SaveAsync(item);
        Assert.Equal(id, await catalog.SaveAsync(item));
        await Assert.ThrowsAsync<RuleException>(() => catalog.SaveAsync(item with { SalePrice = 11 }));
        var card = await catalog.FindByBarcodeOrSkuAsync(" 001222 ");
        Assert.NotNull(card);
        Assert.Equal(40m, card.MarginPercent);
        Assert.Equal(item.ImageRelativePath, card.FullImageRelativePath);
        Assert.Equal(id, (await catalog.FindByBarcodeOrSkuAsync("tea-99"))!.Id);
        var change = item with { Id = id, InitialCostPrice = null, SalePrice = 15m, RequestId = Guid.NewGuid() };
        await catalog.SaveAsync(change);
        await catalog.SaveAsync(change with { Name = "Black tea 2", RequestId = Guid.NewGuid() });
        var history = await catalog.GetPriceHistoryAsync(id);
        Assert.Equal(2, history.Count);
        Assert.Equal(12.50m, history[0].OldSalePrice);
        Assert.Equal(15m, history[0].NewSalePrice);
        Assert.Equal(7.5m, history[0].NewCost);
        Assert.True(store.RemoveOrArchive(id));
        Assert.Null(await catalog.FindByBarcodeOrSkuAsync(item.Sku));
        await catalog.ArchiveAsync(id, false);
        Assert.NotNull(await catalog.FindByBarcodeOrSkuAsync(item.Sku));
    }

    [Fact]
    public async Task CatalogProtectsCostsAndRejectsStaleSession()
    {
        var (auth, _, catalog, item) = await CatalogFixture();
        var id = await catalog.SaveAsync(item);
        await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.ArchiveAsync(id, true));
        var cashier = new ProductCatalogService(auth);
        var card = await cashier.FindByBarcodeOrSkuAsync(item.Barcode!);
        Assert.NotNull(card);
        Assert.Equal(12.5m, card.SalePrice);
        Assert.Null(card.WeightedCost);
        Assert.Null(card.LastPurchaseCost);
        Assert.Null(card.MarginPercent);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.GetPriceHistoryAsync(id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.SaveAsync(item));
        await auth.SignOutAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.QueryAsync(new()));
    }

    [Fact]
    public async Task CatalogRejectsAmbiguousCodesAndInvalidDataWithoutPartialChanges()
    {
        var (_, store, catalog, item) = await CatalogFixture();
        var id = await catalog.SaveAsync(item);
        foreach (var invalid in new[]
        {
            item with { Sku = "001222", Barcode = null },
            item with { Sku = "OTHER", Barcode = "tea-99" },
            item with { Sku = "OTHER", Barcode = "001222" },
            item with { Id = id, InitialCostPrice = 88m },
            item with { Id = id, ImageRelativePath = "images/products/../logo.png" },
            item with { Id = id, SalePrice = 2.456m },
            item with { Id = id, DefaultSupplierId = -1 }
        })
            await Assert.ThrowsAsync<RuleException>(() => catalog.SaveAsync(invalid with { RequestId = Guid.NewGuid() }));
        Assert.Throws<RuleException>(() => store.SaveProduct(null, new ProductInput("Conflict", "001222", item.CategoryId, 0, 0)));
        Assert.Single(await catalog.GetPriceHistoryAsync(id));
        Assert.Equal(item.SalePrice, (await catalog.FindByBarcodeOrSkuAsync(item.Sku))!.SalePrice);
    }

    [Fact]
    public async Task CatalogFiltersAndOrdersBeforePaging()
    {
        var (_, store, catalog, item) = await CatalogFixture();
        var id = await catalog.SaveAsync(item);
        await catalog.SaveAsync(item with { Sku = "Z2", Barcode = null, RequestId = Guid.NewGuid(), SalePrice = 3 });
        store.Record(new MovementInput(id, MovementKind.Receipt, 8, store.Today, "", Guid.NewGuid()));
        var query = new ProductQuery("tea", item.CategoryId, SortBy: "SalePrice", PageSize: 1);
        var page = await catalog.QueryAsync(query);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal("Z2", Assert.Single(page.Items).Sku);
        Assert.Equal(8, Assert.Single((await catalog.QueryAsync(query with { PageNumber = 2 })).Items).Balance);
        Assert.Equal(1, (await catalog.QueryAsync(query with { LowOnly = true })).TotalCount);
        Assert.Equal(0, (await catalog.QueryAsync(query with { DeadStockOnly = true })).TotalCount);
        Assert.Equal(id, Assert.Single((await catalog.QueryAsync(query with { SortBy = "Balance", Descending = true })).Items).Id);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => catalog.QueryAsync(query, new CancellationToken(true)));
    }
}
