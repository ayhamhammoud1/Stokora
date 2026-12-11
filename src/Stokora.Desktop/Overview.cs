using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Overview()
    {
        var active = _products.Where(product => !product.Archived).ToArray();
        var low = active.Where(product => product.IsLow)
            .OrderBy(product => product.Balance == 0 ? 0 : 1)
            .ThenBy(product => product.Balance - product.LowLimit).ToArray();
        var today = _store.Today;
        var todayEvents = _store.Movements(from: today, through: today).Count;
        var root = PageLayout(77, 109, 15, 275, 15, -100);
        var movement = Button("Hareket ekle", 144, "plus", () => NewMovement(), "primary");
        var product = Button("Yeni ürün", 120, "box", NewProduct);
        root.Controls.Add(Heading("Genel Bakış", today.ToString("d MMMM yyyy, dddd", Turkish) + "  •  Stok özeti",
            285, movement, product), 0, 0);

        var metrics = Theme.Layout(7, 1);
        Theme.Columns(metrics, -25, 13, -25, 13, -25, 13, -25);
        AddMetric(0, "Aktif ürünler", Qty(active.Length), $"{_categories.Count} ürün kategorisi", "box", Theme.Primary, Theme.VioletTint);
        AddMetric(2, "Toplam stok", Qty(active.Sum(item => item.Balance)), "Aktif ürünlerdeki adet", "stack", Theme.Teal, Theme.TealTint);
        AddMetric(4, "Düşük stok", Qty(low.Length), $"{low.Count(item => item.Balance == 0)} ürün stokta yok", "alert", Theme.Amber, Theme.AmberTint);
        AddMetric(6, "Bugünkü hareket", Qty(todayEvents), "Giriş ve çıkış işlemi", "swap", Theme.Primary, Theme.VioletTint);
        root.Controls.Add(metrics, 0, 1);

        var middle = Theme.Layout(3, 1);
        Theme.Columns(middle, -63, 15, -37);
        middle.Controls.Add(ActivityCard(), 0, 0);
        middle.Controls.Add(LowCard(low), 2, 0);
        root.Controls.Add(middle, 0, 3);

        var recent = new Card();
        var rows = Theme.Layout(1, 2);
        Theme.Rows(rows, 39, -100);
        rows.Controls.Add(SectionTitle("Son stok hareketleri", Button("Tüm hareketler", 151, "right",
            () => { _movementProduct = null; Display(Page.Movements); }, "link")), 0, 0);
        var entries = _store.Movements(limit: 8);
        var grid = MovementGrid(compact: true);
        FillMovements(grid, entries);
        rows.Controls.Add(WithEmpty(grid, entries.Count, "Henüz stok hareketi yok."), 0, 1);
        recent.Controls.Add(rows);
        root.Controls.Add(recent, 0, 5);
        return root;

        void AddMetric(int column, string title, string value, string note, string icon, Color tone, Color tint) =>
            metrics.Controls.Add(new MetricCard(title, value, note, icon, tone, tint)
            { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = $"{title}, {value}. {note}" }, column, 0);
    }

    private Control ActivityCard()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 38, 25, -100);
        var duration = EditDialog.Select(new[] { "Son 7 gün", "Son 14 gün", "Son 30 gün" });
        duration.Width = 112;
        duration.AccessibleName = "Grafik tarih aralığı";
        duration.SelectedIndex = _activityDays switch { 14 => 1, 30 => 2, _ => 0 };
        rows.Controls.Add(SectionTitle("Stok akışı", duration), 0, 0);
        var legend = Theme.Flow();
        legend.Controls.Add(Legend("Stok girişi", Theme.Primary));
        legend.Controls.Add(Legend("Stok çıkışı", Color.FromArgb(37, 167, 151)));
        rows.Controls.Add(legend, 0, 1);
        var chart = new StockChart();
        rows.Controls.Add(chart, 0, 2);
        void LoadData()
        {
            var data = _store.Activity(_activityDays);
            chart.Set(data.Select(item => item.Day.ToString("dd MMM", Turkish)).ToArray(),
            [
                new PlotSeries("Stok girişi", Theme.Primary, data.Select(item => (float?)item.Inbound).ToArray()),
                new PlotSeries("Stok çıkışı", Color.FromArgb(37, 167, 151), data.Select(item => (float?)item.Outbound).ToArray())
            ], bars: true);
        }
        duration.SelectedIndexChanged += (_, _) =>
        {
            _activityDays = new[] { 7, 14, 30 }[duration.SelectedIndex];
            Run(LoadData);
        };
        LoadData();
        card.Controls.Add(rows);
        return card;
    }

    private Control LowCard(IReadOnlyList<ProductView> low)
    {
        var card = new Card();
        var rows = Theme.Layout(1, 6);
        Theme.Rows(rows, 40, 39, 39, 39, 39, -100);
        rows.Controls.Add(SectionTitle("Stok uyarıları", new Badge($"{low.Count} ürün", Theme.Amber, Theme.AmberTint)
        { Width = 69, Height = 25, Anchor = AnchorStyles.None, AccessibleName = $"{low.Count} düşük stoklu ürün" }), 0, 0);
        if (low.Count == 0)
        {
            rows.Controls.Add(Theme.Label("Alt sınırda ürün yok.", 10, color: Theme.Muted), 0, 1);
        }
        for (var index = 0; index < Math.Min(4, low.Count); index++)
        {
            var item = low[index];
            var line = Theme.Layout(2, 2);
            Theme.Columns(line, -100, 69);
            Theme.Rows(line, 20, 18);
            var name = Theme.Label(item.Name, 10, true);
            name.AutoSize = false;
            name.Dock = DockStyle.Fill;
            name.AutoEllipsis = true;
            line.Controls.Add(name, 0, 0);
            line.Controls.Add(Theme.Label($"{item.Sku}  ·  Alt sınır {Qty(item.LowLimit)}", 8.5f, color: Theme.Muted), 0, 1);
            var empty = item.Balance == 0;
            var quantity = new Badge(empty ? "Tükendi" : $"{Qty(item.Balance)} adet",
                empty ? Theme.Red : Theme.Amber, empty ? Theme.RedTint : Theme.AmberTint)
            { Width = 69, Height = 25, Anchor = AnchorStyles.None };
            line.Controls.Add(quantity, 1, 0);
            line.SetRowSpan(quantity, 2);
            rows.Controls.Add(line, 0, index + 1);
        }
        var view = Button("Uyarıları aç", 137, "right", () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); }, "link");
        view.Dock = DockStyle.Left;
        view.Height = 29;
        rows.Controls.Add(view, 0, 5);
        card.Controls.Add(rows);
        return card;
    }

    private static Control SectionTitle(string title, Control? action = null)
    {
        var header = Theme.Layout(2, 1);
        Theme.Columns(header, -100, action is null ? 1 : action.Width + 2);
        var label = Theme.Label(title, 13.5f, true);
        label.Dock = DockStyle.Fill;
        label.TextAlign = ContentAlignment.TopLeft;
        header.Controls.Add(label, 0, 0);
        if (action is not null)
        {
            action.Margin = Padding.Empty;
            if (action is ActionButton button) button.Height = 32;
            header.Controls.Add(action, 1, 0);
        }
        return header;
    }

    private static Control Legend(string text, Color color)
    {
        var row = Theme.Layout(2, 1);
        row.Dock = DockStyle.None;
        row.Width = 118;
        row.Height = 22;
        Theme.Columns(row, 17, -100);
        var dot = new Badge("", color, color) { Width = 9, Height = 9, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        row.Controls.Add(dot, 0, 0);
        var label = Theme.Label(text, 9, color: Theme.Muted);
        label.Anchor = AnchorStyles.Left;
        row.Controls.Add(label, 1, 0);
        return row;
    }
}
