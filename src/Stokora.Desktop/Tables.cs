using Stokora.Core;
using Stokora.Desktop.Adapters;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private static StoreGrid Table(bool compact = false) => new(compact);

    private static void Column(StoreGrid table, string name, string label, int weight, int minimum = 44, bool number = false)
    {
        var (type, format) = name switch
        {
            "day" => (typeof(DateTime), "dd.MM.yyyy"),
            "quantity" => (typeof(long), "+#,##0;-#,##0;0"),
            "units" => (typeof(double), "N1"),
            _ when number => (typeof(long), "N0"),
            _ => (typeof(string), null)
        };
        table.AddColumn(name, label, weight, minimum, type, format);
    }

    private static Panel WithEmpty(StoreGrid grid, int count, string emptyText)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Surface };
        var empty = Theme.Label(emptyText, 11, color: Theme.Muted);
        empty.Dock = DockStyle.Fill;
        empty.AutoSize = false;
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.Visible = count == 0;
        grid.Visible = count != 0;
        panel.Controls.Add(empty);
        panel.Controls.Add(grid);
        return panel;
    }

    private static void UpdateEmpty(Panel panel, StoreGrid grid)
    {
        grid.Visible = grid.RowCount > 0;
        panel.Controls.OfType<Label>().Single().Visible = grid.RowCount == 0;
    }

    private static StoreGrid MovementGrid(bool compact = false)
    {
        var grid = Table(compact);
        grid.AccessibleName = Words.Get("Stok hareketleri tablosu");
        Column(grid, "day", Words.Get("TARİH"), 16, 92);
        Column(grid, "product", Words.Get("Header.ÜRÜN"), 30, 145);
        if (!compact) Column(grid, "sku", Words.Get("SKU"), 12, 80);
        Column(grid, "type", Words.Get("Header.HAREKET TÜRÜ"), 19, 99);
        Column(grid, "quantity", Words.Get("Header.ADET"), 10, 57, number: true);
        Column(grid, "note", Words.Get("Header.İŞLEM NOTU"), 26, 98);
        grid.Tint("type", value => value switch
        {
            var kind when kind == Words.Get("Satış") || kind == Words.Get("Sayım azalışı") => (Theme.Amber, Theme.AmberTint),
            var kind when kind == Words.Get("Açılış") || kind == Words.Get("Sayım artışı") => (Theme.Primary, Theme.VioletTint),
            _ => (Theme.Teal, Theme.TealTint)
        });
        return grid;
    }

    private void FillMovements(StoreGrid grid, IReadOnlyList<MovementView> items)
    {
        grid.LoadRows(items, item => grid.HasColumn("sku")
            ? [item.Day.ToDateTime(TimeOnly.MinValue), SampleName(item.Product), item.Sku, InventoryRules.MovementLabel(item.Kind), (long)item.Delta, DisplayNote(item)]
            : [item.Day.ToDateTime(TimeOnly.MinValue), SampleName(item.Product), InventoryRules.MovementLabel(item.Kind), (long)item.Delta, DisplayNote(item)]);
    }
}
