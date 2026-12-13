using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using Stokora.Core;

namespace Stokora.Data;

public sealed record CatalogCsvRow(long Line, string Category, ProductInput? Product, string? Error);
public sealed record CatalogImportRow(long Line, string Category, ProductInput? Product, string? Error);

public static class CatalogCsv
{
    public const string Header = "Ürün adı;SKU;Kategori;Alt sınır;Güvenlik stoku;Açılış stoku";

    public static IReadOnlyList<CatalogCsvRow> Read(string path)
    {
        if (new FileInfo(path).Length > 2_000_000) throw new RuleException(Words.Get("CSV dosyası 2 MB sınırını aşıyor."));
        using var reader = new TextFieldParser(path, new UTF8Encoding(false, true), detectEncoding: true);
        reader.SetDelimiters(";");
        reader.HasFieldsEnclosedInQuotes = true;
        var rows = new List<CatalogCsvRow>();
        string[]? header;
        try { header = reader.ReadFields(); }
        catch (MalformedLineException) { throw new RuleException(Words.Get("CSV başlığı okunamadı. Stokora şablonunu kullanın.")); }
        if (header is null || !new[] { "tr", "en", "ar" }.Any(language =>
            header.SequenceEqual(Words.InLanguage(Header, CultureInfo.GetCultureInfo(language)).Split(';'), StringComparer.OrdinalIgnoreCase)))
            throw new RuleException(Words.Get("CSV sütunları şablonla eşleşmiyor. UTF-8 ve noktalı virgül ayırıcısını kullanın."));

        while (!reader.EndOfData)
        {
            if (rows.Count >= 5000) throw new RuleException(Words.Get("Bir dosyada en çok 5.000 ürün aktarılabilir."));
            var line = reader.LineNumber;
            try
            {
                var fields = reader.ReadFields() ?? [];
                if (fields.Length != 6) throw new RuleException(Words.Get("Altı sütun bekleniyor."));
                var category = InventoryRules.Required(fields[2], 60, "Kategori adı");
                var product = new ProductInput(InventoryRules.Required(fields[0], 100, "Ürün adı"),
                    InventoryRules.Sku(fields[1]), 0, Number(fields[3]), Number(fields[4]), Number(fields[5]));
                rows.Add(new CatalogCsvRow(line, category, product, null));
            }
            catch (RuleException exception) { rows.Add(new CatalogCsvRow(line, "", null, exception.Message)); }
            catch (MalformedLineException) { rows.Add(new CatalogCsvRow(line, "", null, Words.Get("CSV alanları okunamadı."))); }
        }
        if (rows.Count == 0) throw new RuleException(Words.Get("CSV dosyasında aktarılacak ürün yok."));
        return rows;
    }

    private static int Number(string text)
    {
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
            value is < 0 or > InventoryRules.MaxQuantity)
            throw new RuleException(Words.Get("Stok ve eşik alanlarında 0–1.000.000 arası tam sayı kullanın."));
        return value;
    }
}
