using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task InventoryServicesReuseValidationAndPreventDuplicateAdjustments()
    {
        var t = await OpenTill();
        var service = new CategoryService(t.Auth);
        var cmd = new SaveCategoryCommand(null,"Bakeware",Guid.NewGuid());
        int id = await service.SaveAsync(cmd);
        Assert.Equal(id, await service.SaveAsync(cmd));
        await service.SaveAsync(new(id,"Kitchen",Guid.NewGuid()));
        Assert.Contains(await service.GetAllAsync(), c => c.Name=="Kitchen");
        await service.DeleteAsync(id);
        await Assert.ThrowsAsync<RuleException>(() => service.DeleteAsync(t.Item.CategoryId));
        var moves = new InventoryMovementService(t.Auth);
        var count = new RecordAdjustmentCommand(t.Product,StockMovementKind.Decrease,4,t.Store.Today,"Counted",Guid.NewGuid());
        await moves.RecordAdjustmentAsync(count);
        await moves.RecordAdjustmentAsync(count);
        await Assert.ThrowsAsync<RuleException>(() => moves.RecordAdjustmentAsync(count with { Quantity=8,RequestId=Guid.NewGuid() }));
        await Assert.ThrowsAsync<RuleException>(() => moves.RecordAdjustmentAsync(count with { Kind=StockMovementKind.Sale,RequestId=Guid.NewGuid() }));
        Assert.Equal(6,t.Store.Products().Single(x => x.Id==t.Product).Balance);
        var result = await moves.QueryAsync(new(t.Product,t.Store.Today,t.Store.Today,StockMovementKind.Decrease));
        Assert.Equal(-4,Assert.Single(result.Items).Delta);
        var sale = await t.Pos.CompleteSaleAsync(t.Cart());
        var q = new MovementQuery(t.Product,Kind:StockMovementKind.Sale);
        var row = Assert.Single((await moves.QueryAsync(q)).Items);
        Assert.Equal(sale.InvoiceId,row.SourceDocumentId);
        Assert.Equal(7.5m,row.UnitCostSnapshot);
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        var cashier = new InventoryMovementService(t.Auth);
        Assert.Empty((await cashier.QueryAsync(q)).Items);
        var own = await t.Pos.CompleteSaleAsync(t.Cart());
        var ownRows = await cashier.QueryAsync(new(t.Product));
        Assert.Equal(1, ownRows.TotalCount);
        var visible = Assert.Single(ownRows.Items);
        Assert.Equal(own.InvoiceId, visible.SourceDocumentId);
        Assert.Null(visible.UnitCostSnapshot);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.RecordAdjustmentAsync(count));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new CategoryService(t.Auth).SaveAsync(cmd));
    }
}
