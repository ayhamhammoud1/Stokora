using Microsoft.EntityFrameworkCore;
using Stokora.Core;

namespace Stokora.Data;

internal static class DemoData
{
    private sealed record StockSample(string Name, string Sku, int Category, int Limit, int Safety, int Balance);

    private static readonly StockSample[] Catalog =
    [
        new("House Blend 1 kg", "KHV-001", 0, 24, 12, 18),
        new("Ethiopia Filtre 250 g", "KHV-002", 0, 15, 8, 57),
        new("V60 Filtre Kâğıdı", "SRF-104", 2, 20, 10, 8),
        new("Yulaf Sütü 1 L", "SRF-218", 2, 12, 6, 0),
        new("Vanilya Şurubu", "SRP-204", 3, 10, 4, 7),
        new("Termal Kupa 350 ml", "EKP-117", 1, 8, 3, 18),
        new("Karton Bardak 8 oz", "SRF-108", 2, 40, 15, 164),
        new("Karton Bardak 12 oz", "SRF-112", 2, 35, 15, 128),
        new("Digital Kahve Tartısı", "EKP-042", 1, 6, 2, 16),
        new("Çelik Süt Potu 600 ml", "EKP-061", 1, 6, 2, 24),
        new("Karamel Sos", "SRP-211", 3, 10, 4, 37),
        new("Matcha Tozu 100 g", "KHV-017", 0, 8, 3, 21),
        new("Earl Grey 250 g", "KHV-023", 0, 9, 3, 34),
        new("Ahşap Karıştırıcı", "SRF-032", 2, 40, 20, 130)
    ];

    internal static string OriginalName(string sku) => Catalog.Single(row => row.Sku == sku).Name;

    public static void Seed(InventoryDb db, DateOnly today)
    {
        // The marker is in the same transaction as the data and survives user edits/deletions.
        if (db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM DemoSeed WHERE Id = 1").Single() != 0) return;
        if (db.Products.Any() || db.Categories.Any())
            throw new RuleException(Words.Get("Demo verileri yalnızca boş bir demo veritabanına eklenebilir."));

        var categories = new[] { "Kahve & Çay", "Bar Ekipmanı", "Sarf Malzeme", "Şurup & Sos" }
            .Select(name => new Category(name)).ToArray();
        db.AddRange(categories);
        db.SaveChanges();
        var ids = new List<Product>();
        for (var index = 0; index < Catalog.Length; index++)
        {
            var row = Catalog[index];
            var start = today.AddDays(index < 2 ? -120 : index == 5 ? -8 : -28);
            var product = new Product(new ProductInput(row.Name, row.Sku, categories[row.Category].Id, row.Limit, row.Safety), start);
            ids.Add(product);
            db.Add(product);
        }
        db.SaveChanges();

        var random = new Random(841);
        for (var index = 0; index < ids.Count; index++)
        {
            var product = ids[index];
            var quantity = Catalog[index].Balance;
            var days = today.DayNumber - product.TrackedSince.DayNumber;
            var sales = new int[days];
            for (var offset = 0; offset < days; offset++)
            {
                var day = today.AddDays(offset - days);
                var weekday = (int)day.DayOfWeek;
                sales[offset] = index < 2
                    ? (index == 0 ? 4 : 2) + (weekday is 5 or 6 ? 5 : weekday == 1 ? -1 : 0)
                        + offset / 46 + random.Next(0, 3)
                    : (offset + index * 3) % 5 == 0 ? random.Next(1, 7) : 0;
            }

            var todaySales = index switch { 0 => 5, 1 => 3, 3 => 8, 10 => 2, _ => 0 };
            var delivery = index switch { 6 => 48, 7 => 32, 13 => 25, _ => 0 };
            var replenishment = new Dictionary<int, int>();
            for (var offset = index % 5 + 7; offset < days; offset += 5)
                replenishment[offset] = random.Next(4, 17);

            var opening = quantity + sales.Sum() + todaySales - delivery - replenishment.Values.Sum();
            if (opening < 1)
            {
                replenishment.Clear();
                opening = quantity + sales.Sum() + todaySales - delivery;
            }
            Add(product, product.TrackedSince, MovementKind.Opening, opening, "Sentetik demo açılışı");
            for (var offset = 0; offset < days; offset++)
            {
                var day = product.TrackedSince.AddDays(offset);
                if (replenishment.TryGetValue(offset, out var received))
                    Add(product, day, MovementKind.Receipt, received, "Demo tedarik girişi");
                if (sales[offset] > 0) Add(product, day, MovementKind.Sale, sales[offset], "Demo günlük satışı");
            }
            if (delivery > 0) Add(product, today, MovementKind.Receipt, delivery, "Demo tedarik girişi");
            if (todaySales > 0) Add(product, today, MovementKind.Sale, todaySales, "Demo mağaza satışı");
        }
        db.SaveChanges();
        db.Database.ExecuteSqlRaw("INSERT INTO DemoSeed (Id) VALUES (1)");

        void Add(Product product, DateOnly day, MovementKind kind, int units, string note) =>
            db.Add(new StockMovement(new MovementInput(product.Id, kind, units, day, note, Guid.NewGuid())));
    }
}
