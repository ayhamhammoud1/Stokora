using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task DashboardReconcilesTaxReturnsAndExpensesAndMasksRestrictedMetrics()
    {
        var t = await OpenTill(tax: .20m);
        var day = t.Store.Today;
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2, 30));
        await t.Finance.AddExpenseAsync(new("Delivery", "Fee", 2m, day, null, Guid.NewGuid()));
        await new ReturnsService(t.Auth).CreateReturnAsync(new(sale.InvoiceId,
            [new(sale.Lines.Single().InvoiceItemId, 1)], "test", Guid.NewGuid()));
        var dashboard = new DashboardService(t.Auth);
        foreach (var (range, n) in new[] { (ChartRange.Daily, 7), (ChartRange.Weekly, 4), (ChartRange.Monthly, 6) })
        {
            var d = await dashboard.GetSummaryAsync(range);
            Assert.Equal(12.5m, d.TodaySales);
            Assert.Equal(5m, d.TodayGrossProfit);
            Assert.Equal(3m, d.TodayNetProfit);
            Assert.Equal(n, d.RevenueSeries.Count);
            Assert.Equal(3m, d.RevenueSeries.Sum(p => p.NetProfit));
            if (d.LowStockCount > 0) Assert.False(string.IsNullOrWhiteSpace(d.TopAiRecommendationText));
            Assert.Equal(5m, d.BestSellersAndAlerts.Single(p => p.ProductId == t.Product).GrossProfit7d);
            Assert.Equal(sale.InvoiceId, Assert.Single(d.RecentInvoices).InvoiceId);
        }
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => dashboard.GetSummaryAsync(ChartRange.Daily));
        var clerk = await new DashboardService(t.Auth).GetSummaryAsync(ChartRange.Daily);
        Assert.Null(clerk.InventoryCostValue);
        Assert.Null(clerk.TodayGrossProfit);
        Assert.Empty(clerk.RecentInvoices);
        Assert.Empty(clerk.RevenueSeries);
        Assert.All(clerk.BestSellersAndAlerts, p => Assert.Null(p.GrossProfit7d));
    }
}
