using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

public sealed class DashboardService(AuthSessionService auth) : IDashboardService
{
    private readonly CommerceSession scope = new(auth);
    private readonly PosCheckoutService pos = new(auth);
    private readonly MerchantAdvisorService advisor = new(auth);

    public Task<DashboardSummaryDto> GetSummaryAsync(ChartRange range, CancellationToken cancellationToken = default) =>
        scope.Read(db =>
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var first = range switch
            {
                ChartRange.Daily => today.AddDays(-6),
                ChartRange.Weekly => today.AddDays(-27),
                ChartRange.Monthly => new DateOnly(today.Year, today.Month, 1).AddMonths(-5),
                _ => throw new ArgumentOutOfRangeException(nameof(range))
            };
            var storewide = scope.Access.CanViewFinancialReports;
            var sales = storewide || scope.Access.CanSellPos;
            var costs = storewide && scope.Access.CanViewCostAndProfit;
            var days = sales ? SalesLedger.Days(db, first, today, storewide ? null : scope.User.EmployeeId) : [];
            var now = days.GetValueOrDefault(today) ?? new SalesDay();
            var points = new List<RevenuePointDto>();
            for (var date = first; sales && date <= today;)
            {
                var next = range == ChartRange.Monthly ? date.AddMonths(1) : date.AddDays(range == ChartRange.Weekly ? 7 : 1);
                var bucket = days.Where(d => d.Key >= date && d.Key < next).Select(d => d.Value).ToArray();
                var label = date.ToString(range == ChartRange.Monthly ? "MMM yyyy" : "dd/MM");
                points.Add(new(label, bucket.Sum(d => d.Net), costs ? bucket.Sum(d => d.Profit) : null,
                    costs ? bucket.Sum(d => d.Profit - d.Expenses) : null));
                date = next;
            }

            var cutoff = today.AddDays(-29);
            var inventory = (from p in db.Products where !p.Archived
                let balance = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Delta)
                select new
                {
                    p.Id, p.Name, p.Sku, p.LowLimit, Balance = balance, Cost = costs ? p.WeightedCost : 0m,
                    Dead = balance > 0 && p.TrackedSince <= cutoff &&
                        !db.StockMovements.Any(m => m.ProductId == p.Id && m.Kind == MovementKind.Sale && m.Day >= cutoff)
                }).ToArray();

            var sold = storewide ? WeeklySales.ByProduct(db, today, costs) : [];
            var highlights = inventory.Select(p =>
            {
                var s = sold.GetValueOrDefault(p.Id);
                return new ProductHighlightDto(p.Id, p.Name, p.Sku, s.Units, checked((int)p.Balance), p.LowLimit,
                    p.Balance <= p.LowLimit, costs ? s.Profit : null);
            }).ToArray();
            var top = highlights.Where(h => h.SoldUnits7d > 0).OrderByDescending(h => h.SoldUnits7d).ThenBy(h => h.ProductId).Take(5);
            var alerts = highlights.Where(h => h.IsLow).OrderBy(h => h.Balance).ThenBy(h => h.ProductId).Take(5);
            var healthy = inventory.Count(p => !p.Dead && p.Balance > p.LowLimit);
            var score = inventory.Length == 0 ? 0 : (int)Math.Round(100m * healthy / inventory.Length);
            var lowCount = highlights.Count(h => h.IsLow);
            var recommendation = lowCount == 0 ? null : Words.Format("Dashboard.Reorder",
                advisor.ListText(lowCount, alerts.Select(h => (h.Name, (long)h.Balance))));
            return new DashboardSummaryDto(now.Net, costs ? now.Profit : null, costs ? now.Profit - now.Expenses : null,
                costs ? decimal.Round(inventory.Sum(p => p.Cost * p.Balance), 2, MidpointRounding.AwayFromZero) : null,
                inventory.Length, lowCount, inventory.Count(p => p.Dead), score, points,
                top.UnionBy(alerts, h => h.ProductId).ToArray(),
                sales ? pos.QueryInvoices(db, new InvoiceQuery(PageSize: 5)).Items : [], recommendation);
        }, cancellationToken);
}

internal static class WeeklySales
{
    // Both the dashboard and the advisor count sales made in this seven-day
    // window net of returns against the original invoice lines.
    internal static Dictionary<int, (int Units, decimal Profit)> ByProduct(InventoryDb db, DateOnly today, bool includeProfit)
    {
        var start = today.AddDays(-6).ToDateTime(TimeOnly.MinValue);
        var end = today.ToDateTime(TimeOnly.MaxValue);
        var lines = from l in db.SalesInvoiceItems
                    join i in db.SalesInvoices on l.InvoiceId equals i.Id
                    where i.CreatedAt >= start && i.CreatedAt <= end
                    select new
                    {
                        l.ProductId, l.Quantity,
                        Profit = includeProfit ? l.LineGrossProfit : 0m,
                        Cost = includeProfit ? l.UnitCostSnapshot : 0m,
                        Returned = db.SalesReturnItems.Where(r => r.OriginalInvoiceItemId == l.Id).Sum(r => r.Quantity),
                        Refund = includeProfit ? db.SalesReturnItems.Where(r => r.OriginalInvoiceItemId == l.Id)
                            .Sum(r => r.LineRefundTotal - r.TaxShareRefund) : 0m
                    };
        static decimal Round(decimal n) => decimal.Round(n, 2, MidpointRounding.AwayFromZero);
        var sold = new Dictionary<int, (int Units, decimal Profit)>();
        foreach (var line in lines)
        {
            var previous = sold.GetValueOrDefault(line.ProductId);
            var restored = Round(Round(line.Cost * line.Quantity) * line.Returned / line.Quantity);
            sold[line.ProductId] = (checked(previous.Units + line.Quantity - line.Returned),
                previous.Profit + line.Profit - line.Refund + restored);
        }
        return sold;
    }
}
