using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

public sealed class InventoryStore(string path, Func<DateOnly>? clock = null)
{
    private readonly DbContextOptions<InventoryDb> _options = InventoryDb.Options(Path.GetFullPath(path));
    public string DatabasePath { get; } = Path.GetFullPath(path);
    public DateOnly Today => clock?.Invoke() ?? DateOnly.FromDateTime(DateTime.Today);

    internal Func<PermissionSet>? SessionAccess { get; init; }

    public bool Allows(MovementKind kind)
    {
        var access = SessionAccess?.Invoke();
        return kind switch
        {
            MovementKind.Sale => access?.CanSellPos ?? true,
            MovementKind.Return => access?.CanProcessReturns ?? true,
            MovementKind.Receipt or MovementKind.Increase or MovementKind.Decrease => access?.CanManageInventory ?? true,
            _ => false
        };
    }

    private void RequireCatalog()
    {
        if (SessionAccess?.Invoke().CanManageCatalogAndPrices == false) throw new UnauthorizedAccessException();
    }

    public void Initialize(bool demo = false)
    {
        if (SessionAccess is not null) throw new UnauthorizedAccessException();
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        using var db = Open();
        var applied = db.Database.GetAppliedMigrations().ToList();
        if (applied.Count > 0 && db.Database.GetPendingMigrations().Any())
            Backup(DatabasePath + $".pre-upgrade-{Guid.NewGuid():N}.bak");
        db.Database.Migrate();
        if (demo) Write(context => { DemoData.Seed(context, Today); return true; });
    }

    public IReadOnlyList<CategoryView> Categories()
    {
        using var db = Open();
        return db.Categories.AsNoTracking().OrderBy(category => category.Name)
            .Select(category => new CategoryView(category.Id, category.Name,
                db.Products.Count(product => product.CategoryId == category.Id))).ToList();
    }

    public IReadOnlyList<ProductView> Products()
    {
        using var db = Open();
        return (from product in db.Products.AsNoTracking()
                join category in db.Categories on product.CategoryId equals category.Id
                orderby product.Name
                select new ProductView(product.Id, product.Name, product.Sku, category.Id, category.Name,
                    product.LowLimit, product.SafetyStock, product.Archived,
                    db.StockMovements.Where(item => item.ProductId == product.Id).Sum(item => (long)item.Delta),
                    product.TrackedSince)).ToList();
    }

    public IReadOnlyList<MovementView> Movements(int? product = null, DateOnly? from = null, DateOnly? through = null,
        int? limit = null)
    {
        using var db = Open();
        var events = db.StockMovements.AsNoTracking().AsQueryable();
        if (product.HasValue) events = events.Where(item => item.ProductId == product.Value);
        if (from.HasValue) events = events.Where(item => item.Day >= from.Value);
        if (through.HasValue) events = events.Where(item => item.Day <= through.Value);
        var query = from item in events
                    join info in db.Products on item.ProductId equals info.Id
                    orderby item.Day descending, item.Id descending
                    select new MovementView(item.Id, item.ProductId, info.Name, info.Sku, item.Kind, item.Quantity,
                        item.Delta, item.Day, item.Note);
        return limit.HasValue ? query.Take(limit.Value).ToList() : query.ToList();
    }

    public IReadOnlyList<DailyFlow> Activity(int days)
    {
        using var db = Open();
        var today = Today;
        var first = today.AddDays(1 - days);
        var data = db.StockMovements.Where(item => item.Day >= first && item.Day <= today)
            .GroupBy(item => item.Day).Select(items => new DailyFlow(items.Key,
                items.Sum(item => item.Delta > 0 ? (long)item.Delta : 0),
                items.Sum(item => item.Delta < 0 ? -(long)item.Delta : 0))).ToDictionary(item => item.Day);
        return Enumerable.Range(0, days).Select(index => first.AddDays(index))
            .Select(day => data.GetValueOrDefault(day) ?? new DailyFlow(day, 0, 0)).ToArray();
    }

    public IReadOnlyList<DailyDemand> History(int id, DateOnly through)
    {
        using var db = Open();
        var product = FindProduct(db, id);
        var moves = db.StockMovements.AsNoTracking().Where(item => item.ProductId == id && item.Day <= through).ToList();
        return InventoryRules.DemandHistory(product.TrackedSince, through, moves);
    }

    public int SaveCategory(int? id, string name) => Write(db =>
    {
        RequireCatalog();
        return SaveCategory(db, id, name);
    });

    internal static int SaveCategory(InventoryDb db, int? id, string name)
    {
        var category = id.HasValue
            ? db.Categories.Find(id.Value) ?? throw new RuleException(Words.Get("Kategori bulunamadı."))
            : new Category(name);
        if (id.HasValue) category.Rename(name);
        if (db.Categories.Any(item => item.Id != id && item.NameKey == category.NameKey))
            throw new RuleException(Words.Get("Bu kategori adı zaten kullanılıyor."), "Kategori adı");
        if (!id.HasValue) db.Add(category);
        db.SaveChanges();
        return category.Id;
    }

    public void DeleteCategory(int id) => Write(db =>
    {
        RequireCatalog();
        DeleteCategory(db, id);
        return true;
    });

    internal static void DeleteCategory(InventoryDb db, int id)
    {
        if (db.Products.Any(item => item.CategoryId == id))
            throw new RuleException(Words.Get("Kategoriye bağlı ürünler var. Önce bu ürünlerin kategorisini değiştirin."));
        db.Remove(db.Categories.Find(id) ?? throw new RuleException(Words.Get("Kategori bulunamadı.")));
        db.SaveChanges();
    }

    public int SaveProduct(int? id, ProductInput input) => Write(db =>
    {
        RequireCatalog();
        var today = Today;
        var product = id.HasValue ? FindProduct(db, id.Value) : new Product(input, today);
        if (id.HasValue) product.Update(input);
        if (!db.Categories.Any(category => category.Id == product.CategoryId))
            throw new RuleException(Words.Get("Seçilen kategori bulunamadı."), "Kategori");
        if (db.Products.Any(item => item.Id != id && (item.Sku == product.Sku || item.Barcode == product.Sku)))
            throw new RuleException(Words.Get("Bu SKU başka bir üründe kullanılıyor."), "SKU");
        if (input.Opening is < 0 or > InventoryRules.MaxQuantity || id.HasValue && input.Opening != 0)
            throw new RuleException(Words.Get("Açılış stoku geçersiz."), "Açılış stoku");

        if (!id.HasValue) db.Add(product);
        db.SaveChanges();
        if (input.Opening > 0)
        {
            db.Add(new StockMovement(new MovementInput(product.Id, MovementKind.Opening, input.Opening,
                today, "Ürün açılış stoku", Guid.NewGuid())));
            db.SaveChanges();
        }
        return product.Id;
    });

    private static bool HasHistory(InventoryDb db, int id) =>
        db.StockMovements.Any(item => item.ProductId == id) || db.ProductPriceHistory.Any(item => item.ProductId == id);

    public bool HasMovements(int id)
    {
        using var db = Open();
        return HasHistory(db, id);
    }

    public bool RemoveOrArchive(int id) => Write(db =>
    {
        RequireCatalog();
        var product = FindProduct(db, id);
        var archived = HasHistory(db, id);
        if (archived) product.SetArchived(true);
        else db.Remove(product);
        db.SaveChanges();
        return archived;
    });

    public void Reactivate(int id) => Write(db =>
    {
        RequireCatalog();
        FindProduct(db, id).SetArchived(false);
        db.SaveChanges();
        return true;
    });

    public long Record(MovementInput input) => Write(db =>
    {
        if (SessionAccess is not null && !Allows(input.Kind)) throw new UnauthorizedAccessException();
        return Record(db, input, Today);
    });

    internal static long Record(InventoryDb db, MovementInput input, DateOnly today)
    {
        var movement = new StockMovement(input);
        var existing = db.StockMovements.SingleOrDefault(item => item.RequestId == input.RequestId);
        if (existing is not null)
        {
            if (existing.ProductId != movement.ProductId || existing.Kind != movement.Kind ||
                existing.Quantity != movement.Quantity || existing.Day != movement.Day || existing.Note != movement.Note)
                throw new RuleException(Words.Get("İşlem kimliği farklı bir hareket için kullanılmış."));
            return existing.Id;
        }

        var product = FindProduct(db, input.ProductId);
        if (product.Archived) throw new RuleException(Words.Get("Arşivdeki ürüne hareket eklenemez."));
        if (input.Kind == MovementKind.Opening) throw new RuleException(Words.Get("Açılış stoku ürün oluştururken girilir."));
        if (input.Day < product.TrackedSince || input.Day > today)
            throw new RuleException(Words.Format("Tarih {0:dd.MM.yyyy} ile bugün arasında olmalıdır.", product.TrackedSince), "Tarih");

        if (movement.Delta < 0)
        {
            var events = db.StockMovements.Where(item => item.ProductId == product.Id);
            var balance = events.Where(item => item.Day <= input.Day).Sum(item => (long)item.Delta);
            if (balance + movement.Delta < 0)
                throw new RuleException(Words.Format("Yetersiz stok. Seçilen tarihte {0:N0} adet kullanılabilir.", balance), "Adet");

            var later = events.Where(item => item.Day > input.Day)
                .OrderBy(item => item.Day).ThenBy(item => item.Id).Select(item => item.Delta);
            balance += movement.Delta;
            foreach (var delta in later)
            {
                balance += delta;
                if (balance < 0)
                    throw new RuleException(Words.Get("Bu geçmiş tarihli hareket sonraki stok bakiyesini negatife düşürür."), "Tarih");
            }
        }

        db.Add(movement);
        db.SaveChanges();
        return movement.Id;
    }

    public IReadOnlyList<CatalogImportRow> PreviewImport(IReadOnlyList<CatalogCsvRow> source)
    {
        using var db = Open();
        return ValidateImport(db, source);
    }

    public void Import(IReadOnlyList<CatalogCsvRow> source) => Write(db =>
    {
        RequireCatalog();
        var input = ValidateImport(db, source);
        var invalid = input.FirstOrDefault(item => item.Error is not null);
        if (invalid is not null) throw new RuleException(Words.Format("Satır {0}: {1}", invalid.Line, invalid.Error));
        var categories = db.Categories.ToDictionary(item => item.NameKey, StringComparer.Ordinal);
        var entries = input.Select(item => (Category: new Category(item.Category), Input: item.Product!)).ToArray();
        foreach (var entry in entries)
        {
            if (categories.TryAdd(entry.Category.NameKey, entry.Category)) db.Add(entry.Category);
        }
        db.SaveChanges();

        var today = Today;
        var products = entries.Select(entry =>
        {
            var draft = entry.Input with { CategoryId = categories[entry.Category.NameKey].Id };
            return (Product: new Product(draft, today), draft.Opening);
        }).ToArray();
        db.AddRange(products.Select(entry => entry.Product));
        db.SaveChanges();
        db.AddRange(products.Where(entry => entry.Opening > 0).Select(entry => new StockMovement(
            new MovementInput(entry.Product.Id, MovementKind.Opening, entry.Opening, today, "CSV açılış stoku", Guid.NewGuid()))));
        db.SaveChanges();
        return true;
    });

    private static IReadOnlyList<CatalogImportRow> ValidateImport(InventoryDb db, IReadOnlyList<CatalogCsvRow> source)
    {
        if (source.Count is < 1 or > 5000) throw new RuleException(Words.Get("Bir aktarımda 1–5.000 ürün olmalıdır."));
        var taken = db.Products.Select(product => product.Sku)
            .Union(db.Products.Where(p => p.Barcode != null).Select(p => p.Barcode!)).ToHashSet(StringComparer.Ordinal);
        var repeated = new HashSet<string>(StringComparer.Ordinal);
        var validated = new List<CatalogImportRow>(source.Count);
        foreach (var item in source)
        {
            if (item.Error is not null || item.Product is null)
            {
                validated.Add(new CatalogImportRow(item.Line, item.Category, item.Product, item.Error ?? Words.Get("Ürün verisi eksik.")));
                continue;
            }

            var draft = item.Product;
            string? error;
            try
            {
                _ = new Category(item.Category);
                draft = draft with { Sku = InventoryRules.Sku(draft.Sku) };
                _ = new Product(draft with { CategoryId = 1 }, DateOnly.MinValue);
                if (draft.Opening is < 0 or > InventoryRules.MaxQuantity)
                    throw new RuleException(Words.Get("Açılış stoku geçersiz."));
                error = taken.Contains(draft.Sku) ? Words.Get("SKU mevcut katalogda kayıtlı.")
                    : !repeated.Add(draft.Sku) ? Words.Get("SKU dosyada birden fazla geçiyor.") : null;
            }
            catch (RuleException exception) { error = exception.Message; }
            validated.Add(new CatalogImportRow(item.Line, item.Category, draft, error));
        }
        return validated;
    }

    public void Backup(string destination)
    {
        if (SessionAccess?.Invoke().CanBackupAndRestore == false) throw new UnauthorizedAccessException();
        var full = Path.GetFullPath(destination);
        if (string.Equals(DatabasePath, full, StringComparison.OrdinalIgnoreCase))
            throw new RuleException(Words.Get("Yedek için farklı bir dosya seçin."));
        if (File.Exists(full)) throw new RuleException(Words.Get("Bu dosya zaten var. Yeni bir yedek dosyası adı seçin."));
        var temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var db = Open())
            using (var target = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = temp, Pooling = false
            }.ConnectionString))
            {
                db.Database.OpenConnection();
                target.Open();
                ((SqliteConnection)db.Database.GetDbConnection()).BackupDatabase(target);
                using var command = target.CreateCommand();
                command.CommandText = "PRAGMA quick_check";
                if (!Equals(command.ExecuteScalar(), "ok"))
                    throw new IOException("Yedek veritabanı bütünlük kontrolünü geçemedi.");
            }
            File.Move(temp, full);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    internal InventoryDb Open()
    {
        SessionAccess?.Invoke();
        var db = new InventoryDb(_options);
        db.RegisterNameSearch();
        return db;
    }
    private static Product FindProduct(InventoryDb db, int id) =>
        db.Products.Find(id) ?? throw new RuleException(Words.Get("Ürün bulunamadı."));

    internal T Write<T>(Func<InventoryDb, T> operation)
    {
        using var db = Open();
        db.Database.OpenConnection();
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        db.Database.UseTransaction(transaction);
        var result = operation(db);
        transaction.Commit();
        return result;
    }
}
