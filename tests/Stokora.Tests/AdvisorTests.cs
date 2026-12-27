using System.Globalization;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task AdvisorExcludesReturnedUnitsAndEnforcesCashierAccess()
    {
        var t = await OpenTill(500);
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(500, 6250m));
        var advisor = new MerchantAdvisorService(t.Auth);
        Assert.Contains("Black tea", (await advisor.AskAsync("top_sellers")).AnswerText);
        await new ReturnsService(t.Auth).CreateReturnAsync(new(sale.InvoiceId,
            [new(sale.Lines.Single().InvoiceItemId, 500)], "Returned", Guid.NewGuid()));
        Assert.DoesNotContain("Black tea", (await advisor.AskAsync("top_sellers")).AnswerText);
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        var cashier = new MerchantAdvisorService(t.Auth);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cashier.ComputeProductForecastAsync(t.Product));
        foreach (var key in new[] { "top_sellers", "dead_stock", "stock_value", "profit", $"forecast:{t.Product}", $"restock:{t.Product}" })
            Assert.True((await cashier.AskAsync(key)).RestrictedByPermissions);
        Assert.False((await cashier.AskAsync("low_stock")).RestrictedByPermissions);
    }

    [Fact]
    public async Task AdvisorRunsLocalForecastAndExplainsMissingHistory()
    {
        var t = await OpenTill();
        var advisor = new MerchantAdvisorService(t.Auth);
        var recent = await advisor.ComputeProductForecastAsync(t.Product);
        Assert.False(recent.HasEnoughHistory);
        Assert.DoesNotContain(recent.Points, p => p.PredictedDemand.HasValue);
        var coffee = t.Store.Products().Single(p => p.Sku == "KHV-001");
        var forecast = await advisor.ComputeProductForecastAsync(coffee.Id);
        Assert.True(forecast.HasEnoughHistory);
        Assert.True(forecast.ReliableDaysCount >= ForecastService.MinimumDays);
        Assert.Equal(7,forecast.Points.Count(p => p.PredictedDemand.HasValue));
        Assert.NotNull(forecast.MeanAbsoluteError);
        Assert.True(forecast.MeanAbsoluteError >= 0);
        Assert.True(forecast.SuggestedOrderQuantity >= 0);
        var answer = await advisor.AskAsync($"restock:{t.Product}");
        Assert.Equal(recent.ExplanationText, answer.AnswerText);
        Assert.Contains("42", answer.AnswerText);
    }

    [Theory]
    [InlineData("ar-EG","الربح")]
    [InlineData("tr-TR","kâr")]
    [InlineData("en-US","profit")]
    public async Task AdvisorUsesStoreFiguresAndRoleInAllLanguages(string language, string profitWord)
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var t = await OpenTill();
            await t.Pos.CompleteSaleAsync(t.Cart());
            var advisor = new MerchantAdvisorService(t.Auth);
            foreach (var key in new[] { "top_sellers", "low_stock", "dead_stock", "stock_value", "profit" })
            {
                var answer = await advisor.AskAsync(key);
                Assert.False(answer.RestrictedByPermissions);
                Assert.NotEmpty(answer.FormulaUsed);
                Assert.DoesNotContain("Advisor.", answer.AnswerText);
            }
            var profit = await advisor.AskAsync("profit");
            Assert.Contains(profitWord, profit.AnswerText);
            Assert.Contains(5m.ToString("N2"), profit.AnswerText);
            await t.Auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => advisor.AskAsync("profit"));
            var cashier = new MerchantAdvisorService(t.Auth);
            Assert.True((await cashier.AskAsync("profit")).RestrictedByPermissions);
            Assert.True((await cashier.AskAsync("stock_value")).RestrictedByPermissions);
            Assert.False((await cashier.AskAsync("low_stock")).RestrictedByPermissions);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
