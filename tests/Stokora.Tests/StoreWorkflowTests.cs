using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task EveryInvoiceAndPurchaseAppearsOnceAcrossPagesIncludingTiesAndUnpaidSearch()
    {
        var auth = new AuthSessionService(folder);
        await auth.StartDemoSessionAsync();
        var pos = new PosCheckoutService(auth);
        var orders = new PurchaseOrderService(auth);
        using var db = new InventoryDb(InventoryDb.Options(FileAt("demo.db")));
        var invoices = db.SalesInvoices.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).ToArray();
        Assert.True(invoices.Length > 100);
        // Force an identical timestamp across a page boundary.
        foreach (var invoice in invoices.Take(34)) invoice.CreatedAt = invoices[0].CreatedAt;
        db.SaveChanges();
        var all = await ReadPages(n => pos.QueryInvoicesAsync(new(PageNumber: n, PageSize: 30)));
        Assert.Equal(invoices.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Select(i => i.Id),
            all.Select(i => i.InvoiceId));
        var due = await ReadPages(n => pos.QueryInvoicesAsync(new(UnpaidOnly: true, PageNumber: n, PageSize: 3)));
        Assert.NotEmpty(due);
        Assert.Equal(all.Where(i => i.RemainingDebt > 0), due);
        Assert.Equal(all[^1], Assert.Single((await pos.QueryInvoicesAsync(new(Search: all[^1].InvoiceNumber.ToLowerInvariant()))).Items));
        Assert.Empty((await pos.QueryInvoicesAsync(new(PageNumber: all.Count + 1))).Items);

        var purchaseRows = await ReadPages(n => orders.GetOrdersAsync(null, n, 30));
        Assert.True(purchaseRows.Count > 100);
        Assert.Equal(db.PurchaseOrders.OrderByDescending(o => o.OrderedAt).ThenByDescending(o => o.Id).Select(o => o.Id).ToArray(),
            purchaseRows.Select(o => o.Id));
        var supplier = purchaseRows[^1].SupplierId;
        var filtered = await ReadPages(n => orders.GetOrdersAsync(supplier, n, 3));
        Assert.Equal(purchaseRows.Where(o => o.SupplierId == supplier), filtered);
        await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        var restricted = await new PosCheckoutService(auth).QueryInvoicesAsync(new());
        Assert.Equal(0, restricted.TotalCount);
        Assert.Empty(restricted.Items);
    }

    private static async Task<List<T>> ReadPages<T>(Func<int,Task<PagedResult<T>>> query)
    {
        List<T> rows = [];
        for (int n = 1;; n++)
        {
            var page = await query(n);
            Assert.Equal(n, page.PageNumber);
            Assert.Equal(Math.Min(page.PageSize, page.TotalCount - rows.Count), page.Items.Count);
            rows.AddRange(page.Items);
            if (rows.Count == page.TotalCount) return rows;
        }
    }

    [Fact]
    public async Task ArchivedFilterIsAppliedBeforeCountingAndPaging()
    {
        var (_, _, catalog, item) = await CatalogFixture();
        int id = await catalog.SaveAsync(item with { Name = "Zebra" });
        await catalog.ArchiveAsync(id, true);
        var only = await catalog.QueryAsync(new(ArchivedOnly: true, PageSize: 1));
        Assert.Equal(1, only.TotalCount);
        Assert.Equal(id, Assert.Single(only.Items).Id);
        Assert.Empty((await catalog.QueryAsync(new(ArchivedOnly: true, PageSize: 1, PageNumber: 2))).Items);
        Assert.DoesNotContain((await catalog.QueryAsync(new())).Items, p => p.Id == id);
        await catalog.ArchiveAsync(id, false);
        Assert.Empty((await catalog.QueryAsync(new(ArchivedOnly: true))).Items);
    }

    [Fact]
    public async Task ReceiveSellReturnCollectAndPayReconcileAcrossStockFinanceAndBackup()
    {
        var t = await OpenTill(tax: .20m);
        // This fixture references a fictitious image. A real backup must have no dangling image paths.
        await new ProductCatalogService(t.Auth).SaveAsync(t.Item with { Id = t.Product, ImageRelativePath = null,
            InitialCostPrice = null, RequestId = Guid.NewGuid() });
        var orders = new PurchaseOrderService(t.Auth);
        int supplier = await orders.SaveSupplierAsync(new(null, "Tea house", null, null, 3, Guid.NewGuid()));
        int po = await orders.CreateOrderAsync(new(supplier, [new(t.Product, 10, 8.50m)], Guid.NewGuid()));
        var line = Assert.Single(await orders.GetOrderLinesAsync(po));
        await orders.ReceiveOrderAsync(new(po, [new(line.PurchaseOrderItemId, 10, 8.50m)], DateTime.Now, Guid.NewGuid()));
        var catalog = new ProductCatalogService(t.Auth);
        var tea = await catalog.FindByBarcodeOrSkuAsync(t.Item.Barcode!);
        Assert.Equal(20, tea!.Balance);
        Assert.Equal(8m, tea.WeightedCost);
        await t.Ledger.RecordPaymentAsync(new(PartyType.Supplier, supplier, nameof(PurchaseOrder), po,
            PaymentMethod.BankTransfer, 85, null, Guid.NewGuid()));
        Assert.Equal(0, Assert.Single((await orders.GetOrdersAsync(supplier)).Items).DerivedRemainingDebt);
        var cart = t.Cart(4, 12) with { CustomerId = t.Customer, DiscountAmount = 2 };
        var sold = await t.Pos.CompleteSaleAsync(cart);
        Assert.Equal(57.60m, sold.NetTotal);
        Assert.Equal(45.60m, sold.RemainingDebt);
        var service = new ReturnsService(t.Auth);
        var returned = await service.CreateReturnAsync(new(sold.InvoiceId,
            [new(Assert.Single(sold.Lines).InvoiceItemId, 1)], "Changed order", Guid.NewGuid()));
        Assert.Equal(14.40m, returned.RefundTotal);
        var outstanding = Assert.Single((await t.Pos.QueryInvoicesAsync(new(UnpaidOnly: true))).Items);
        Assert.Equal(31.20m, outstanding.RemainingDebt);
        await t.Ledger.RecordPaymentAsync(new(PartyType.Customer, t.Customer, nameof(SalesInvoice), sold.InvoiceId,
            PaymentMethod.Card, outstanding.RemainingDebt, null, Guid.NewGuid()));
        Assert.Empty((await t.Pos.QueryInvoicesAsync(new(UnpaidOnly: true))).Items);
        Assert.Equal(17, (await catalog.FindByBarcodeOrSkuAsync(t.Item.Barcode!))!.Balance);
        var day = t.Store.Today;
        await t.Finance.AddExpenseAsync(new("Courier", "Transport", 3m, day, null, Guid.NewGuid()));
        var report = await t.Finance.GetProfitLossAsync(day, day);
        Assert.Equal(36m, report.NetSales);
        Assert.Equal(24m, report.TotalCogs);
        Assert.Equal(12m, report.GrossProfit);
        Assert.Equal(9m, report.NetProfit);
        var settings = new StoreSettingsService(t.Auth);
        var path = FileAt("workflow.zip");
        var backup = await settings.BackupStoreAsync(path);
        Assert.Equal(backup, await settings.ValidateBackupAsync(path));
    }
}
