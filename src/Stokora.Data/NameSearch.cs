using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Stokora.Data;

public sealed partial class InventoryDb
{
    private const string SearchFunction = "stokora_contains";
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    // SQLite upper() only handles ASCII. Apply the same comparison before counting
    // and paging, keeping SKU and barcode matching separate from display names.
    [DbFunction(SearchFunction, IsBuiltIn = true)]
    internal static bool NameContains(string? name, string term) =>
        name != null && (name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            Turkish.IndexOf(name, term, CompareOptions.IgnoreCase) >= 0);

    internal void RegisterNameSearch() =>
        ((SqliteConnection)Database.GetDbConnection()).CreateFunction<string?, string, bool>(
            SearchFunction, NameContains, isDeterministic: true);
}
