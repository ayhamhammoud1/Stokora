using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task AccrualReportExcludesTaxCountsCostsAndExpensesOnlyOnce()
    {
        var t = await OpenTill(tax: 0.20m);
        var day = t.Store.Today;
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2, 0) with { CustomerId = t.Customer, DiscountAmount = 1 });
        Assert.Equal(28.80m, sale.NetTotal);
        var cmd = new AddExpenseCommand("Delivery","Freight",4.50m,day,null,Guid.NewGuid());
        var id = await t.Finance.AddExpenseAsync(cmd);
        Assert.Equal(id, await t.Finance.AddExpenseAsync(cmd));
        await Assert.ThrowsAsync<RuleException>(() => t.Finance.AddExpenseAsync(cmd with { Amount = 5m }));
        await Assert.ThrowsAsync<RuleException>(() => t.Finance.AddExpenseAsync(cmd with { Amount = -1m, RequestId = Guid.NewGuid() }));
        var report = await t.Finance.GetProfitLossAsync(day,day);
        Assert.Equal(25m, report.GrossSales);
        Assert.Equal(1m, report.Discounts);
        Assert.Equal(24m, report.NetSales);
        Assert.Equal(15m, report.TotalCogs);
        Assert.Equal(9m, report.GrossProfit);
        Assert.Equal(4.5m, report.NetProfit);
        Assert.Equal(id, Assert.Single(report.Expenses).Id);
        await t.Ledger.RecordPaymentAsync(new(PartyType.Customer,t.Customer,nameof(SalesInvoice),sale.InvoiceId,
            PaymentMethod.Card,sale.NetTotal,null,Guid.NewGuid()));
        Assert.Equal(4.5m, (await t.Finance.GetProfitLossAsync(day,day)).NetProfit);
        await t.Finance.DeleteExpenseAsync(id);
        Assert.Equal(9m, (await t.Finance.GetProfitLossAsync(day,day)).NetProfit);
        Assert.Equal(0m,(await t.Finance.GetProfitLossAsync(day.AddDays(-1),day.AddDays(-1))).NetProfit);
        await Assert.ThrowsAsync<RuleException>(() => t.Finance.GetProfitLossAsync(day,day.AddDays(-1)));
    }

    [Fact]
    public async Task ReturnSubtractsOnlyPretaxRevenueAndRestoresHistoricalCost()
    {
        var t = await OpenTill(tax: .20m);
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2, 0) with { CustomerId = t.Customer });
        using var db = t.Db();
        var refund = new SalesReturn { ReturnNumber = "R1", OriginalInvoiceId = sale.InvoiceId,
            EmployeeId = t.Auth.CurrentSession!.EmployeeId, RequestId = Guid.NewGuid(), CreatedAt = DateTime.Now,
            RefundTotal = 15m, RestoredCogs = 7.5m };
        db.Add(refund);
        db.SaveChanges();
        db.Add(new SalesReturnItem { SalesReturnId = refund.Id, OriginalInvoiceItemId = sale.Lines[0].InvoiceItemId,
            Quantity = 1, ProductId = t.Product, TaxShareRefund = 2.50m, UnitCostSnapshot = 7.50m, LineRefundTotal = 15m });
        db.SaveChanges();
        var report = await t.Finance.GetProfitLossAsync(t.Store.Today,t.Store.Today);
        Assert.Equal(12.50m, report.ReturnsTotal);
        Assert.Equal(7.50m, report.TotalCogs);
        Assert.Equal(5m, report.NetProfit);
        Assert.Equal(15m, (await t.Pos.GetInvoiceAsync(sale.InvoiceId))!.RemainingDebt);
        Assert.Equal(15m, (await t.Ledger.GetCustomersAsync(null)).Items.Single().DerivedReceivableBalance);
        Assert.Equal(15m, (await t.Ledger.GetLedgerAsync(PartyType.Customer,t.Customer)).Last().RunningBalance);
    }

    [Fact]
    public async Task FractionalDiscountTaxAndCostReconcilePerLine()
    {
        var t = await OpenTill(tax: .123456m);
        var lines = new List<CheckoutLineCommand> { new(t.Product,1) };
        for (var i = 1; i <= 3; i++)
        {
            var id = await new ProductCatalogService(t.Auth).SaveAsync(t.Item with { Sku = "EXTRA"+i, Barcode = null,
                SalePrice = 1.11m * i, InitialCostPrice = .134567m, RequestId = Guid.NewGuid() });
            t.Store.Record(new(id, MovementKind.Receipt,3,t.Store.Today,"",Guid.NewGuid()));
            lines.Add(new(id, i));
        }
        var cart = new CheckoutCommand(lines, 1.01m, [], t.Customer, Guid.NewGuid());
        var preview = await t.Pos.PreviewCheckoutAsync(cart);
        Assert.Equal(1.01m, preview.Lines.Sum(l => l.DiscountShare));
        Assert.Equal(preview.TaxAmount, preview.Lines.Sum(l => l.TaxShare));
        Assert.Equal(preview.NetTotal, preview.Lines.Sum(l => l.LineNetTotal));
        var free = await t.Pos.PreviewCheckoutAsync(cart with { DiscountAmount = preview.GrossSubtotal });
        Assert.Equal(0m, free.NetTotal);
        Assert.Equal(0m, free.TaxAmount);
        var sale = await t.Pos.CompleteSaleAsync(cart);
        Assert.Equal(preview.EstimatedGrossProfit, sale.Lines.Sum(l => l.LineGrossProfit));
        Assert.Equal(sale.GrossProfit, (await t.Finance.GetProfitLossAsync(t.Store.Today,t.Store.Today)).NetProfit);
    }

    [Fact]
    public async Task SupplierPaymentTargetsReceivedOrderAndRequiresPaymentPermission()
    {
        var t = await OpenTill();
        using var db = t.Db();
        var supplier = new Supplier { Name = "Coffee" };
        db.Add(supplier);
        db.SaveChanges();
        var order = new PurchaseOrder { SupplierId = supplier.Id, EmployeeId = t.Auth.CurrentSession!.EmployeeId,
            OrderNumber = "PO1", Status = PurchaseOrderStatus.Received, OrderedAt = DateTime.Now,
            TotalCost = 120m, RequestId = Guid.NewGuid() };
        db.Add(order);
        db.SaveChanges();
        var payment = new RecordPaymentCommand(PartyType.Supplier,supplier.Id,nameof(PurchaseOrder),order.Id,
            PaymentMethod.Cash,30m,null,Guid.NewGuid());
        await t.Ledger.RecordPaymentAsync(payment);
        Assert.Equal(90m,(await t.Ledger.GetLedgerAsync(PartyType.Supplier,supplier.Id)).Last().RunningBalance);
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Ledger.RecordPaymentAsync(payment));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => t.Finance.AddExpenseAsync(
            new("Delivery","Freight",1m,t.Store.Today,null,Guid.NewGuid())));
    }
}
