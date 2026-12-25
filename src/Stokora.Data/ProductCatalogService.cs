using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

/// <summary>Create one instance per authenticated session, including after a demo role switch.</summary>
public sealed class ProductCatalogService : IProductCatalogService
{
    private readonly AuthSessionService auth;
    private readonly UserSessionDto session;

    public ProductCatalogService(AuthSessionService auth)
    {
        this.auth = auth;
        session = auth.CurrentSession ?? throw new UnauthorizedAccessException();
    }

    private Task<T> Read<T>(Func<InventoryDb, DateOnly, T> query, CancellationToken token) =>
        auth.InSessionAsync(session, store =>
        {
            using var db = store.Open();
            return query(db, store.Today);
        }, token);

    private Task<T> Write<T>(Func<InventoryDb, DateOnly, T> operation, CancellationToken token) =>
        auth.InSessionAsync(session, store =>
        {
            if (!session.Permissions.CanManageCatalogAndPrices) throw new UnauthorizedAccessException();
            return store.Write(db => operation(db, store.Today));
        }, token);

    public Task<PagedResult<ProductCardDto>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default) =>
        Read((db, today) => Query(db, today, query), cancellationToken);

    public Task<ProductCardDto?> FindByBarcodeOrSkuAsync(string code, CancellationToken cancellationToken = default) =>
        Read((db, today) => string.IsNullOrWhiteSpace(code) ? null :
            Query(db, today, new ProductQuery(PageSize: 1), code.Trim().ToUpperInvariant()).Items.SingleOrDefault(), cancellationToken);

    private PagedResult<ProductCardDto> Query(InventoryDb db, DateOnly today, ProductQuery query, string? exact = null)
    {
        if (query.PageSize is < 1 or > 250 || query.PageNumber < 1 || (long)(query.PageNumber - 1) * query.PageSize > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(query));
        var products = db.Products.AsNoTracking().AsQueryable();
        if (query.ArchivedOnly) products = products.Where(p => p.Archived);
        else if (!query.IncludeArchived) products = products.Where(p => !p.Archived);
        if (query.CategoryId is int category) products = products.Where(p => p.CategoryId == category);
        if (exact != null) products = products.Where(p => p.Sku == exact || p.Barcode == exact);
        if (query.Search?.Trim() is { Length: > 0 } search)
        {
            var key = search.ToUpperInvariant();
            // Resolve the small demo vocabulary in memory. Keep filtering and paging in SQLite.
            string[] aliases = session.IsDemo
                ? DemoItem.Items.Select(i => i.Name ?? DemoData.OriginalName(i.Sku))
                    .Where(n => Words.Sample(n).Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToArray()
                : [];
            products = products.Where(p => p.Name.ToUpper().Contains(key) || p.Name.Contains(search) ||
                p.Sku.Contains(key) || (p.Barcode != null && p.Barcode.Contains(key)) || aliases.Contains(p.Name));
        }

        // A new item is not considered dormant until it has been tracked for 30 days.
        var cutoff = today.AddDays(-29);
        var rows = from p in products
                   join c in db.Categories on p.CategoryId equals c.Id
                   join s in db.Suppliers on p.DefaultSupplierId equals s.Id into suppliers
                   from supplier in suppliers.DefaultIfEmpty()
                   let balance = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Delta)
                   select new
                   {
                       Product = p, Category = c.Name, Supplier = supplier == null ? null : supplier.Name,
                       Balance = balance, Low = balance <= p.LowLimit,
                       Dead = !p.Archived && balance > 0 && p.TrackedSince <= cutoff &&
                           !db.StockMovements.Any(m => m.ProductId == p.Id && m.Kind == MovementKind.Sale && m.Day >= cutoff)
                   };
        if (query.LowOnly == true) rows = rows.Where(r => r.Low);
        if (query.DeadStockOnly == true) rows = rows.Where(r => r.Dead);
        var total = exact == null ? rows.Count() : 0;
        var desc = query.Descending;
        var ordered = query.SortBy.ToUpperInvariant() switch
        {
            "SALEPRICE" => desc ? rows.OrderByDescending(r => r.Product.SalePrice) : rows.OrderBy(r => r.Product.SalePrice),
            "BALANCE" => desc ? rows.OrderByDescending(r => r.Balance) : rows.OrderBy(r => r.Balance),
            "SKU" => desc ? rows.OrderByDescending(r => r.Product.Sku) : rows.OrderBy(r => r.Product.Sku),
            "NAME" => desc ? rows.OrderByDescending(r => r.Product.Name) : rows.OrderBy(r => r.Product.Name),
            _ => throw new ArgumentException(nameof(query.SortBy))
        };
        var showCost = session.Permissions.CanViewCostAndProfit;
        var page = ordered.ThenBy(r => r.Product.Id).Skip((query.PageNumber - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new
            {
                r.Product.Id, r.Product.Name, r.Product.Sku, r.Product.Barcode, r.Product.CategoryId, r.Category,
                r.Product.DefaultSupplierId, r.Supplier, r.Product.ImageRelativePath, r.Product.SalePrice,
                Cost = showCost ? (decimal?)r.Product.WeightedCost : null,
                Last = showCost ? (decimal?)r.Product.LastPurchaseCost : null,
                r.Balance, r.Product.LowLimit, r.Product.SafetyStock, r.Low, r.Dead, r.Product.Archived
            }).ToArray();
        var cards = page.Select(r => new ProductCardDto(r.Id, r.Name, r.Sku, r.Barcode, r.CategoryId, r.Category,
            r.DefaultSupplierId, r.Supplier, StoreImageService.Thumbnail(r.ImageRelativePath), r.ImageRelativePath, r.SalePrice, r.Cost, r.Last,
            r.Cost is decimal cost && r.SalePrice > 0 ? decimal.Round((r.SalePrice - cost) * 100 / r.SalePrice, 2) : null,
            checked((int)r.Balance), r.LowLimit, r.SafetyStock, r.Low, r.Dead, r.Archived)).ToArray();
        return new(cards, exact == null ? total : cards.Length, query.PageNumber, query.PageSize);
    }

    public Task<int> SaveAsync(SaveProductCommand cmd, CancellationToken cancellationToken = default) =>
        Write((db, today) =>
        {
            if (cmd.RequestId == Guid.Empty) throw new RuleException(Words.Get("Catalog.Request"));
            if (cmd.InitialCostPrice.HasValue && !session.Permissions.CanViewCostAndProfit)
                throw new UnauthorizedAccessException();

            // An immediate SQLite write transaction serializes retries, including across app instances.
            var action = $"Product.Save/{cmd.RequestId:N}";
            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(cmd)));
            var previous = db.AuditLogs.SingleOrDefault(a => a.Action == action);
            if (previous != null)
            {
                if (previous.EmployeeId != session.EmployeeId || !previous.Summary.EndsWith("/" + fingerprint, StringComparison.Ordinal))
                    throw new RuleException(Words.Get("Catalog.Request"));
                return int.Parse(previous.Summary.Split('/')[0], System.Globalization.CultureInfo.InvariantCulture);
            }

            var input = new ProductInput(cmd.Name, cmd.Sku, cmd.CategoryId, cmd.LowLimit, cmd.SafetyStock);
            var product = cmd.Id is int id ? Find(db, id) : new Product(input, today);
            var oldCost = product.WeightedCost;
            var oldPrice = product.SalePrice;
            if (cmd.Id.HasValue) product.Update(input);
            var initial = !cmd.Id.HasValue || (oldCost == 0 && product.LastPurchaseCost == 0 &&
                !db.ProductPriceHistory.Any(h => h.ProductId == product.Id && h.NewCost != 0));
            product.SetCatalogDetails(cmd, initial);
            if (!db.Categories.Any(c => c.Id == product.CategoryId) ||
                (cmd.DefaultSupplierId is int supplier && !db.Suppliers.Any(s => s.Id == supplier)))
                throw new RuleException(Words.Get("Catalog.Invalid"));
            var barcode = product.Barcode;
            if (db.Products.Any(p => p.Id != product.Id &&
                (p.Sku == product.Sku || p.Barcode == product.Sku || (barcode != null && (p.Barcode == barcode || p.Sku == barcode)))))
                throw new RuleException(Words.Get("Catalog.Code"));

            if (!cmd.Id.HasValue) db.Products.Add(product);
            db.SaveChanges();
            var now = DateTime.UtcNow;
            if (!cmd.Id.HasValue || oldCost != product.WeightedCost || oldPrice != product.SalePrice)
                db.ProductPriceHistory.Add(new ProductPriceHistory
                {
                    ProductId = product.Id, EmployeeId = session.EmployeeId, ChangedAt = now,
                    OldCost = oldCost, NewCost = product.WeightedCost, OldSalePrice = oldPrice,
                    NewSalePrice = product.SalePrice, Reason = cmd.PriceChangeReason?.Trim()
                });
            db.AuditLogs.Add(new AuditLog
            {
                EmployeeId = session.EmployeeId, Action = action, EntityName = nameof(Product),
                Summary = FormattableString.Invariant($"{product.Id}/{fingerprint}"), OccurredAt = now
            });
            db.SaveChanges();
            return product.Id;
        }, cancellationToken);

    public Task ArchiveAsync(int productId, bool archived, CancellationToken cancellationToken = default) =>
        Write((db, _) =>
        {
            Find(db, productId).SetArchived(archived);
            return db.SaveChanges();
        }, cancellationToken);

    private static Product Find(InventoryDb db, int id) =>
        db.Products.Find(id) ?? throw new RuleException(Words.Get("Ürün bulunamadı."));

    public Task<IReadOnlyList<PriceHistoryDto>> GetPriceHistoryAsync(int productId, CancellationToken cancellationToken = default) =>
        Read<IReadOnlyList<PriceHistoryDto>>((db, _) =>
        {
            if (!session.Permissions.CanViewCostAndProfit) throw new UnauthorizedAccessException();
            return (from h in db.ProductPriceHistory.AsNoTracking()
                    join e in db.Employees on h.EmployeeId equals e.Id
                    where h.ProductId == productId
                    orderby h.ChangedAt descending, h.Id descending
                    select new PriceHistoryDto(h.Id, h.ChangedAt, e.FullName, h.OldCost, h.NewCost,
                        h.OldSalePrice, h.NewSalePrice, h.Reason)).ToList();
        }, cancellationToken);
}
