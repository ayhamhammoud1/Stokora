using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

/// <summary>Local demand forecasting plus permission-aware answers to the merchant's preset questions.</summary>
public sealed class MerchantAdvisorService(AuthSessionService auth) : IMerchantAdvisorService
{
    private readonly CommerceSession scope = new(auth);
    private readonly FinanceService finance = new(auth);
    private static string W(string key) => Words.Get("Advisor." + key);
    private static string F(string key, params object[] args) => Words.Format("Advisor." + key, args);

    public async Task<DemandForecastResultDto> ComputeProductForecastAsync(int productId, CancellationToken cancellationToken = default)
    {
        var data = await scope.Read(db =>
        {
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

    private string DisplayName(string name)
    {
        if (!scope.User.IsDemo) return name;
        var key = "Sample." + name;
        var translated = Words.Get(key);
        return translated == key ? name : translated;
    }

    public async Task<MerchantAnswerDto> AskAsync(string questionKey, CancellationToken cancellationToken = default)
    {
        var key = questionKey.Trim().ToLowerInvariant();
        if (key.Split(':') is ["forecast" or "restock", var code] && int.TryParse(code, out int id))
        {
            var result = await ComputeProductForecastAsync(id, cancellationToken).ConfigureAwait(false);
            return new(key, result.ExplanationText, W("Formula"), W("Caveat"), false);
        }

        if (key == "profit" && scope.Access.CanViewFinancialReports && scope.Access.CanViewCostAndProfit)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var report = await finance.GetProfitLossAsync(today.AddDays(-6), today, cancellationToken).ConfigureAwait(false);
            return new(key, F("Profit", report.NetProfit!.Value, scope.User.Store.CurrencyCode), W("ProfitFormula"), W("ProfitNote"), false);
        }

        return await scope.Read(db => Answer(db, key), cancellationToken).ConfigureAwait(false);
    }

    private MerchantAnswerDto Answer(InventoryDb db, string key)
    {
        if (key == "profit" || (key == "stock_value" && !scope.Access.CanViewCostAndProfit))
            return new(key, W("Restricted"), "", "", true);
        if (key is not ("stock_value" or "low_stock" or "dead_stock" or "top_sellers"))
            return new(key, W("Help"), "", "", false);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var active = db.Products.AsNoTracking().Where(p => !p.Archived);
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

        var since = today.AddDays(key == "top_sellers" ? -6 : -29);
        var sales = db.StockMovements.Where(m => m.Kind == MovementKind.Sale && m.Day >= since && m.Day <= today);
        var selected = key switch
        {
            "top_sellers" => active.Select(p => new { p.Id, p.Name,
                Units = sales.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Quantity) }).Where(p => p.Units > 0),
            "low_stock" => products.Where(p => p.Balance <= p.LowLimit).Select(p => new { p.Id, p.Name, Units = p.Balance }),
            _ => products.Where(p => p.TrackedSince <= since && p.Balance > 0 && !sales.Any(m => m.ProductId == p.Id))
                .Select(p => new { p.Id, p.Name, Units = p.Balance })
        };
        var ordered = key == "low_stock" ? selected.OrderBy(p => p.Units) : selected.OrderByDescending(p => p.Units);
        var top = ordered.ThenBy(p => p.Id).Take(5).ToArray();
        var formula = key switch { "top_sellers" => "Top", "low_stock" => "Low", _ => "Dead" };
        return new(key, ListText(selected.Count(), top.Select(p => (p.Name, p.Units))),
            W(formula), W("Limit"), false);
    }

    internal string ListText(int count, IEnumerable<(string Name, long Units)> items) =>
        F("List", count, string.Join(" · ", items.Select(p => $"{DisplayName(p.Name)} ({p.Units:N0})")));
}
