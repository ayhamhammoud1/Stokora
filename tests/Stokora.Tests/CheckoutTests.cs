using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    private sealed record Till(AuthSessionService Auth, InventoryStore Store, int Product, int Customer, SaveProductCommand Item)
    {
        public PosCheckoutService Pos => new(Auth);
        public PartyLedgerService Ledger => new(Auth);
        public FinanceService Finance => new(Auth);
        public InventoryDb Db() => new(InventoryDb.Options(Store.DatabasePath));
        public CheckoutCommand Cart(int units = 1, decimal amount = 12.50m) => new([new(Product, units)], 0,
            amount == 0 ? [] : [new(PaymentMethod.Cash, amount)], null, Guid.NewGuid());
    }

    private async Task<Till> OpenTill(int stock = 10, decimal tax = 0)
    {
        var (auth, store, catalog, item) = await CatalogFixture();
        var id = await catalog.SaveAsync(item);
        store.Record(new MovementInput(id, MovementKind.Receipt, stock, store.Today, "", Guid.NewGuid()));
        var customer = await new PartyLedgerService(auth).SaveCustomerAsync(new(null, "Ayla", "998", "note", Guid.NewGuid()));
        var till = new Till(auth, store, id, customer, item);
        using var db = till.Db();
        db.StoreSettings.Single().DefaultTaxRate = tax;
        db.SaveChanges();
        return till;
    }

    [Fact]
    public async Task SplitTenderAndDiscountMatchPreviewAndStockAndRemainHistorical()
    {
        var t = await OpenTill(tax: .20m);
        var cmd = t.Cart() with
        {
            Lines = [new(t.Product, 1), new(t.Product, 2)], DiscountAmount = 2.50m,
            Payments = [new(PaymentMethod.Cash, 20m), new(PaymentMethod.Card, 22m)]
        };
        var preview = await t.Pos.PreviewCheckoutAsync(cmd);
        Assert.Equal(37.50m, preview.GrossSubtotal);
        Assert.Equal(7m, preview.TaxAmount);
        Assert.Equal(42m, preview.NetTotal);
        Assert.Equal(12.5m, preview.EstimatedGrossProfit);
        using var db = t.Db();
        Assert.Empty(db.SalesInvoices);
        var sale = await t.Pos.CompleteSaleAsync(cmd);
        Assert.Equal(sale.InvoiceId, (await t.Pos.CompleteSaleAsync(cmd)).InvoiceId);
        await Assert.ThrowsAsync<RuleException>(() => t.Pos.CompleteSaleAsync(cmd with { DiscountAmount = 1m }));
        Assert.Single(db.SalesInvoices);
        Assert.Equal(2, sale.Payments.Count);
        Assert.Equal(3, Assert.Single(sale.Lines).Quantity);
        Assert.Equal(0, sale.RemainingDebt);
        Assert.Equal(22.5m, sale.TotalCogs);
        var move = db.StockMovements.Single(m => m.SourceDocumentId == sale.InvoiceId);
        Assert.Equal(sale.Lines[0].InvoiceItemId, move.SourceLineId);
        Assert.Equal(7.5m, move.UnitCostSnapshot);
        Assert.Equal(-3, move.Delta);
        var catalog = new ProductCatalogService(t.Auth);
        await catalog.SaveAsync(t.Item with { Id = t.Product, Name = "Replacement", Sku = "T333", SalePrice = 80,
            InitialCostPrice = null, RequestId = Guid.NewGuid() });
        var saved = await t.Pos.GetInvoiceAsync(sale.InvoiceId);
        Assert.Equal("Black tea", saved!.Lines[0].ProductNameSnapshot);
        Assert.Equal("TEA-99", saved.Lines[0].ProductSkuSnapshot);
        Assert.Equal(12.50m, saved.Lines[0].UnitSalePrice);
        Assert.Equal(preview.EstimatedGrossProfit, saved.GrossProfit);
        Assert.Equal(7, (await catalog.FindByBarcodeOrSkuAsync("T333"))!.Balance);
        var rows = await t.Pos.QueryInvoicesAsync(new(sale.InvoiceNumber, t.Store.Today, t.Store.Today));
        Assert.Equal(12.50m, Assert.Single(rows.Items).GrossProfit);
    }

    [Fact]
    public async Task CreditAndFollowUpPaymentsReconcileAcrossDocuments()
    {
        var t = await OpenTill();
        var a = await t.Pos.CompleteSaleAsync(t.Cart(2, 5) with { CustomerId = t.Customer });
        var b = await t.Pos.CompleteSaleAsync(t.Cart(1, 0) with { CustomerId = t.Customer });
        Assert.Equal(20, a.RemainingDebt);
        Assert.Empty(b.Payments);
        var customers = await t.Ledger.GetCustomersAsync("998");
        Assert.Equal(32.5m, Assert.Single(customers.Items).DerivedReceivableBalance);
        var payment = new RecordPaymentCommand(PartyType.Customer, t.Customer, null, null, PaymentMethod.BankTransfer, 25, "", Guid.NewGuid());
        await t.Ledger.RecordPaymentAsync(payment);
        await t.Ledger.RecordPaymentAsync(payment);
        Assert.Equal(0, (await t.Pos.GetInvoiceAsync(a.InvoiceId))!.RemainingDebt);
        var unpaid = await t.Pos.QueryInvoicesAsync(new("Ayla", CustomerId: t.Customer, UnpaidOnly: true));
        Assert.Equal(7.50m, Assert.Single(unpaid.Items).RemainingDebt);
        Assert.Equal(7.50m, (await t.Ledger.GetLedgerAsync(PartyType.Customer, t.Customer)).Last().RunningBalance);
        var exact = payment with { Amount = 7.50m, DocumentType = nameof(SalesInvoice), DocumentId = b.InvoiceId, RequestId = Guid.NewGuid() };
        await Assert.ThrowsAsync<RuleException>(() => t.Ledger.RecordPaymentAsync(exact with { DocumentId = a.InvoiceId }));
        await Assert.ThrowsAsync<RuleException>(() => t.Ledger.RecordPaymentAsync(exact with { Amount = 7.51m }));
        await t.Ledger.RecordPaymentAsync(exact);
        Assert.Empty((await t.Pos.QueryInvoicesAsync(new(UnpaidOnly: true))).Items);
        Assert.Equal(0, (await t.Ledger.GetCustomersAsync(null)).Items.Single().DerivedReceivableBalance);
    }

    [Fact]
    public async Task PaidReturnDoesNotPreventCollectingLaterCreditSale()
    {
        await VerifyReturnSettlement(25m, 12.50m);
    }

    [Theory]
    [InlineData(1700, 450)]
    [InlineData(0, 0)]
    [InlineData(500, 0)]
    public Task PartialOrUnpaidInvoiceSettlesDebtBeforePayout(int paid, int payout) =>
        VerifyReturnSettlement(paid / 100m, payout / 100m);

    private async Task VerifyReturnSettlement(decimal paid, decimal payout)
    {
        var t = await OpenTill();
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2, paid) with { CustomerId = t.Customer });
        var service = new ReturnsService(t.Auth);
        var cmd = new CreateReturnCommand(sale.InvoiceId, [new(sale.Lines.Single().InvoiceItemId, 1)], "Test", Guid.NewGuid());
        var preview = await service.PreviewReturnAsync(cmd);
        var posted = await service.CreateReturnAsync(cmd);
        Assert.Equal(payout, preview.PayoutAmount);
        Assert.Equal(payout, posted.PayoutAmount);
        Assert.Equal(12.50m - payout, posted.DebtReduction);
        var remaining = Math.Max(0m, 12.50m - paid);
        Assert.Equal(remaining, (await t.Pos.GetInvoiceAsync(sale.InvoiceId))!.RemainingDebt);
        Assert.Equal(remaining, (await t.Ledger.GetLedgerAsync(PartyType.Customer, t.Customer)).Last().RunningBalance);
        var later = await t.Pos.CompleteSaleAsync(t.Cart(1, 0) with { CustomerId = t.Customer });
        var balance = remaining + 12.50m;
        Assert.Equal(balance, Assert.Single((await t.Ledger.GetCustomersAsync(null)).Items).DerivedReceivableBalance);
        var payment = new RecordPaymentCommand(PartyType.Customer, t.Customer, null, null, PaymentMethod.Cash, balance, "", Guid.NewGuid());
        await Assert.ThrowsAsync<RuleException>(() => t.Ledger.RecordPaymentAsync(payment with { Amount = balance + .01m }));
        await t.Ledger.RecordPaymentAsync(payment);
        Assert.Equal(0m, (await t.Pos.GetInvoiceAsync(later.InvoiceId))!.RemainingDebt);
        Assert.Equal(0m, (await t.Ledger.GetLedgerAsync(PartyType.Customer, t.Customer)).Last().RunningBalance);
        Assert.Equal(payout, (await service.CreateReturnAsync(cmd)).PayoutAmount);
        Assert.Empty((await t.Pos.QueryInvoicesAsync(new(UnpaidOnly: true))).Items);
    }

    [Fact]
    public async Task InvalidSalesHaveNoSideEffects()
    {
        var t = await OpenTill();
        var command = t.Cart();
        foreach (var bad in new[]
        {
            t.Cart(11), t.Cart(0), t.Cart(1, 13m), t.Cart(1, 0),
            command with { Lines = [] }, command with { RequestId = Guid.Empty },
            command with { Payments = [new((PaymentMethod)88, 12.50m)] },
            command with { Payments = [new(PaymentMethod.Cash, 1.001m)] },
            command with { CustomerId = -1 }, command with { DiscountAmount = 99 },
            command with { Lines = [new(t.Product, 6), new(t.Product, 5)] }
        }) await Assert.ThrowsAsync<RuleException>(() => t.Pos.CompleteSaleAsync(bad));
        await new ProductCatalogService(t.Auth).ArchiveAsync(t.Product, true);
        await Assert.ThrowsAsync<RuleException>(() => t.Pos.CompleteSaleAsync(command));
        using var db = t.Db();
        Assert.Empty(db.SalesInvoices);
        Assert.Empty(db.Payments);
        Assert.Equal(10, db.StockMovements.Where(m => m.ProductId == t.Product).Sum(m => m.Delta));
    }

    [Fact]
    public async Task PaymentFailureRollsBackSavedLinesAndInvoiceAndAllowsRetry()
    {
        var t = await OpenTill();
        var command = t.Cart();
        using var db = t.Db();
        db.Database.ExecuteSqlRaw("CREATE TRIGGER reject_pay BEFORE INSERT ON Payments BEGIN SELECT RAISE(ABORT,'test'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Pos.CompleteSaleAsync(command));
        Assert.Empty(db.SalesInvoices);
        Assert.Empty(db.SalesInvoiceItems);
        Assert.Empty(db.StockMovements.Where(m => m.SourceDocumentId != null));
        db.Database.ExecuteSqlRaw("DROP TRIGGER reject_pay;");
        await t.Pos.CompleteSaleAsync(command);
        Assert.Single(db.SalesInvoices);
    }

    [Fact]
    public async Task TwoIndependentSessionsCannotSellTheSameLastUnit()
    {
        var t = await OpenTill(1);
        var second = new AuthSessionService(folder) { IncludeDemoCommerce = false };
        await second.StartDemoSessionAsync();
        async Task<bool> Sell(PosCheckoutService pos)
        {
            try { await pos.CompleteSaleAsync(t.Cart()); return true; }
            catch (RuleException) { return false; }
        }
        var results = await Task.WhenAll(Sell(t.Pos), Sell(new PosCheckoutService(second)));
        Assert.Single(results, ok => ok);
        using var db = t.Db();
        Assert.Single(db.SalesInvoices);
        Assert.Equal(0, db.StockMovements.Where(m => m.ProductId == t.Product).Sum(m => m.Delta));
    }

    [Fact]
    public async Task CostFlagsAndSessionChangesAreEnforcedOnEveryEndpoint()
    {
        var t = await OpenTill();
        var original = t.Pos;
        var ownerSale = await original.CompleteSaleAsync(t.Cart());
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => original.GetInvoiceAsync(ownerSale.InvoiceId));
        var preview = await t.Pos.PreviewCheckoutAsync(t.Cart());
        Assert.Null(preview.TotalCogs);
        Assert.Null(preview.EstimatedGrossProfit);
        Assert.Null(preview.Lines.Single().UnitCostSnapshot);
        Assert.Null(await t.Pos.GetInvoiceAsync(ownerSale.InvoiceId));
        var sale = await t.Pos.CompleteSaleAsync(t.Cart());
        Assert.Null(sale.GrossProfit);
        Assert.Null(sale.TotalCogs);
        Assert.Null(sale.Lines[0].LineGrossProfit);
        Assert.Null((await t.Pos.QueryInvoicesAsync(new())).Items.Single().GrossProfit);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Pos.PreviewCheckoutAsync(t.Cart() with { DiscountAmount = 1 }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Finance.GetProfitLossAsync(t.Store.Today,t.Store.Today));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Ledger.GetLedgerAsync(PartyType.Customer,t.Customer));
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Pos.CompleteSaleAsync(t.Cart()));
    }
}
