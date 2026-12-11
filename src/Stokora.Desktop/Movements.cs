using System.Text;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Movements()
    {
        var root = PageLayout(77, -100);
        root.Controls.Add(Heading("Stok Hareketleri", "Mal kabul, satış, iade ve sayım kayıtlarını inceleyin.",
            180, Button("Hareket ekle", 145, "plus", () => NewMovement(_movementProduct), "primary")), 0, 0);
        var card = new Card();
        var rows = Theme.Layout(1, 4);
        Theme.Rows(rows, 34, 48, 32, -100);
        var all = new ProductView(0, "Tüm ürünler", "", 0, "", 0, 0, false, 0, _store.Today);
        var product = EditDialog.Select(new[] { all }.Concat(_products));
        product.Format += (_, args) =>
        {
            if (args.ListItem is ProductView item) args.Value = item.Id == 0 ? item.Name : $"{item.Name} · {item.Sku}";
        };
        product.FormattingEnabled = true;
        product.Dock = DockStyle.Top;
        product.AccessibleName = "Hareket ürün filtresi";
        if (_movementProduct.HasValue) product.SelectedItem = _products.FirstOrDefault(item => item.Id == _movementProduct);

        var from = EditDialog.DayPicker(_store.Today.AddDays(-30));
        from.Dock = DockStyle.Top;
        from.ShowCheckBox = true;
        from.Checked = false;
        from.AccessibleName = "Başlangıç tarihi";
        var through = EditDialog.DayPicker(_store.Today);
        through.Dock = DockStyle.Top;
        through.ShowCheckBox = true;
        through.Checked = false;
        through.AccessibleName = "Bitiş tarihi";
        var movementTypes = new[] { "Tüm hareketler" }.Concat(Enum.GetValues<MovementKind>()
            .Select(InventoryRules.MovementLabel)).ToArray();
        var type = EditDialog.Select(movementTypes);
        type.Dock = DockStyle.Top;
        type.AccessibleName = "Hareket türü filtresi";
        IReadOnlyList<MovementView> visible = [];
        var export = Button("CSV aktar", 106, "file", () => Run(() => Export(visible)));
        rows.Controls.Add(SectionTitle("Hareket kayıtları", export), 0, 0);
        var filters = Theme.Layout(4, 2);
        Theme.Columns(filters, -100, 142, 142, 150);
        Theme.Rows(filters, 17, -100);
        Add(0, "Ürün", product);
        Add(1, "Başlangıç", from);
        Add(2, "Bitiş", through);
        Add(3, "Hareket türü", type);
        rows.Controls.Add(filters, 0, 1);
        var summary = Theme.Label("", 9, true, Theme.Muted);
        summary.Dock = DockStyle.Fill;
        summary.TextAlign = ContentAlignment.MiddleLeft;
        rows.Controls.Add(summary, 0, 2);
        var grid = MovementGrid();
        var table = WithEmpty(grid, 0, "Seçilen filtrelerde stok hareketi bulunamadı.");
        rows.Controls.Add(table, 0, 3);

        product.SelectedIndexChanged += (_, _) => Run(Filter);
        from.ValueChanged += (_, _) => Run(Filter);
        through.ValueChanged += (_, _) => Run(Filter);
        type.SelectedIndexChanged += (_, _) => Run(Filter);
        Filter();
        card.Controls.Add(rows);
        root.Controls.Add(card, 0, 1);
        return root;

        void Add(int column, string label, Control control)
        {
            filters.Controls.Add(Theme.Label(label, 8.5f, true, Theme.Muted), column, 0);
            control.Margin = new Padding(0, 1, 8, 0);
            filters.Controls.Add(control, column, 1);
        }

        void Filter()
        {
            var selected = (product.SelectedItem as ProductView)?.Id;
            _movementProduct = selected > 0 ? selected : null;
            DateOnly? first = from.Checked ? DateOnly.FromDateTime(from.Value) : null;
            DateOnly? last = through.Checked ? DateOnly.FromDateTime(through.Value) : null;
            if (first.HasValue && last.HasValue && first.Value > last.Value)
            {
                visible = [];
                summary.Text = "Başlangıç tarihi bitiş tarihinden sonra olamaz.";
                summary.ForeColor = Theme.Red;
            }
            else
            {
                var events = _store.Movements(_movementProduct, first, last);
                visible = type.SelectedIndex > 0 ? events.Where(item => (int)item.Kind == type.SelectedIndex - 1).ToArray() : events;
                var selectedProduct = _products.FirstOrDefault(item => item.Id == _movementProduct);
                summary.Text = $"{visible.Count:N0} kayıt" + (selectedProduct is null ? "" : $"   •   Mevcut stok  {Qty(selectedProduct.Balance)} adet");
                summary.ForeColor = Theme.Muted;
            }
            FillMovements(grid, visible);
            UpdateEmpty(table, grid);
            export.Enabled = visible.Count > 0;
        }
    }

    private void Export(IReadOnlyList<MovementView> items)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "CSV dosyası (*.csv)|*.csv", AddExtension = true,
            FileName = $"stok-hareketleri-{_store.Today:yyyy-MM-dd}.csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine("Tarih;Ürün;SKU;Hareket türü;Adet;İşlem notu");
        foreach (var item in items)
            writer.WriteLine(string.Join(';', item.Day.ToString("yyyy-MM-dd"), Cell(item.Product), Cell(item.Sku),
                Cell(InventoryRules.MovementLabel(item.Kind)), item.Delta.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Cell(item.Note)));
        status.Text = $"{items.Count:N0} hareket CSV dosyasına aktarıldı.";

        static string Cell(string value)
        {
            // Prevent spreadsheet software from interpreting exported user text as a formula.
            var trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
