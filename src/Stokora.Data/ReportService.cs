using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;

namespace Stokora.Data;

public sealed class ReportService(AuthSessionService auth) : IReportService
{
    private readonly CommerceSession scope = new(auth);

    public Task<ReportPreviewDto> PreviewAsync(ReportFilterCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Read(db => Preview(db, cmd), cancellationToken);

    public async Task<ReportExportResultDto> ExportAsync(ReportFilterCommand cmd, CancellationToken cancellationToken = default)
    {
        var preview = await scope.Read(db =>
        {
            Require(scope.Access.CanExportReports);
            return Preview(db, cmd);
        }, cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => ReportFiles.Render(preview, cmd.Format), cancellationToken).ConfigureAwait(false);
    }

    private static string W(string key) => Words.Get("Rpt" + key);
    private static string Amount(decimal value) => value.ToString("F2");

    private ReportPreviewDto Preview(InventoryDb db, ReportFilterCommand cmd)
    {
        var rights = scope.Access;
        var stock = cmd.Type is ReportType.StockCount or ReportType.InventoryValuation;
        var period = cmd.Type is ReportType.SalesSummary or ReportType.ProfitAndLoss;
        Require(rights.CanViewFinancialReports || (cmd.Type == ReportType.StockCount && rights.CanManageInventory));
        if (cmd.Type is ReportType.ProfitAndLoss or ReportType.InventoryValuation)
            Require(rights.CanViewCostAndProfit);
        if (!Enum.IsDefined(cmd.Type) || !Enum.IsDefined(cmd.Format) ||
            (!stock && cmd.CategoryId != null) || (!period && (cmd.From != null || cmd.To != null)))
            throw new RuleException(W("Filter"));

        var today = DateOnly.FromDateTime(DateTime.Today);
        var currency = db.StoreSettings.Single().CurrencyCode;
        var title = W(cmd.Type.ToString());
        if (cmd.Type != ReportType.StockCount) title += " · " + currency;
        var rows = new List<IReadOnlyList<string>>();
        if (period)
        {
            var to = cmd.To ?? today;
            var from = cmd.From ?? new DateOnly(to.Year, to.Month, 1);
            var days = SalesLedger.Days(db, from, to);
            title += $" · {from:yyyy-MM-dd} — {to:yyyy-MM-dd} · {W("ExTax")}";
            bool profit = cmd.Type == ReportType.ProfitAndLoss;
            foreach (var (date, d) in days.OrderBy(kv => kv.Key))
            {
                if (!profit && d.Gross == 0 && d.Returned == 0) continue;
                rows.Add(profit
                    ? [date.ToString("yyyy-MM-dd"), Amount(d.Net), Amount(d.Cost), Amount(d.Profit), Amount(d.Expenses), Amount(d.Profit - d.Expenses)]
                    : [date.ToString("yyyy-MM-dd"), Amount(d.Gross), Amount(d.Discount), Amount(d.Returned), Amount(d.Net)]);
            }
            var total = days.Values.Sum(d => profit ? d.Profit - d.Expenses : d.Net);
            return new(cmd.Type, title, profit
                    ? [W("Day"), W("Net"), W("Cost"), W("GrossProfit"), W("Expenses"), W("Profit")]
                    : [W("Day"), W("Gross"), W("Discount"), W("Returns"), W("Net")],
                rows, W(profit ? "Profit" : "Net") + "  " + Amount(total));
        }

        title += $" · {today:yyyy-MM-dd}";
        if (stock)
        {
            bool value = cmd.Type == ReportType.InventoryValuation;
            var products = db.Products.Where(p => !p.Archived);
            if (cmd.CategoryId is int id)
            {
                var category = db.Categories.Where(c => c.Id == id).Select(c => c.Name).SingleOrDefault()
                    ?? throw new RuleException(W("Filter"));
                title += " · " + (scope.User.IsDemo ? Words.Sample(category) : category);
                products = products.Where(p => p.CategoryId == id);
            }
            var items = products.OrderBy(p => p.Name).ThenBy(p => p.Id).Select(p => new
            {
                p.Sku, p.Name, Cost = value ? p.WeightedCost : 0m,
                Units = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Delta)
            }).ToArray();
            foreach (var p in items)
            {
                var row = new List<string> { p.Sku, scope.User.IsDemo ? Words.Sample(p.Name) : p.Name, p.Units.ToString() };
                if (value) row.Add(Amount(decimal.Round(p.Units * p.Cost, 2, MidpointRounding.AwayFromZero)));
                rows.Add(row);
            }
            return new(cmd.Type, title, value ? [W("Sku"), W("Product"), W("Units"), W("Value")] :
                [W("Sku"), W("Product"), W("Units")], rows,
                value ? W("Value") + "  " + Amount(decimal.Round(items.Sum(p => p.Units * p.Cost), 2, MidpointRounding.AwayFromZero))
                      : W("Units") + "  " + items.Sum(p => p.Units));
        }

        var customers = PartyLedgerService.CustomerBalances(db, db.Customers.OrderBy(c => c.Name).ThenBy(c => c.Id), false);
        var suppliers = db.Suppliers.OrderBy(s => s.Name).ThenBy(s => s.Id).Select(s => new { s.Id, s.Name }).ToArray();
        var balances = PurchaseOrderService.SupplierBalances(db, suppliers.Select(s => s.Id).ToArray());
        foreach (var c in customers) rows.Add([W("Customer"), c.Name, Amount(c.DerivedReceivableBalance)]);
        foreach (var s in suppliers) rows.Add([W("Supplier"), s.Name, Amount(balances[s.Id])]);
        return new(cmd.Type, title, [W("Party"), W("Name"), W("Balance")], rows,
            Words.Format("RptDue", Amount(customers.Sum(c => c.DerivedReceivableBalance)), Amount(balances.Values.Sum())));
    }
}
