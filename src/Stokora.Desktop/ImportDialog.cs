using System.Text;
using Stokora.Data;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private void ImportProducts()
    {
        using var file = new OpenFileDialog { Filter = "Ürün listesi (*.csv)|*.csv", CheckFileExists = true };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        Run(() =>
        {
            var source = CatalogCsv.Read(file.FileName);
            var preview = _store.PreviewImport(source);
            using var dialog = new Form
            {
                Text = "Ürün aktarım önizlemesi | Stokora",
                ClientSize = new Size(770, 470), MinimumSize = new Size(570, 335),
                AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, Font = Theme.Font(),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, BackColor = Theme.White
            };
            var page = Theme.Layout(1, 4);
            Theme.Rows(page, 37, 30, -100, 50);
            page.Padding = new Padding(20);
            page.Controls.Add(Theme.Label("Ürün aktarım önizlemesi", 17, true), 0, 0);
            var errors = preview.Count(row => row.Error is not null);
            var summary = Theme.Label(errors == 0 ? $"{preview.Count:N0} yeni ürün aktarılabilir." :
                $"{errors:N0} satırda sorun var. CSV’yi düzeltip tekrar açın.", 10, color: errors > 0 ? Theme.Red : Theme.Muted);
            page.Controls.Add(summary, 0, 1);
            var grid = Table(compact: true);
            grid.AccessibleName = "Ürün aktarım önizlemesi";
            Column(grid, "line", "SATIR", 9, number: true);
            Column(grid, "sku", "SKU", 16, 79);
            Column(grid, "name", "ÜRÜN", 23, 104);
            Column(grid, "category", "KATEGORİ", 19, 86);
            Column(grid, "state", "SONUÇ", 33, 115);
            foreach (var row in preview)
                grid.Rows.Add(row.Line, row.Product?.Sku ?? "", row.Product?.Name ?? "", row.Category, row.Error ?? "Hazır");
            page.Controls.Add(grid, 0, 2);
            var actions = Theme.Flow(reverse: true);
            actions.Padding = new Padding(0, 8, 0, 0);
            var confirm = new ActionButton("Ürünleri aktar", 144, "check", "primary") { Enabled = errors == 0 };
            var cancel = new ActionButton("Vazgeç", 100) { DialogResult = DialogResult.Cancel };
            confirm.Click += (_, _) =>
            {
                Run(() =>
                {
                    _store.Import(source);
                    dialog.DialogResult = DialogResult.OK;
                });
            };
            actions.Controls.AddRange([confirm, cancel]);
            page.Controls.Add(actions, 0, 3);
            dialog.Controls.Add(page);
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            Display(Page.Products);
            status.Text = $"{preview.Count:N0} ürün ve açılış stokları aktarıldı.";
        });
    }

    private void SaveCatalogTemplate()
    {
        using var file = new SaveFileDialog
        {
            Filter = "CSV dosyası (*.csv)|*.csv", FileName = "stokora-urun-sablonu.csv", AddExtension = true
        };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        Run(() => File.WriteAllText(file.FileName, CatalogCsv.Header + Environment.NewLine,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)), success: "Ürün aktarım şablonu kaydedildi.");
    }
}
