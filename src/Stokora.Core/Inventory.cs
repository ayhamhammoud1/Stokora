using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;

namespace Stokora.Core;

public sealed class RuleException(string message, string? field = null) : Exception(message)
{
    public string? Field { get; } = field;
}

public sealed class Category
{
    private Category() { }
    public Category(string name) => Rename(name);
    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public void Rename(string name)
    {
        Name = InventoryRules.Required(name, 60, "Kategori adı");
        NameKey = Name.Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    }
}

public sealed partial class Product
{
    private Product() { }
    public Product(ProductInput input, DateOnly trackedSince)
    {
        TrackedSince = trackedSince;
        Update(input);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Sku { get; private set; } = "";
    public int CategoryId { get; private set; }
    public int LowLimit { get; private set; }
    public int SafetyStock { get; private set; }
    public bool Archived { get; private set; }
    public DateOnly TrackedSince { get; private set; }

    public void Update(ProductInput input)
    {
        if (input.CategoryId <= 0) throw new RuleException(Words.Get("Bir kategori seçin."), "Kategori");
        if (input.LowLimit is < 0 or > InventoryRules.MaxQuantity)
            throw new RuleException(Words.Get("Alt sınır geçerli aralıkta olmalıdır."), "Alt sınır");
        if (input.SafetyStock is < 0 or > InventoryRules.MaxQuantity)
            throw new RuleException(Words.Get("Güvenlik stoku geçerli aralıkta olmalıdır."), "Güvenlik stoku");
        Name = InventoryRules.Required(input.Name, 100, "Ürün adı");
        Sku = InventoryRules.Sku(input.Sku);
        CategoryId = input.CategoryId;
        LowLimit = input.LowLimit;
        SafetyStock = input.SafetyStock;
    }

    public void SetArchived(bool archived) => Archived = archived;
}

public enum MovementKind { Opening, Receipt, Sale, Return, Increase, Decrease }

public sealed partial class StockMovement
{
    private StockMovement() { }
    public StockMovement(MovementInput input)
    {
        if (!Enum.IsDefined(input.Kind)) throw new RuleException(Words.Get("Bir hareket türü seçin."), "Hareket türü");
        if (input.Quantity is < 1 or > InventoryRules.MaxQuantity)
            throw new RuleException(Words.Get("Adet 1 ile 1.000.000 arasında olmalıdır."), "Adet");
        var note = input.Note.Trim();
        if (note.Length > 240) throw new RuleException(Words.Get("Not en çok 240 karakter olabilir."), "İşlem notu");
        if (input.Kind is MovementKind.Increase or MovementKind.Decrease && note.Length == 0)
            throw new RuleException(Words.Get("Sayım düzeltmesi için bir neden yazın."), "İşlem notu");
        if (input.RequestId == Guid.Empty) throw new RuleException(Words.Get("İşlem kimliği geçersiz."));
        ProductId = input.ProductId;
        Kind = input.Kind;
        Quantity = input.Quantity;
        Day = input.Day;
        Note = note;
        RequestId = input.RequestId;
        Delta = Kind is MovementKind.Sale or MovementKind.Decrease ? -Quantity : Quantity;
    }

    public long Id { get; private set; }
    public int ProductId { get; private set; }
    public MovementKind Kind { get; private set; }
    public int Quantity { get; private set; }
    public int Delta { get; private set; }
    public DateOnly Day { get; private set; }
    public string Note { get; private set; } = "";
    public Guid RequestId { get; private set; }
}

public sealed record ProductInput(string Name, string Sku, int CategoryId, int LowLimit, int SafetyStock, int Opening = 0);
public sealed record MovementInput(int ProductId, MovementKind Kind, int Quantity, DateOnly Day, string Note, Guid RequestId);
public sealed record CategoryView(int Id, string Name, int ProductCount)
{
    public override string ToString() => Name;
}
public sealed record ProductView(int Id, string Name, string Sku, int CategoryId, string Category, int LowLimit,
    int SafetyStock, bool Archived, long Balance, DateOnly TrackedSince)
{
    public bool IsLow => Balance <= LowLimit;
    public override string ToString() => Name + " · " + Sku;
}
public sealed record MovementView(long Id, int ProductId, string Product, string Sku, MovementKind Kind,
    int Quantity, int Delta, DateOnly Day, string Note);
public sealed record DailyDemand(DateOnly Day, float? Units);
public sealed record DailyFlow(DateOnly Day, long Inbound, long Outbound);

public static partial class InventoryRules
{
    public const int MaxQuantity = 1_000_000;

    public static string Required(string value, int maxLength, string field)
    {
        var result = value.Trim();
        if (result.Length == 0 || result.Length > maxLength)
            throw new RuleException(Words.Format("{0} 1–{1} karakter olmalıdır.", Words.Get(field), maxLength), field);
        return result;
    }

    public static string Sku(string value)
    {
        var normalized = new string(value.Normalize(NormalizationForm.FormKC)
            .Where(character => !char.IsWhiteSpace(character)).ToArray()).ToUpperInvariant();
        if (!SkuPattern().IsMatch(normalized))
            throw new RuleException(Words.Get("SKU 1–32 karakter olmalı. A–Z, 0–9, nokta, tire veya alt çizgi kullanın."), "SKU");
        return normalized;
    }

    public static string MovementLabel(MovementKind kind) => kind switch
    {
        MovementKind.Opening => Words.Get("Açılış"), MovementKind.Receipt => Words.Get("Mal kabul"),
        MovementKind.Sale => Words.Get("Satış"), MovementKind.Return => Words.Get("İade"),
        MovementKind.Increase => Words.Get("Sayım artışı"), MovementKind.Decrease => Words.Get("Sayım azalışı"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static IReadOnlyList<DailyDemand> DemandHistory(DateOnly started, DateOnly through,
        IEnumerable<StockMovement> events) => DemandHistory(started, through, events, 0);

    public static IReadOnlyList<DailyDemand> DemandHistory(DateOnly started, DateOnly through,
        IEnumerable<StockMovement> events, long openingBalance)
    {
        var relevant = events.Where(item => item.Day <= through).OrderBy(item => item.Day).ThenBy(item => item.Id);
        var first = started > through.AddDays(-364) ? started : through.AddDays(-364);
        var byDay = relevant.ToLookup(item => item.Day);
        long balance = openingBalance + relevant.Where(item => item.Day < first).Sum(item => (long)item.Delta);
        var history = new List<DailyDemand>();
        for (var day = first; day <= through; day = day.AddDays(1))
        {
            // A shortage anywhere in the day can censor observed demand. The opening movement
            // establishes coverage at the start of the first tracked day.
            var moves = byDay[day];
            var covered = balance > 0 || (day == started && moves.FirstOrDefault()?.Kind == MovementKind.Opening);
            long sold = 0;
            foreach (var item in moves)
            {
                balance += item.Delta;
                covered &= balance > 0;
                if (item.Kind == MovementKind.Sale) sold += item.Quantity;
            }
            history.Add(new DailyDemand(day, covered ? sold : null));
        }
        return history;
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9._-]{0,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex SkuPattern();
}
