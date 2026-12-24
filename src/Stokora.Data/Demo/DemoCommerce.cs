using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

// Runs once inside the demo owner's sign-in transaction, including for existing v1 demos.
internal sealed partial class DemoCommerce(InventoryDb db, int employeeId, StoreSettings settings, DateTime now)
{
    private const string Marker = "SeedCoffeeShopV1";
    private readonly DateOnly today = DateOnly.FromDateTime(now);
    private readonly Dictionary<int, Product> products = [];
    private readonly HashSet<int> newIds = [];
    private readonly List<StockMovement> movements = [];

    internal static void Seed(InventoryDb db, int employeeId, StoreSettings settings, DemoImages images, DateTime now)
    {
        if (db.AuditLogs.Any(a => a.Action == Marker)) return;
        var shop = new DemoCommerce(db, employeeId, settings, now);
        var (suppliers, customers) = shop.AddParties();
        shop.AddCatalog(suppliers, images);
        shop.AddPurchases(suppliers);
        shop.AddSales(customers);
        shop.AddExpenses();
        db.Add(new AuditLog { EmployeeId = employeeId, Action = Marker, EntityName = "Demo",
            Summary = "Stokora Demo", OccurredAt = now.ToUniversalTime() });
        db.SaveChanges();
    }

    private DateTime At(DateOnly day, int hour, int minute = 0)
    {
        var time = day.ToDateTime(new TimeOnly(hour, minute));
        return time > now ? now : time;
    }

    private (Supplier[], Customer[]) AddParties()
    {
        string[] companies = ["Kavun Kahve", "İpek Çay", "Pera Ambalaj", "Yayla Süt", "Lale Şurup",
            "Mola Ekipman", "Mavi Gıda", "Toprak Seramik"];
        string[] names = ["Derya Akın", "Selim Can", "Elif Tuna", "Ayşe Demir", "Zeynep Çelik",
            "Ömer Şen", "Ece Işık", "Kerem Deniz", "Mert Aslan", "Aylin Kaya", "Can Güneş",
            "Naz Yıldız", "Emre Ergin", "Buse Yılmaz", "Deniz Yalçın"];
        // Never attach synthetic debt to a customer's or supplier's existing account.
        var used = db.Suppliers.Select(s => s.Name).Concat(db.Customers.Select(c => c.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string Unique(string name)
        {
            var result = name;
            for (int n = 1; !used.Add(result); n++) result = $"{name} (Demo {n})";
            return result;
        }
        var suppliers = companies.Select((name, i) => new Supplier { Name = Unique(name), LeadTimeDays = 2 + i % 4 }).ToArray();
        var customers = names.Select(name => new Customer { Name = Unique(name) }).ToArray();
        db.Suppliers.AddRange(suppliers);
        db.Customers.AddRange(customers);
        db.SaveChanges();
        return (suppliers, customers);
    }

    private void AddCatalog(Supplier[] suppliers, DemoImages images)
    {
        var categories = db.Categories.ToDictionary(c => c.NameKey);
        foreach (var name in DemoItem.Items.Select(i => i.Category).Distinct())
        {
            var category = new Category(name);
            if (categories.TryAdd(category.NameKey, category)) db.Categories.Add(category);
        }
        db.SaveChanges();
        var existing = db.Products.ToDictionary(p => p.Sku);
        var codes = existing.Values.SelectMany(p => new[] { p.Sku, p.Barcode }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var legacy = db.StockMovements.Where(m => m.SourceDocumentType == null &&
            (m.Note == "Sentetik demo açılışı" || m.Note == "Demo günlük satışı" ||
             m.Note == "Demo mağaza satışı" || m.Note == "Demo tedarik girişi")).OrderBy(m => m.Id).ToLookup(m => m.ProductId);
        var edited = db.ProductPriceHistory.Select(h => h.ProductId).ToHashSet();
        var added = new List<(Product Product, int Index)>();
        for (int i = 0; i < DemoItem.Items.Length; i++)
        {
            var item = DemoItem.Items[i];
            Product product;
            if (item.Name == null)
            {
                // Identify original stock by SKU, original name and opening row. Respect edits and deletions.
                if (!existing.TryGetValue(item.Sku, out var original) || original.Archived ||
                    original.Name != DemoData.OriginalName(item.Sku) || !legacy[original.Id].Any(m => m.Kind == MovementKind.Opening) ||
                    original.SalePrice != 0 || original.WeightedCost != 0 || edited.Contains(original.Id) ||
                    original.DefaultSupplierId != null) continue;
                product = original;
                movements.AddRange(legacy[product.Id]);
            }
            else
            {
                if (!codes.Add(item.Sku)) continue;
                var category = categories[item.Category.ToUpperInvariant()];
                int limit = item.Cost >= 250 ? 4 : 10;
                product = new Product(new ProductInput(item.Name, item.Sku, category.Id, limit, limit / 2), today.AddDays(-89));
                db.Products.Add(product);
            }
            var barcode = product.Barcode;
            if (barcode == null && codes.Add(DemoItem.Barcode(i))) barcode = DemoItem.Barcode(i);
            var image = product.ImageRelativePath;
            if (image == null && OperatingSystem.IsWindowsVersionAtLeast(6, 1)) image = images.Save(i);
            product.SetCatalogDetails(new SaveProductCommand(null, product.Name, product.Sku, barcode, product.CategoryId,
                suppliers[item.Supplier - 1].Id, item.Price, item.Cost, product.LowLimit, product.SafetyStock, image,
                null, Guid.NewGuid()), true);
            added.Add((product, i));
        }
        db.SaveChanges();
        foreach (var (product, index) in added)
        {
            products.Add(product.Id, product);
            db.Add(new ProductPriceHistory { ProductId = product.Id, EmployeeId = employeeId,
                NewCost = product.WeightedCost, NewSalePrice = product.SalePrice, ChangedAt = At(product.TrackedSince, 7) });
            if (DemoItem.Items[index].Name != null)
            {
                newIds.Add(product.Id);
                AddHistory(product, index);
            }
        }
        foreach (var m in movements)
            db.Entry(m).Property(m => m.UnitCostSnapshot).CurrentValue = products[m.ProductId].WeightedCost;
    }

    private void AddHistory(Product product, int index)
    {
        var rng = new Random(1547 + index);
        var sales = new int[90];
        var target = index switch { 26 => 0, 18 or 31 or 38 => 2, _ => product.LowLimit + rng.Next(3, 30) };
        for (int day = 0; day < sales.Length; day++)
        {
            if (index == 37 && day >= 50) break; // One slow-moving item.
            bool weekend = product.TrackedSince.AddDays(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            if (rng.Next(weekend ? 4 : 7) == 0 || (day == 89 && index is 14 or 23 or 31 or 39 or 45 or 49))
                sales[day] = product.WeightedCost >= 250 ? 1 : rng.Next(1, 4);
        }
        if (target == 0 && sales.Take(14).Sum() == 0) sales[0] = 1;
        // Each shipment covers its fortnight. Even an item sold out today never went negative.
        for (int day = 0; day < sales.Length; day++)
        {
            if (day % 14 == 0)
            {
                int units = sales.Skip(day).Take(14).Sum() + (day == 0 ? target : 0);
                if (units > 0) Add(day, day == 0 ? MovementKind.Opening : MovementKind.Receipt, units);
            }
            if (sales[day] > 0) Add(day, MovementKind.Sale, sales[day]);
        }

        void Add(int day, MovementKind kind, int quantity)
        {
            var move = new StockMovement(new MovementInput(product.Id, kind, quantity, product.TrackedSince.AddDays(day),
                kind == MovementKind.Opening ? "Sentetik demo açılışı" : "", Guid.NewGuid()));
            db.StockMovements.Add(move);
            movements.Add(move);
        }
    }

    private void Link(StockMovement move, string type, int document, int line, string number)
    {
        var values = db.Entry(move).CurrentValues;
        values.SetValues(new { SourceDocumentType = type, SourceDocumentId = document, SourceLineId = line });
        if (move.Note.Length == 0) values[nameof(StockMovement.Note)] = number;
    }
}
