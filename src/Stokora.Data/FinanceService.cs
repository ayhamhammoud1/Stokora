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
            return SalesLedger.ProfitLoss(db,from,to);
        }, cancellationToken);
}
