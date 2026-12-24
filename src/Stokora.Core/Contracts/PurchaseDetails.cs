namespace Stokora.Core.Contracts;

public sealed record PurchaseLineDto(int PurchaseOrderItemId, int ProductId, string Name, string Sku,
    int OrderedQuantity, int ReceivedQuantity, int RemainingQuantity, decimal UnitCost);

public interface IPurchaseOrderDetailsService : IPurchaseOrderService
{
    Task<IReadOnlyList<PurchaseLineDto>> GetOrderLinesAsync(int purchaseOrderId, CancellationToken cancellationToken = default);
}
