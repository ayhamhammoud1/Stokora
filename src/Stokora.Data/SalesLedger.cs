using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

// All totals use the document date and exclude sales tax. Debtor payments do not generate new revenue.
internal sealed class SalesDay
{
    internal decimal Gross, Discount, Returned, Cost, Expenses;
    internal decimal Net => Gross - Discount - Returned;
    internal decimal Profit => Net - Cost;
}

internal static class SalesLedger
{
    internal static Dictionary<DateOnly, SalesDay> Days(InventoryDb db, DateOnly from, DateOnly to, int? employee = null)
    {
        if (from > to) throw CheckoutPricing.Error("Dates");
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.ToDateTime(TimeOnly.MaxValue);
        var days = new Dictionary<DateOnly,SalesDay>();
        SalesDay At(DateOnly day)
        {
            if (!days.TryGetValue(day, out var row)) days[day] = row = new();
            return row;
        }
        var sales = db.SalesInvoices.Where(i => i.CreatedAt >= start && i.CreatedAt <= end &&
            (employee == null || employee == i.EmployeeId));
        foreach (var s in sales.GroupBy(i => i.CreatedAt.Date).Select(g => new
            { Day = g.Key, Gross = g.Sum(i => i.GrossSubtotal), Discount = g.Sum(i => i.DiscountAmount), Cost = g.Sum(i => i.TotalCogs) }))
        {
            var row = At(DateOnly.FromDateTime(s.Day));
            row.Gross = s.Gross;
            row.Discount = s.Discount;
            row.Cost = s.Cost;
        }
        var returns = db.SalesReturns.Where(r => r.CreatedAt >= start && r.CreatedAt <= end);
        if (employee.HasValue)
            returns = returns.Where(r => db.SalesInvoices.Any(i => i.Id == r.OriginalInvoiceId && i.EmployeeId == employee));
        foreach (var r in returns.GroupBy(r => r.CreatedAt.Date).Select(g => new
            { Day = g.Key, Refund = g.Sum(r => r.RefundTotal), Restored = g.Sum(r => r.RestoredCogs) }))
        {
            var row = At(DateOnly.FromDateTime(r.Day));
            row.Returned = r.Refund;
            row.Cost -= r.Restored;
        }
        var tax = from line in db.SalesReturnItems join r in returns on line.SalesReturnId equals r.Id
                  group line by r.CreatedAt.Date into g select new { Day = g.Key, Amount = g.Sum(l => l.TaxShareRefund) };
        foreach (var t in tax) At(DateOnly.FromDateTime(t.Day)).Returned -= t.Amount;
        if (!employee.HasValue)
            foreach (var e in db.Expenses.Where(e => e.Day >= from && e.Day <= to).GroupBy(e => e.Day)
                         .Select(g => new { Day = g.Key, Amount = g.Sum(e => e.Amount) }))
                At(e.Day).Expenses = e.Amount;
        return days;
    }

    internal static ProfitLossReportDto ProfitLoss(InventoryDb db, DateOnly from, DateOnly to)
    {
        var days = Days(db,from,to).Values;
        var expenses = db.Expenses.Where(e => e.Day >= from && e.Day <= to).OrderByDescending(e => e.Day)
            .ThenByDescending(e => e.Id).Select(e => new ExpenseDto(e.Id,e.Title,e.Category,e.Amount,e.Day,e.Note)).ToArray();
        var grossProfit = days.Sum(d => d.Profit);
        var operating = expenses.Sum(e => e.Amount);
        return new(from,to,days.Sum(d => d.Gross),days.Sum(d => d.Discount),days.Sum(d => d.Returned),
            days.Sum(d => d.Net),days.Sum(d => d.Cost),grossProfit,operating,grossProfit - operating,expenses);
    }
}
