using System.Globalization;
using System.Text;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task ReportTotalsMatchCreditSalesReturnsAndCurrentBalances()
    {
        var t = await OpenTill(tax: .20m);
        var sale = await t.Pos.CompleteSaleAsync(t.Cart(2, 0) with { CustomerId = t.Customer });
        await new ReturnsService(t.Auth).CreateReturnAsync(new(sale.InvoiceId,
            [new(sale.Lines.Single().InvoiceItemId, 1)], "test", Guid.NewGuid()));
        var reports = new ReportService(t.Auth);
        var day = t.Store.Today;
        var filter = new ReportFilterCommand(ReportType.SalesSummary, day, day, null, ReportFormat.Csv);
        var sales = await reports.PreviewAsync(filter);
        Assert.Equal(12.5m.ToString("F2"), Assert.Single(sales.Rows).Last());
        var profits = await reports.PreviewAsync(filter with { Type = ReportType.ProfitAndLoss });
        Assert.Equal(5m.ToString("F2"), Assert.Single(profits.Rows).Last());
        var current = filter with { Type = ReportType.PartyBalances, From = null, To = null };
        var balances = await reports.PreviewAsync(current);
        Assert.Equal(15m.ToString("F2"), balances.Rows.Single(r => r[1] == "Ayla").Last());
        var valuation = await reports.PreviewAsync(current with { Type = ReportType.InventoryValuation, CategoryId = t.Item.CategoryId });
        Assert.Equal(67.5m.ToString("F2"), valuation.Rows.Single(r => r[1] == t.Item.Name).Last());
        await Assert.ThrowsAsync<RuleException>(() => reports.PreviewAsync(filter with { To = day.AddDays(-1) }));
        await Assert.ThrowsAsync<RuleException>(() => reports.PreviewAsync(filter with { CategoryId = t.Item.CategoryId }));
        await t.Auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        var clerk = new ReportService(t.Auth);
        var count = current with { Type = ReportType.StockCount };
        Assert.Equal(3, (await clerk.PreviewAsync(count)).Headers.Count);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.ExportAsync(count));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.PreviewAsync(current));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => clerk.PreviewAsync(count with { Type = ReportType.InventoryValuation }));
    }

    [Fact]
    public async Task LocalizedFilesEscapeCustomerNamesAndProducePrintablePdf()
    {
        var t = await OpenTill();
        await t.Ledger.SaveCustomerAsync(new(null, "=2+3<script>", null, null, Guid.NewGuid()));
        var reports = new ReportService(t.Auth);
        var cmd = new ReportFilterCommand(ReportType.PartyBalances, null, null, null, ReportFormat.Csv);
        var csv = await reports.ExportAsync(cmd);
        Assert.Contains("\"'=2+3<script>\"", Encoding.UTF8.GetString(csv.Content));
        var before = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var (language, title) in new[] { ("tr-TR","Cari bakiyeler"), ("en-US","Customer and supplier balances"), ("ar-EG","أرصدة العملاء والموردين") })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                var html = Encoding.UTF8.GetString((await reports.ExportAsync(cmd with { Format = ReportFormat.HtmlReceipt })).Content);
                Assert.Contains(title, html);
                Assert.Contains(language == "ar-EG" ? "dir=\"rtl\"" : "dir=\"ltr\"", html);
                Assert.DoesNotContain("<script>", html);
            }
            var pdf = await reports.ExportAsync(cmd with { Format = ReportFormat.Pdf });
            Assert.Equal("application/pdf", pdf.MimeType);
            Assert.True(pdf.Content.AsSpan().StartsWith("%PDF-"u8));
            Assert.Contains("%%EOF", Encoding.ASCII.GetString(pdf.Content[^100..]));
        }
        finally { CultureInfo.CurrentUICulture = before; }
    }
}
