using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

/// <summary>Local demand forecasting plus permission-aware answers to the merchant's preset questions.</summary>
public sealed class MerchantAdvisorService(AuthSessionService auth) : IMerchantAdvisorService
{
    private readonly CommerceSession scope = new(auth);
    private readonly FinanceService finance = new(auth);
    private bool CanAnalyzeDemand => scope.Access.CanManageInventory || scope.Access.CanViewFinancialReports;
    private bool CanViewAmounts => scope.Access.CanViewFinancialReports && scope.Access.CanViewCostAndProfit;
    private static MerchantAnswerDto Restricted(string key) => new(key, W("Restricted"), "", "", true);
    private static string W(string key) => Words.Get("Advisor." + key);
    private static string F(string key, params object[] args) => Words.Format("Advisor." + key, args);

    public async Task<DemandForecastResultDto> ComputeProductForecastAsync(int productId, CancellationToken cancellationToken = default)
    {
        var data = await scope.Read(db =>
        {
            CommerceSession.Require(CanAnalyzeDemand);
            var product = db.Products.AsNoTracking().SingleOrDefault(p => p.Id == productId && !p.Archived)
                ?? throw new RuleException(Words.Get("Ürün bulunamadı."));
            var today = DateOnly.FromDateTime(DateTime.Today);
            var first = today.AddDays(-365);
            var moves = db.StockMovements.AsNoTracking().Where(m => m.ProductId == productId);
            var opening = moves.Where(m => m.Day < first).Sum(m => (long)m.Delta);
            var recent = moves.Where(m => m.Day >= first && m.Day <= today).ToList();
            var history = InventoryRules.DemandHistory(product.TrackedSince, today.AddDays(-1), recent, opening);
            return (product, today, history, balance: opening + recent.Sum(m => (long)m.Delta));
        }, cancellationToken).ConfigureAwait(false);

        // Model fitting must not hold the database transaction or the sign-in gate.
        var answer = await Task.Run(() =>
        {
            var forecast = new ForecastService(new SsaForecaster());
            var result = forecast.Get(data.history, data.today, data.product.SafetyStock, data.balance);
            var evaluation = result.Available ? forecast.Evaluate(data.history) : null;
            var name = DisplayName(data.product.Name);
            var text = result.Available
                ? F("Forecast", name, result.Demand, data.balance, data.product.SafetyStock, result.Suggested)
                : F("NotEnough", name, result.TrainingDays, ForecastService.MinimumDays);
            var points = result.History.Select(h => new ForecastPointDto(h.Day, h.Units is float v ? checked((int)v) : null, null))
                .Concat(result.Future.Select(h => new ForecastPointDto(h.Day, null,
                    checked((int)Math.Round(h.Units!.Value, MidpointRounding.AwayFromZero))))).ToArray();
            return new DemandForecastResultDto(productId, name, result.Available, result.TrainingDays,
                evaluation is null ? null : decimal.Round((decimal)evaluation.SsaMae, 3),
                checked((int)result.Suggested), points, text);
        }, cancellationToken).ConfigureAwait(false);
        CommerceSession.Require(ReferenceEquals(auth.CurrentSession, scope.User));
        return answer;
    }

    private string DisplayName(string name) => scope.User.IsDemo ? Words.Sample(name) : name;

    public async Task<MerchantAnswerDto> AskAsync(string questionKey, CancellationToken cancellationToken = default)
    {
        var key = questionKey.Trim().ToLowerInvariant();
        if (key.Split(':') is ["forecast" or "restock", var code] && int.TryParse(code, out int id))
        {
            if (!CanAnalyzeDemand)
                return await scope.Read(_ => Restricted(key), cancellationToken).ConfigureAwait(false);
            var result = await ComputeProductForecastAsync(id, cancellationToken).ConfigureAwait(false);
            return new(key, result.ExplanationText, W("Formula"), W("Caveat"), false);
        }

        if (key == "profit" && CanViewAmounts)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var report = await finance.GetProfitLossAsync(today.AddDays(-6), today, cancellationToken).ConfigureAwait(false);
            return new(key, F("Profit", report.NetProfit!.Value, scope.User.Store.CurrencyCode), W("ProfitFormula"), W("ProfitNote"), false);
        }

        return await scope.Read(db => Answer(db, key), cancellationToken).ConfigureAwait(false);
    }

    private MerchantAnswerDto Answer(InventoryDb db, string key)
    {
        var allowed = key switch
        {
            "profit" => false, // Authorized profit requests are handled by the finance service above.
            "stock_value" => CanViewAmounts,
            "top_sellers" => scope.Access.CanViewFinancialReports,
            "dead_stock" => CanAnalyzeDemand,
            "low_stock" => CanAnalyzeDemand || scope.Access.CanSellPos,
            _ => (bool?)null
        };
        if (allowed is false) return Restricted(key);
        if (allowed is null)
            return new(key, W("Help"), "", "", false);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var active = db.Products.AsNoTracking().Where(p => !p.Archived);
        if (key == "top_sellers")
        {
            var sold = WeeklySales.ByProduct(db, today, includeProfit: false);
            var ranked = active.Select(p => new { p.Id, p.Name }).AsEnumerable()
                .Select(p => (p.Id, p.Name, Units: sold.GetValueOrDefault(p.Id).Units))
                .Where(p => p.Units > 0).OrderByDescending(p => p.Units).ThenBy(p => p.Id).ToArray();
            return new(key, ListText(ranked.Length, ranked.Take(5).Select(p => (p.Name, (long)p.Units))),
                W("Top"), W("Limit"), false);
        }
        var products = active.Select(p => new
        {
            p.Id, p.Name, p.TrackedSince, p.LowLimit, p.WeightedCost,
            Balance = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Delta)
        });
        if (key == "stock_value")
        {
            var rows = products.Select(p => new { p.Balance, p.WeightedCost }).AsEnumerable();
            decimal total = 0;
            var unknown = 0;
            foreach (var row in rows)
            {
                total += row.Balance * row.WeightedCost;
                if (row.Balance > 0 && row.WeightedCost == 0) unknown++;
            }
            var currency = db.StoreSettings.Select(s => s.CurrencyCode).Single();
            return new(key, F("Value", total, currency), W("ValueFormula"), F("UnknownCost", unknown), false);
        }

        var since = today.AddDays(-29);
        var sales = db.StockMovements.Where(m => m.Kind == MovementKind.Sale && m.Day >= since && m.Day <= today);
        var selected = key switch
        {
            "low_stock" => products.Where(p => p.Balance <= p.LowLimit).Select(p => new { p.Id, p.Name, Units = p.Balance }),
            _ => products.Where(p => p.TrackedSince <= since && p.Balance > 0 && !sales.Any(m => m.ProductId == p.Id))
                .Select(p => new { p.Id, p.Name, Units = p.Balance })
        };
        var ordered = key == "low_stock" ? selected.OrderBy(p => p.Units) : selected.OrderByDescending(p => p.Units);
        var top = ordered.ThenBy(p => p.Id).Take(5).ToArray();
        var formula = key == "low_stock" ? "Low" : "Dead";
        return new(key, ListText(selected.Count(), top.Select(p => (p.Name, p.Units))),
            W(formula), W("Limit"), false);
    }

    internal string ListText(int count, IEnumerable<(string Name, long Units)> items) =>
        F("List", count, string.Join(" · ", items.Select(p => $"{DisplayName(p.Name)} ({p.Units:N0})")));
}
