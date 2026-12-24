using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task UpgradingTheStockOnlyDemoKeepsOriginalBalancesEditsAndNewSales()
    {
        var old = new AuthSessionService(folder) { IncludeDemoCommerce = false };
        var original = old.OpenCurrentStore(await old.StartDemoSessionAsync());
        var before = original.Products().ToDictionary(p => p.Id, p => p.Balance);
        Assert.Equal(14, before.Count);
        var custom = (await new ProductCatalogService(old).FindByBarcodeOrSkuAsync("EKP-061"))!;
        await new ProductCatalogService(old).SaveAsync(new(custom.Id, custom.Name, custom.Sku, "901010",
            custom.CategoryId, null, 885m, 260m, custom.LowLimit, custom.SafetyStock, null, null, Guid.NewGuid()));
        await old.SignOutAsync();

        var auth = new AuthSessionService(folder);
        var store = auth.OpenCurrentStore(await auth.StartDemoSessionAsync());
        var cards = store.Products().ToDictionary(p => p.Id);
        Assert.Equal(50, cards.Count);
        Assert.All(before, b => Assert.Equal(b.Value, cards[b.Key].Balance));
        var catalog = new ProductCatalogService(auth);
        Assert.Equal(885m, (await catalog.FindByBarcodeOrSkuAsync("901010"))!.SalePrice);
        var coffee = (await catalog.FindByBarcodeOrSkuAsync("KHV-001"))!;
        var pos = new PosCheckoutService(auth);
        var count = (await pos.QueryInvoicesAsync(new())).TotalCount;
        var sale = await pos.CompleteSaleAsync(new([new(coffee.Id, 1)], 0, [new(PaymentMethod.Cash, coffee.SalePrice)], null, Guid.NewGuid()));
        await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        await auth.SwitchDemoRoleAsync(EmployeeRole.Owner);
        var next = new AuthSessionService(folder);
        await next.StartDemoSessionAsync();
        Assert.Equal(count + 1, (await new PosCheckoutService(next).QueryInvoicesAsync(new())).TotalCount);
        Assert.Equal(coffee.Balance - 1, (await new ProductCatalogService(next).FindByBarcodeOrSkuAsync(coffee.Barcode!))!.Balance);
        Assert.Equal(sale.NetTotal, (await new PosCheckoutService(next).GetInvoiceAsync(sale.InvoiceId))!.NetTotal);
        var real = next.OpenCurrentStore(await next.RegisterAsync("real-owner", Guid.NewGuid().ToString(), "Owner"));
        Assert.Empty(real.Products());
        Assert.Equal(0, (await new PosCheckoutService(next).QueryInvoicesAsync(new())).TotalCount);
    }

    [Fact]
    public async Task EveryDemoDocumentReconcilesWithStockPaymentsAndTheDashboard()
    {
        var auth = new AuthSessionService(folder);
        await auth.StartDemoSessionAsync();
        using var db = new InventoryDb(InventoryDb.Options(FileAt("demo.db")));
        Assert.Equal(15, db.Customers.Count());
        Assert.Equal(8, db.Suppliers.Count());
        var invoices = db.SalesInvoices.ToList();
        var rows = db.SalesInvoiceItems.ToLookup(l => l.InvoiceId);
        var payments = db.Payments.ToLookup(p => p.SalesInvoiceId);
        var refunds = db.SalesReturns.ToLookup(r => r.OriginalInvoiceId);
        var moves = db.StockMovements.ToList();
        var links = moves.Where(m => m.Kind != MovementKind.Opening)
            .ToDictionary(m => (m.SourceDocumentType, m.SourceDocumentId, m.SourceLineId));
        Assert.True(invoices.Count > 100);
        Assert.NotEmpty(refunds);
        foreach (var i in invoices)
        {
            Assert.Equal(i.NetTotal, rows[i.Id].Sum(l => l.LineNetTotal));
            Assert.Equal(i.TotalCogs, rows[i.Id].Sum(l => l.Quantity * l.UnitCostSnapshot));
            var remaining = i.NetTotal - payments[i.Id].Sum(p => p.Amount) - refunds[i.Id].Sum(r => r.RefundTotal);
            Assert.True(remaining >= 0 && (remaining == 0 || i.CustomerId.HasValue));
            foreach (var l in rows[i.Id])
                Assert.Equal(-l.Quantity, links[(nameof(SalesInvoice), i.Id, l.Id)].Delta);
        }
        foreach (var l in db.PurchaseOrderItems.Where(l => l.ReceivedQty > 0))
            Assert.Equal(l.ReceivedQty, links[(nameof(PurchaseOrder), l.PurchaseOrderId, l.Id)].Delta);
        foreach (var l in db.SalesReturnItems)
            Assert.Equal(l.Quantity, links[(nameof(SalesReturn), l.SalesReturnId, l.Id)].Delta);
        foreach (var product in moves.GroupBy(m => m.ProductId))
        {
            int balance = 0;
            foreach (var m in product.OrderBy(m => m.Day).ThenBy(m => m.Id))
            {
                balance += m.Delta;
                Assert.True(balance >= 0);
            }
        }
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dashboard = await new DashboardService(auth).GetSummaryAsync(ChartRange.Daily);
        var profit = await new FinanceService(auth).GetProfitLossAsync(today, today);
        Assert.True(profit.NetSales > 0 && profit.OperatingExpenses > 0);
        Assert.Equal(profit.NetSales, dashboard.TodaySales);
        Assert.Equal(profit.NetProfit, dashboard.TodayNetProfit);
        Assert.True((await new PosCheckoutService(auth).QueryInvoicesAsync(new(UnpaidOnly: true))).TotalCount > 0);
    }

    [Fact]
    public async Task DemoHasDistinctPhotosAndBarcodesLocalizedSearchAndOfflineBackup()
    {
        var auth = new AuthSessionService(folder);
        await auth.StartDemoSessionAsync();
        var catalog = new ProductCatalogService(auth);
        var cards = (await catalog.QueryAsync(new(PageSize: 100))).Items;
        Assert.Equal(50, cards.Count);
        Assert.Equal(50, cards.Select(p => p.Barcode).Distinct().Count());
        Assert.All(cards, p =>
        {
            Assert.Matches("^[0-9]{13}$", p.Barcode);
            Assert.True(p.SalePrice > p.WeightedCost && p.WeightedCost > 0);
        });
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var (language, term) in new[] { ("ar", "لوز"), ("en", "almond"), ("tr", "Badem") })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                Assert.Contains((await catalog.QueryAsync(new(Search: term))).Items, p => p.Sku == "SUT-002");
            }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return;
        var images = new StoreImageService(auth);
        var photos = new HashSet<string>();
        foreach (var p in cards)
        {
            var full = await images.ResolveAbsolutePathAsync(p.FullImageRelativePath);
            var small = await images.ResolveAbsolutePathAsync(p.ThumbnailRelativePath);
            Assert.NotNull(full);
            Assert.NotNull(small);
            using var original = new System.Drawing.Bitmap(full);
            using var thumbnail = new System.Drawing.Bitmap(small);
            Assert.True(original.Width > thumbnail.Width);
            Assert.Equal(112, thumbnail.Width);
            photos.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(small))));
        }
        Assert.Equal(50, photos.Count);
        var archive = new StoreSettingsService(auth);
        var backup = FileAt("demo.zip");
        var info = await archive.BackupStoreAsync(backup);
        Assert.Equal(100, info.IncludedImageCount);
        Assert.Equal(info, await archive.ValidateBackupAsync(backup));
    }
}
