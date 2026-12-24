using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task PartialReturnsReconcileEveryCentAndNeverRestockTwice()
    {
        var t = await OpenTill(tax: .13m);
        var invoice = await t.Pos.CompleteSaleAsync(t.Cart(3,0) with { CustomerId = t.Customer, DiscountAmount = 1.01m });
        var service = new ReturnsService(t.Auth);
        var item = invoice.Lines.Single().InvoiceItemId;
        await new ProductCatalogService(t.Auth).SaveAsync(t.Item with { Id = t.Product, Name = "Renamed", SalePrice = 100,
            InitialCostPrice = null, RequestId = Guid.NewGuid() });
        decimal refund = 0, discount = 0, tax = 0, cogs = 0;
        for (var i = 0; i < 3; i++)
        {
            var cmd = new CreateReturnCommand(invoice.InvoiceId, [new(item,1)],"test",Guid.NewGuid());
            var preview = await service.PreviewReturnAsync(cmd);
            var available = await service.GetReturnableInvoiceAsync(invoice.InvoiceNumber);
            Assert.Equal(3 - i, available!.Lines.Single().RemainingReturnableQuantity);
            var saved = await service.CreateReturnAsync(cmd);
            Assert.Equal(preview.RefundTotal, saved.RefundTotal);
            Assert.Equal(saved.ReturnId, (await service.CreateReturnAsync(cmd)).ReturnId);
            Assert.Equal("Black tea", saved.Lines.Single().ProductNameSnapshot);
            refund += saved.RefundTotal;
            tax += saved.Lines.Single().TaxShareRefund;
            discount += saved.Lines.Single().DiscountShareRefund;
            cogs += saved.RestoredCogs!.Value;
        }
        Assert.Equal(invoice.NetTotal, refund);
        Assert.Equal(invoice.TaxAmount, tax);
        Assert.Equal(invoice.DiscountAmount, discount);
        Assert.Equal(invoice.TotalCogs, cogs);
        Assert.Equal(0, (await t.Pos.GetInvoiceAsync(invoice.InvoiceId))!.RemainingDebt);
        Assert.Equal(0, (await t.Finance.GetProfitLossAsync(t.Store.Today,t.Store.Today)).NetProfit);
        Assert.Equal(10, t.Store.Products().Single(x => x.Id == t.Product).Balance);
        await Assert.ThrowsAsync<RuleException>(() => service.CreateReturnAsync(new(invoice.InvoiceId,[new(item,1)],null,Guid.NewGuid())));
    }

    [Fact]
    public async Task CannotMixInvoicesOrReturnTooManyUnitsOrUseOldSession()
    {
        var t = await OpenTill();
        var a = await t.Pos.CompleteSaleAsync(t.Cart());
        var b = await t.Pos.CompleteSaleAsync(t.Cart());
        var returns = new ReturnsService(t.Auth);
        var line = new ReturnLineCommand(a.Lines.Single().InvoiceItemId,1);
        await Assert.ThrowsAsync<RuleException>(() => returns.CreateReturnAsync(new(b.InvoiceId,[line],null,Guid.NewGuid())));
        await Assert.ThrowsAsync<RuleException>(() => returns.CreateReturnAsync(new(a.InvoiceId,[line,line],null,Guid.NewGuid())));
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => returns.GetReturnableInvoiceAsync(a.InvoiceNumber));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new ReturnsService(t.Auth).GetReturnableInvoiceAsync(a.InvoiceNumber));
        using var db = t.Db();
        Assert.Empty(db.SalesReturns);
    }

    [Fact]
    public async Task PartialDeliveryChargesActualReceivedCostAndUpdatesMovingAverage()
    {
        var t = await OpenTill();
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2,25));
        var orders = new PurchaseOrderService(t.Auth);
        var supplier = new SaveSupplierCommand(null,"Roaster","123",null,4,Guid.NewGuid());
        int id = await orders.SaveSupplierAsync(supplier);
        Assert.Equal(id,await orders.SaveSupplierAsync(supplier));
        var cmd = new CreatePurchaseOrderCommand(id,[new(t.Product,5,10)],Guid.NewGuid());
        var order = await orders.CreateOrderAsync(cmd);
        Assert.Equal(order,await orders.CreateOrderAsync(cmd));
        var line = Assert.Single(await orders.GetOrderLinesAsync(order));
        Assert.Equal(0,(await orders.GetOrdersAsync(id)).Items.Single().DerivedRemainingDebt);
        var receipt = new ReceivePurchaseOrderCommand(order,[new(line.PurchaseOrderItemId,2,12.50m)],DateTime.Now,Guid.NewGuid());
        await orders.ReceiveOrderAsync(receipt);
        await orders.ReceiveOrderAsync(receipt);
        var partial = Assert.Single((await orders.GetOrdersAsync(id)).Items);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, partial.Status);
        Assert.Equal(25,partial.DerivedRemainingDebt);
        Assert.Equal(55,partial.TotalCost);
        Assert.Equal(3,Assert.Single(await orders.GetOrderLinesAsync(order)).RemainingQuantity);
        var catalog = new ProductCatalogService(t.Auth);
        Assert.Equal(8.50m,(await catalog.FindByBarcodeOrSkuAsync(t.Item.Sku))!.WeightedCost);
        var payment = new RecordPaymentCommand(PartyType.Supplier,id,nameof(PurchaseOrder),order,PaymentMethod.Cash,20,null,Guid.NewGuid());
        await Assert.ThrowsAsync<RuleException>(() => t.Ledger.RecordPaymentAsync(payment with { Amount = 26 }));
        await t.Ledger.RecordPaymentAsync(payment);
        Assert.Equal(5, (await orders.GetSuppliersAsync("Roast")).Items.Single().DerivedPayableBalance);
        await Assert.ThrowsAsync<RuleException>(() => orders.ReceiveOrderAsync(receipt with
            { RequestId = Guid.NewGuid(), Lines = [new(line.PurchaseOrderItemId,4,null)] }));
        await orders.ReceiveOrderAsync(receipt with { RequestId = Guid.NewGuid(), Lines = [new(line.PurchaseOrderItemId,3,null)] });
        var final = (await orders.GetOrdersAsync(null)).Items.Single();
        Assert.Equal(PurchaseOrderStatus.Received, final.Status);
        Assert.Equal(35,final.DerivedRemainingDebt);
        Assert.Equal(35,(await t.Ledger.GetLedgerAsync(PartyType.Supplier,id)).Last().RunningBalance);
        Assert.Equal(35,(await orders.GetSuppliersAsync(null)).Items.Single().DerivedPayableBalance);
        var report = await new ReportService(t.Auth).PreviewAsync(new(ReportType.PartyBalances, null, null, null, ReportFormat.Csv));
        Assert.Equal(35m.ToString("F2"), report.Rows.Single(r => r[1] == "Roaster").Last());
        var product = await catalog.FindByBarcodeOrSkuAsync(t.Item.Sku);
        Assert.Equal(13,product!.Balance);
        Assert.Equal(10,product.LastPurchaseCost);
        Assert.Equal(8.846154m,product.WeightedCost);
        var refund = await new ReturnsService(t.Auth).CreateReturnAsync(new(sale.InvoiceId,[new(sale.Lines.Single().InvoiceItemId,2)],null,Guid.NewGuid()));
        Assert.Equal(15m,refund.RestoredCogs);
        Assert.Equal(8.666667m,(await catalog.FindByBarcodeOrSkuAsync(t.Item.Sku))!.WeightedCost);
        Assert.Equal(10,(await catalog.FindByBarcodeOrSkuAsync(t.Item.Sku))!.LastPurchaseCost);
    }

    [Fact]
    public async Task PurchaseValidationAndPermissionsBlockInvalidChanges()
    {
        var t = await OpenTill();
        var orders = new PurchaseOrderService(t.Auth);
        var id = await orders.SaveSupplierAsync(new(null,"Supply",null,null,1,Guid.NewGuid()));
        await Assert.ThrowsAsync<RuleException>(() => orders.CreateOrderAsync(new(id,[new(t.Product,0,1)],Guid.NewGuid())));
        await Assert.ThrowsAsync<RuleException>(() => orders.CreateOrderAsync(new(id,[new(t.Product,1,-2)],Guid.NewGuid())));
        var order = await orders.CreateOrderAsync(new(id,[new(t.Product,4,22m)],Guid.NewGuid()));
        var line = (await orders.GetOrderLinesAsync(order)).Single();
        var bad = new ReceivePurchaseOrderCommand(order,[new(line.PurchaseOrderItemId,1,null),new(-1,2,null)],DateTime.Now,Guid.NewGuid());
        await Assert.ThrowsAsync<RuleException>(() => orders.ReceiveOrderAsync(bad));
        Assert.Equal(0,(await orders.GetOrderLinesAsync(order)).Single().ReceivedQuantity);
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new PurchaseOrderService(t.Auth).GetOrdersAsync(id));
    }
}
