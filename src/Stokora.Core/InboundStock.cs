namespace Stokora.Core;

public sealed partial class Product
{
    public void ReceiveStock(long balance, int units, decimal cost, bool purchase)
    {
        if (balance < 0 || units is <= 0 or > InventoryRules.MaxQuantity || cost < 0 ||
            cost > long.MaxValue / 1_000_000m || decimal.Round(cost, 6) != cost)
            throw CheckoutPricing.Error("Amount");
        WeightedCost = decimal.Round((balance * WeightedCost + units * cost) / (balance + units),
            6, MidpointRounding.AwayFromZero);
        if (purchase) LastPurchaseCost = cost;
    }
}

public sealed partial class StockMovement
{
    public static StockMovement FromReceipt(PurchaseOrder order, PurchaseOrderItem line, int units, decimal cost, DateOnly day) =>
        new(new MovementInput(line.ProductId, MovementKind.Receipt, units, day, order.OrderNumber, Guid.NewGuid()))
        {
            UnitCostSnapshot = cost, SourceDocumentType = nameof(PurchaseOrder),
            SourceDocumentId = order.Id, SourceLineId = line.Id
        };

    public static StockMovement FromReturn(SalesReturn receipt, SalesReturnItem line) =>
        new(new MovementInput(line.ProductId, MovementKind.Return, line.Quantity,
            DateOnly.FromDateTime(receipt.CreatedAt), receipt.ReturnNumber, Guid.NewGuid()))
        {
            UnitCostSnapshot = line.UnitCostSnapshot, SourceDocumentType = nameof(SalesReturn),
            SourceDocumentId = receipt.Id, SourceLineId = line.Id
        };
}
