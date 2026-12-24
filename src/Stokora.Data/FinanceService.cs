using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class FinanceService(AuthSessionService auth) : IFinanceService
{
    private readonly CommerceSession scope = new(auth);

    public Task<int> AddExpenseAsync(AddExpenseCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManageExpenses);
            return scope.Once(db, cmd.RequestId, cmd, () =>
            {
                CheckMoney(cmd.Amount);
                if (cmd.Day > DateOnly.FromDateTime(DateTime.Today) || cmd.Day == default) throw Error("Dates");
                if (cmd.Note?.Length > 240) throw Error("Fields");
                var expense = new Expense
                {
                    RequestId = cmd.RequestId, Title = Text(cmd.Title, 120), Category = Text(cmd.Category, 60),
                    Day = cmd.Day, Amount = cmd.Amount, Note = cmd.Note?.Trim()
                };
                db.Add(expense);
                db.SaveChanges();
                return expense.Id;
            });
        }, cancellationToken);

    public Task DeleteExpenseAsync(int expenseId, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManageExpenses);
            var expense = db.Expenses.Find(expenseId) ?? throw Error("Fields");
            db.AuditLogs.Add(new AuditLog { EmployeeId = scope.User.EmployeeId, Action = "DeleteExpense",
                EntityName = nameof(Expense), Summary = $"{expenseId}/{expense.RequestId:N}", OccurredAt = DateTime.UtcNow });
            db.Remove(expense);
            return db.SaveChanges();
        }, cancellationToken);

    // Accrual basis: payment dates do not move revenue. Sales tax is not revenue.
    public Task<ProfitLossReportDto> GetProfitLossAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        scope.Read(db =>
        {
            Require(scope.Access.CanViewFinancialReports && scope.Access.CanViewCostAndProfit);
            if (from > to) throw Error("Dates");
            var start = from.ToDateTime(TimeOnly.MinValue);
            var end = to.ToDateTime(TimeOnly.MaxValue);
            var invoices = db.SalesInvoices.Where(i => i.CreatedAt >= start && i.CreatedAt <= end)
                .GroupBy(i => 1).Select(g => new
                {
                    Gross = g.Sum(i => i.GrossSubtotal), Discount = g.Sum(i => i.DiscountAmount), Cost = g.Sum(i => i.TotalCogs)
                }).SingleOrDefault();
            var returns = db.SalesReturns.Where(r => r.CreatedAt >= start && r.CreatedAt <= end);
            var returnedTax = (from line in db.SalesReturnItems join r in returns on line.SalesReturnId equals r.Id
                               select line.TaxShareRefund).Sum();
            var refunded = returns.Sum(r => r.RefundTotal) - returnedTax;
            var cogs = (invoices?.Cost ?? 0m) - returns.Sum(r => r.RestoredCogs);
            var expenses = db.Expenses.Where(e => e.Day >= from && e.Day <= to).OrderByDescending(e => e.Day)
                .ThenByDescending(e => e.Id).Select(e => new ExpenseDto(e.Id, e.Title, e.Category, e.Amount, e.Day, e.Note)).ToArray();
            var operating = expenses.Sum(e => e.Amount);
            var sales = invoices?.Gross ?? 0m;
            var discounts = invoices?.Discount ?? 0m;
            var revenue = sales - discounts - refunded;
            return new ProfitLossReportDto(from, to, sales, discounts, refunded, revenue, cogs, revenue - cogs,
                operating, revenue - cogs - operating, expenses);
        }, cancellationToken);
}
