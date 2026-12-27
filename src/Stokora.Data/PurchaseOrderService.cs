using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class PurchaseOrderService(AuthSessionService auth) : IPurchaseOrderDetailsService
{
    private readonly CommerceSession scope = new(auth);

    private void Check() => Require(scope.Access.CanManagePurchasesAndSuppliers && scope.Access.CanViewCostAndProfit);

    private static decimal Money(decimal value)
    {
        var rounded = decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        CheckMoney(rounded, true);
        return rounded;
    }

    private static void ValidateCost(decimal cost)
    {
        if (cost < 0 || cost > long.MaxValue / 1_000_000m || decimal.Round(cost, 6) != cost) throw Error("Amount");
    }

    public Task<int> SaveSupplierAsync(SaveSupplierCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Check();
            return scope.Once(db, cmd.RequestId, cmd, () =>
            {
                var supplier = cmd.Id is int id ? db.Suppliers.Find(id) ?? throw Error("Party") : new Supplier();
                if (cmd.LeadTimeDays < 0 || cmd.Phone?.Length > 40 || cmd.Email?.Length > 254) throw Error("Fields");
                supplier.Name = Text(cmd.Name, 120);
                supplier.Phone = cmd.Phone?.Trim();
                supplier.Email = cmd.Email?.Trim();
                supplier.LeadTimeDays = cmd.LeadTimeDays;
                if (cmd.Id == null) db.Add(supplier);
                db.SaveChanges();
                return supplier.Id;
            });
        }, cancellationToken);

    public Task<int> CreateOrderAsync(CreatePurchaseOrderCommand cmd, CancellationToken cancellationToken = default)
    {
        var request = cmd with { Lines = cmd.Lines.ToArray() };
        return scope.Write(db =>
        {
            Check();
            return scope.Once(db, request.RequestId, request, () =>
            {
                if (!db.Suppliers.Any(s => s.Id == request.SupplierId)) throw Error("Party");
                var ids = request.Lines.Select(l => l.ProductId).Distinct().ToArray();
                if (ids.Length == 0 || ids.Length != request.Lines.Count ||
                    db.Products.Count(p => !p.Archived && ids.Contains(p.Id)) != ids.Length) throw Error("Order");
                foreach (var line in request.Lines)
                {
                    if (line.Quantity is < 1 or > InventoryRules.MaxQuantity) throw Error("Order");
                    ValidateCost(line.UnitCost);
                }
                var order = new PurchaseOrder
                {
                    OrderNumber = request.RequestId.ToString("N"), RequestId = request.RequestId,
                    SupplierId = request.SupplierId, EmployeeId = scope.User.EmployeeId, OrderedAt = DateTime.Now,
                    Status = PurchaseOrderStatus.Ordered, TotalCost = Money(request.Lines.Sum(l => l.Quantity * l.UnitCost))
                };
                db.Add(order);
                db.SaveChanges();
                order.OrderNumber = FormattableString.Invariant($"PO-{order.OrderedAt:yyyyMMdd}-{order.Id:D6}");
                db.PurchaseOrderItems.AddRange(request.Lines.Select(l => new PurchaseOrderItem
                {
                    PurchaseOrderId = order.Id, ProductId = l.ProductId, OrderedQty = l.Quantity, UnitCost = l.UnitCost
                }));
                db.SaveChanges();
                return order.Id;
            });
        }, cancellationToken);
    }

    public Task<IReadOnlyList<PurchaseLineDto>> GetOrderLinesAsync(int purchaseOrderId, CancellationToken cancellationToken = default) =>
        scope.Read<IReadOnlyList<PurchaseLineDto>>(db =>
        {
            Check();
            return (from line in db.PurchaseOrderItems
                    join p in db.Products on line.ProductId equals p.Id
                    where line.PurchaseOrderId == purchaseOrderId orderby line.Id
                    select new PurchaseLineDto(line.Id, p.Id, p.Name, p.Sku, line.OrderedQty,
                        line.ReceivedQty, line.OrderedQty - line.ReceivedQty, line.UnitCost)).ToArray();
        }, cancellationToken);

    public Task ReceiveOrderAsync(ReceivePurchaseOrderCommand cmd, CancellationToken cancellationToken = default)
    {
        var request = cmd with { Lines = cmd.Lines.ToArray() };
        return scope.Write(db =>
        {
            Check();
            Require(scope.Access.CanManageInventory);
            return scope.Once(db, request.RequestId, request, () =>
            {
                var order = db.PurchaseOrders.Find(request.PurchaseOrderId) ?? throw Error("Order");
                var received = request.ReceivedAt.Kind == DateTimeKind.Utc ? request.ReceivedAt.ToLocalTime() : request.ReceivedAt;
                if (received.Date < order.OrderedAt.Date || received.Date > DateTime.Today ||
                    received.Date < order.ReceivedAt?.Date) throw Error("Dates");
                if (order.Status is not (PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived)
                    || request.Lines.Count == 0 || request.Lines.DistinctBy(l => l.PurchaseOrderItemId).Count() != request.Lines.Count)
                    throw Error("Order");
                var items = db.PurchaseOrderItems.Where(l => l.PurchaseOrderId == order.Id).ToDictionary(l => l.Id);
                var moves = new List<StockMovement>();
                foreach (var receipt in request.Lines)
                {
                    if (!items.TryGetValue(receipt.PurchaseOrderItemId, out var line) || receipt.ReceivedQuantity <= 0 ||
                        receipt.ReceivedQuantity > line.OrderedQty - line.ReceivedQty) throw Error("Order");
                    var cost = receipt.ActualUnitCost ?? line.UnitCost;
                    ValidateCost(cost);
                    line.ReceivedQty += receipt.ReceivedQuantity;
                    moves.Add(StockMovement.FromReceipt(order, line, receipt.ReceivedQuantity, cost, DateOnly.FromDateTime(received)));
                }
                var ids = moves.Select(m => m.ProductId).ToArray();
                if (db.Products.Any(p => ids.Contains(p.Id) && p.Archived)) throw Error("Order");
                var prior = ReceiptAmounts(db, [order.Id]).GetValueOrDefault(order.Id);
                order.TotalCost = Money(prior + moves.Sum(m => m.Quantity * m.UnitCostSnapshot) +
                    items.Values.Sum(i => (i.OrderedQty - i.ReceivedQty) * i.UnitCost));
                order.ReceivedAt = received;
                order.Status = items.Values.All(i => i.ReceivedQty == i.OrderedQty)
                    ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartiallyReceived;
                InboundStock.Apply(db, scope.User.EmployeeId, moves);
                return order.Id;
            });
        }, cancellationToken);
    }

    // Keep order prices intact. Actual delivery prices live on their respective stock movements.
    private static Dictionary<int,decimal> ReceiptAmounts(InventoryDb db, int[] ids) =>
        db.StockMovements.Where(m => m.SourceDocumentType == nameof(PurchaseOrder) && m.SourceDocumentId.HasValue &&
            ids.Contains(m.SourceDocumentId.Value) && m.Kind == MovementKind.Receipt)
            .Select(m => new { Id = m.SourceDocumentId!.Value, m.Quantity, m.UnitCostSnapshot }).AsEnumerable()
            .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.Sum(m => m.Quantity * m.UnitCostSnapshot));

    internal static Dictionary<int,decimal> Posted(InventoryDb db, PurchaseOrder[] orders)
    {
        var partials = ReceiptAmounts(db, orders.Where(o => o.Status == PurchaseOrderStatus.PartiallyReceived).Select(o => o.Id).ToArray());
        return orders.ToDictionary(o => o.Id, o => o.Status == PurchaseOrderStatus.Received
            ? o.TotalCost : Money(partials.GetValueOrDefault(o.Id)));
    }

    public Task<PagedResult<PurchaseOrderDto>> GetOrdersAsync(int? supplierId, int pageNumber = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) => scope.Read(db =>
    {
        Check();
        int skip = Offset(pageNumber, pageSize);
        var query = db.PurchaseOrders.AsNoTracking().Where(o => supplierId == null || o.SupplierId == supplierId);
        var count = query.Count();
        var page = (from o in query join s in db.Suppliers on o.SupplierId equals s.Id
                    orderby o.OrderedAt descending, o.Id descending
                    select new { Order = o, s.Name, Paid = db.Payments.Where(p => p.PurchaseOrderId == o.Id).Sum(p => p.Amount) })
                    .Skip(skip).Take(pageSize).ToArray();
        var posted = Posted(db, page.Select(r => r.Order).ToArray());
        return new PagedResult<PurchaseOrderDto>(page.Select(r => new PurchaseOrderDto(r.Order.Id, r.Order.OrderNumber,
            r.Order.SupplierId, r.Name, r.Order.Status, r.Order.TotalCost, r.Paid, posted[r.Order.Id] - r.Paid,
            r.Order.OrderedAt, r.Order.ReceivedAt)).ToArray(), count, pageNumber, pageSize);
    }, cancellationToken);

    public Task<PagedResult<SupplierSummaryDto>> GetSuppliersAsync(string? search, int pageNumber = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) => scope.Read(db =>
    {
        Check();
        int skip = Offset(pageNumber, pageSize);
        var query = db.Suppliers.AsNoTracking().AsQueryable();
        if (search?.Trim() is { Length: > 0 } term)
            query = query.Where(s => InventoryDb.NameContains(s.Name, term) || (s.Phone != null && s.Phone.Contains(term)) || (s.Email != null && s.Email.Contains(term)));
        var count = query.Count();
        var suppliers = query.OrderBy(s => s.Name).ThenBy(s => s.Id).Skip(skip).Take(pageSize).ToArray();
        var balances = SupplierBalances(db, suppliers.Select(s => s.Id).ToArray());
        return new PagedResult<SupplierSummaryDto>(suppliers.Select(s => new SupplierSummaryDto(s.Id, s.Name, s.Phone,
            s.Email, s.LeadTimeDays, balances[s.Id])).ToArray(), count, pageNumber, pageSize);
    }, cancellationToken);

    internal static Dictionary<int, decimal> SupplierBalances(InventoryDb db, int[] ids)
    {
        if (ids.Length == 0) return [];
        var orders = db.PurchaseOrders.AsNoTracking().Where(o => ids.Contains(o.SupplierId)).ToArray();
        var posted = Posted(db, orders);
        var totals = orders.GroupBy(o => o.SupplierId).ToDictionary(g => g.Key, g => g.Sum(o => posted[o.Id]));
        var paid = db.Payments.Where(p => p.SupplierId.HasValue && ids.Contains(p.SupplierId.Value))
            .GroupBy(p => p.SupplierId!.Value).Select(g => new { Id = g.Key, Paid = g.Sum(p => p.Amount) }).ToDictionary(x => x.Id, x => x.Paid);
        return ids.ToDictionary(id => id, id => totals.GetValueOrDefault(id) - paid.GetValueOrDefault(id));
    }
}
