using System.Text;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Movements()
    {
        var canRecordMoves = Permissions.CanManageInventory || Permissions.CanSellPos || Permissions.CanProcessReturns;
        var canExport = Permissions.CanExportReports;
        var root = PageLayout(87, -100);
        root.Controls.Add(canRecordMoves
            ? Heading(Words.Get("Stok Hareketleri"), Words.Get("Mal kabul, satış, iade ve sayım kayıtlarını inceleyin."),
                180, Button(Words.Get("Hareket ekle"), 145, "plus", () => NewMovement(_movementProduct), "primary"))
            : Heading(Words.Get("Stok Hareketleri"), Words.Get("Mal kabul, satış, iade ve sayım kayıtlarını inceleyin.")), 0, 0);
        var card = new Card();
        var rows = Theme.Layout(1, 4);
        Theme.Rows(rows, 38, 60, 45, -100);
        var all = new ProductView(0, Words.Get("Tüm ürünler"), "", 0, "", 0, 0, false, 0, _store.Today);
        var product = EditDialog.Choices(new[] { all }.Concat(_products));
        product.CustomDisplayText += (_, args) =>
        {
            if (args.Value is ProductView item) args.DisplayText = item.Id == 0 ? item.Name : item.ToString();
        };
        product.Dock = DockStyle.Top;
        product.AccessibleName = Words.Get("Hareket ürün filtresi");
        if (_movementProduct.HasValue) product.SelectedItem = _products.FirstOrDefault(item => item.Id == _movementProduct);

        static DevExpress.XtraEditors.DateEdit DateFilter(string caption)
        {
            var picker = new DevExpress.XtraEditors.DateEdit { AccessibleName = caption, Dock = DockStyle.Top };
            picker.Properties.AutoHeight = false;
            picker.Height = 34;
            picker.Properties.NullText = "—";
            picker.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
            picker.Properties.ShowClear = true;
            picker.EditValue = null;
            return picker;
        }
        var from = DateFilter(Words.Get("Başlangıç tarihi"));
        var through = DateFilter(Words.Get("Bitiş tarihi"));
        var movementTypes = new[] { Words.Get("Tüm hareketler") }.Concat(Enum.GetValues<MovementKind>()
            .Select(InventoryRules.MovementLabel)).ToArray();
        var type = EditDialog.Choices(movementTypes);
        type.Dock = DockStyle.Top;
        type.AccessibleName = Words.Get("Hareket türü filtresi");
        IReadOnlyList<MovementView> visible = [];
        var grid = MovementGrid();
        var export = Button(Words.Get("CSV aktar"), 106, "file", () => Run(() => Export(grid.VisibleItems<MovementView>())));
        export.Visible = canExport;
        rows.Controls.Add(SectionTitle(Words.Get("Hareket kayıtları"), canExport ? export : null), 0, 0);
        var filters = Theme.Layout(4, 2);
        Theme.Columns(filters, -100, 142, 142, 150);
        Theme.Rows(filters, 17, -100);
        Add(0, Words.Get("Ürün"), product);
        Add(1, Words.Get("Başlangıç"), from);
        Add(2, Words.Get("Bitiş"), through);
        Add(3, Words.Get("Hareket türü"), type);
        rows.Controls.Add(filters, 0, 1);
        var summary = Theme.Label("", 9, true, Theme.Muted);
        summary.Dock = DockStyle.Fill;
        summary.TextAlign = ContentAlignment.MiddleLeft;
        rows.Controls.Add(summary, 0, 2);
        var table = WithEmpty(grid, 0, Words.Get("Seçilen filtrelerde stok hareketi bulunamadı."));
        rows.Controls.Add(table, 0, 3);

        product.SelectedIndexChanged += (_, _) => Run(Filter);
        from.EditValueChanged += (_, _) => Run(Filter);
        through.EditValueChanged += (_, _) => Run(Filter);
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
            DateOnly? first = from.EditValue is DateTime start ? DateOnly.FromDateTime(start) : null;
            DateOnly? last = through.EditValue is DateTime end ? DateOnly.FromDateTime(end) : null;
            if (first.HasValue && last.HasValue && first.Value > last.Value)
            {
                visible = [];
                summary.Text = Words.Get("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
                summary.ForeColor = Theme.Red;
            }
            else
            {
                var events = _store.Movements(_movementProduct, first, last);
                visible = type.SelectedIndex > 0 ? events.Where(item => (int)item.Kind == type.SelectedIndex - 1).ToArray() : events;
                var selectedProduct = _products.FirstOrDefault(item => item.Id == _movementProduct);
                var incoming = visible.Where(m => m.Delta > 0).Sum(m => (long)m.Delta);
                var outgoing = visible.Where(m => m.Delta < 0).Sum(m => -(long)m.Delta);
                summary.Text = Words.Format("{0:N0} kayıt", visible.Count)
                    + "     •     " + Words.Get("Stok girişi") + "   " + Qty(incoming)
                    + "     •     " + Words.Get("Stok çıkışı") + "   " + Qty(outgoing) + (selectedProduct is null ? "" : Words.Format("   •   Mevcut stok  {0} adet", Qty(selectedProduct.Balance)));
                summary.ForeColor = Theme.Muted;
            }
            FillMovements(grid, visible);
            UpdateEmpty(table, grid);
            export.Enabled = canExport && visible.Count > 0;
        }
    }

    private void Export(IReadOnlyList<MovementView> items)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = Words.Get("CSV dosyası (*.csv)|*.csv"), AddExtension = true,
            FileName = $"stok-hareketleri-{_store.Today:yyyy-MM-dd}.csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(Words.Get("Tarih;Ürün;SKU;Hareket türü;Adet;İşlem notu"));
        foreach (var item in items)
            writer.WriteLine(string.Join(';', item.Day.ToString("yyyy-MM-dd"), Cell(SampleName(item.Product)), Cell(item.Sku),
                Cell(InventoryRules.MovementLabel(item.Kind)), item.Delta.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Cell(DisplayNote(item))));
        status.Text = Words.Format("{0:N0} hareket CSV dosyasına aktarıldı.", items.Count);

        static string Cell(string value)
        {
            // Prevent spreadsheet software from interpreting exported user text as a formula.
            var trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
