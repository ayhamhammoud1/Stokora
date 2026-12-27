using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;

namespace Stokora.Data;

public sealed class CategoryService(AuthSessionService auth) : ICategoryService
{
    private readonly CommerceSession scope = new(auth);

    public Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        scope.Read<IReadOnlyList<CategoryDto>>(db => db.Categories.OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id,c.Name,db.Products.Count(p => p.CategoryId == c.Id))).ToList(), cancellationToken);

    public Task<int> SaveAsync(SaveCategoryCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManageCatalogAndPrices);
            return scope.Once(db,cmd.RequestId,cmd,() => InventoryStore.SaveCategory(db, cmd.Id, cmd.Name));
        }, cancellationToken);

    public Task DeleteAsync(int categoryId, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManageCatalogAndPrices);
            InventoryStore.DeleteCategory(db,categoryId);
            db.AuditLogs.Add(new AuditLog { EmployeeId = scope.User.EmployeeId, Action = "DeleteCategory",
                EntityName = nameof(Category), Summary = categoryId.ToString(), OccurredAt = DateTime.UtcNow });
            return db.SaveChanges();
        },cancellationToken);
}

public sealed class InventoryMovementService(AuthSessionService auth) : IInventoryMovementService
{
    private readonly CommerceSession scope = new(auth);

    public Task<PagedResult<InventoryMovementRowDto>> QueryAsync(MovementQuery query, CancellationToken cancellationToken = default) =>
        scope.Read(db =>
        {
            Require(scope.Access.CanManageInventory || scope.Access.CanSellPos || scope.Access.CanProcessReturns);
            if (query.From > query.To) throw CheckoutPricing.Error("Dates");
            int skip = Offset(query.PageNumber,query.PageSize);
            var rows = db.StockMovements.AsNoTracking();
            if (!scope.Access.CanManageInventory)
            {
                // Apply ownership before Count/Skip/Take. A sale and a return can
                // have the same numeric ID, so match the source type as well.
                var employee = scope.User.EmployeeId;
                var sales = scope.Access.CanSellPos;
                var returns = scope.Access.CanProcessReturns;
                rows = rows.Where(m =>
                    (sales && m.Kind == MovementKind.Sale && m.SourceDocumentType == nameof(SalesInvoice) &&
                     db.SalesInvoices.Any(i => i.Id == m.SourceDocumentId && i.EmployeeId == employee)) ||
                    (returns && m.Kind == MovementKind.Return && m.SourceDocumentType == nameof(SalesReturn) &&
                     db.SalesReturns.Any(r => r.Id == m.SourceDocumentId && r.EmployeeId == employee)));
            }
            if (query.ProductId is int product) rows = rows.Where(m => m.ProductId == product);
            if (query.From is DateOnly from) rows = rows.Where(m => m.Day >= from);
            if (query.To is DateOnly to) rows = rows.Where(m => m.Day <= to);
            if (query.Kind is { } kind)
            {
                var domain = kind.ToDomain();
                rows = rows.Where(m => m.Kind == domain);
            }
            var count = rows.Count();
            var cost = scope.Access.CanViewCostAndProfit;
            var page = (from m in rows join p in db.Products on m.ProductId equals p.Id
                        orderby m.Day descending,m.Id descending
                        select new { m.Id, m.ProductId, p.Name, p.Sku, m.Kind, m.Quantity, m.Delta,
                            Cost = cost && m.SourceDocumentType != null ? (decimal?)m.UnitCostSnapshot : null,
                            m.SourceDocumentType, m.SourceDocumentId, m.Day, m.Note })
                        .Skip(skip).Take(query.PageSize).ToArray();
            return new PagedResult<InventoryMovementRowDto>(page.Select(m => new InventoryMovementRowDto(
                checked((int)m.Id),m.ProductId,m.Name,m.Sku,m.Kind.ToContract(),m.Quantity,m.Delta,m.Cost,
                m.SourceDocumentType,m.SourceDocumentId,m.Day,m.Note)).ToArray(),count,query.PageNumber,query.PageSize);
        },cancellationToken);

    public Task RecordAdjustmentAsync(RecordAdjustmentCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManageInventory);
            if (cmd.Kind is not (StockMovementKind.Increase or StockMovementKind.Decrease))
                throw CheckoutPricing.Error("Fields");
            return scope.Once(db, cmd.RequestId, cmd, () => checked((int)InventoryStore.Record(db,
                new MovementInput(cmd.ProductId, cmd.Kind.ToDomain(), cmd.Quantity, cmd.Day,
                    Text(cmd.Reason,240), cmd.RequestId), DateOnly.FromDateTime(DateTime.Today))));
        },cancellationToken);
}
