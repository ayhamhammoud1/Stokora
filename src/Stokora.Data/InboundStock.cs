using Stokora.Core;

namespace Stokora.Data;

internal static class InboundStock
{
    internal static void Apply(InventoryDb db, int employee, IEnumerable<StockMovement> movements)
    {
        var rows = movements.ToArray();
        var ids = rows.Select(m => m.ProductId).Distinct().ToArray();
        var products = db.Products.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id);
        var balances = db.StockMovements.Where(m => ids.Contains(m.ProductId)).GroupBy(m => m.ProductId)
            .Select(g => new { Id = g.Key, Balance = g.Sum(m => (long)m.Delta) })
            .ToDictionary(x => x.Id, x => x.Balance);
        foreach (var move in rows)
        {
            var product = products[move.ProductId];
            long before = balances.GetValueOrDefault(product.Id);
            var original = product.WeightedCost;
            product.ReceiveStock(before, move.Quantity, move.UnitCostSnapshot, move.Kind == MovementKind.Receipt);
            balances[product.Id] = before + move.Quantity;
            if (original != product.WeightedCost)
                db.ProductPriceHistory.Add(new ProductPriceHistory
                {
                    ProductId = product.Id, EmployeeId = employee, OldCost = original, NewCost = product.WeightedCost,
                    OldSalePrice = product.SalePrice, NewSalePrice = product.SalePrice,
                    Reason = move.Note, ChangedAt = DateTime.UtcNow
                });
            db.StockMovements.Add(move);
        }
        db.SaveChanges();
    }
}
