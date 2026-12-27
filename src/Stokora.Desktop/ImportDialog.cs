using Stokora.Core;
using System.Text;
using Stokora.Data;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private void ImportProducts()
    {
        using var file = new OpenFileDialog { Filter = Words.Get("Ürün listesi (*.csv)|*.csv"), CheckFileExists = true };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        Run(() =>
        {
            var source = CatalogCsv.Read(file.FileName);
            var preview = _store.PreviewImport(source);
            using var dialog = new DevExpress.XtraEditors.XtraForm
            {
                RightToLeft = Desktop.Appearance.Direction, RightToLeftLayout = Desktop.Appearance.Arabic,
                Text = Words.Get("Ürün aktarım önizlemesi | Stokora"),
                ClientSize = new Size(770, 470), MinimumSize = new Size(570, 335),
                AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, Font = Theme.Font(),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, BackColor = Theme.Surface
            };
            var page = Theme.Layout(1, 4);
            Theme.Rows(page, 76, 30, -100, 50);
            page.Padding = new Padding(20);
            page.Controls.Add(new Design.WorkspaceBanner(Words.Get("Ürün aktarım önizlemesi"), Path.GetFileName(file.FileName)), 0, 0);
            var errors = preview.Count(row => row.Error is not null);
            var summary = Theme.Label(errors == 0 ? Words.Format("{0:N0} yeni ürün aktarılabilir.", preview.Count) :
                Words.Format("{0:N0} satırda sorun var. CSV’yi düzeltip tekrar açın.", errors), 10, color: errors > 0 ? Theme.Red : Theme.Muted);
            page.Controls.Add(summary, 0, 1);
            var grid = Table(compact: true);
            grid.AccessibleName = Words.Get("Ürün aktarım önizlemesi");
            Column(grid, "line", Words.Get("SATIR"), 9, number: true);
            Column(grid, "sku", Words.Get("SKU"), 16, 79);
            Column(grid, "name", Words.Get("Header.ÜRÜN"), 23, 104);
            Column(grid, "category", Words.Get("KATEGORİ"), 19, 86);
            Column(grid, "state", Words.Get("SONUÇ"), 33, 115);
            grid.LoadRows(preview, row => [row.Line, row.Product?.Sku ?? "", row.Product?.Name ?? "", row.Category, row.Error ?? Words.Get("Hazır")]);
            page.Controls.Add(grid, 0, 2);
            var actions = Theme.Flow(reverse: true);
            actions.Padding = new Padding(0, 8, 0, 0);
            var confirm = new Design.StoreCommand(Words.Get("Ürünleri aktar"), 144, "check", "primary") { Enabled = errors == 0 };
            var cancel = new Design.StoreCommand(Words.Get("Vazgeç"), 100) { DialogResult = DialogResult.Cancel };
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
            status.Text = Words.Format("{0:N0} ürün ve açılış stokları aktarıldı.", preview.Count);
        });
    }

    private void SaveCatalogTemplate()
    {
        using var file = new SaveFileDialog
        {
            Filter = Words.Get("CSV dosyası (*.csv)|*.csv"), FileName = "stokora-urun-sablonu.csv", AddExtension = true
        };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        Run(() => File.WriteAllText(file.FileName, Words.Get(CatalogCsv.Header) + Environment.NewLine,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)), success: Words.Get("Ürün aktarım şablonu kaydedildi."));
    }
}
