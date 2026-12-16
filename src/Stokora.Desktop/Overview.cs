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
        var canInventory = Permissions.CanManageInventory;
        var canSell = Permissions.CanSellPos;
        var canCatalog = Permissions.CanManageCatalogAndPrices;

        var headActions = new List<Control>();
        if (canCatalog) headActions.Add(Button(Words.Get("Ürün ekle"), 137, "plus", NewProduct));
        headActions.Add(Button(Design.UiCopy.Pick("اسأل مساعد الشراء", "Alım asistanı", "Buying assistant"), 205, "spark", () => { _askAssistant = true; Display(Page.Forecast); }, "link"));
        var actionsWidth = canCatalog ? 370 : 225;

        var hasActionRow = canInventory || canSell;
        var root = PageLayout(76, hasActionRow ? 98 : 0, hasActionRow ? 14 : 0, 106, 14, -100);
        root.Controls.Add(Heading(Words.Get("Mağaza özeti"), Words.Get("Ürün durumunu inceleyin ve günlük işlemleri kaydedin."),
            actionsWidth, [.. headActions]), 0, 0);

        if (hasActionRow)
        {
            var actions = Theme.Layout(3, 1);
            Theme.Columns(actions, canSell && canInventory ? [-50, 14, -50] : [-100, 0, 0]);
            if (canInventory) AddAction(0, "Teslim aldım", "Teslim alınan miktarı kaydedin.", "box", "receive", MovementKind.Receipt);
            if (canSell) AddAction(canInventory ? 2 : 0, "Satış yaptım", "Satılan miktarı kaydedin.", "swap", "primary", MovementKind.Sale);
            root.Controls.Add(actions, 0, 1);

            void AddAction(int column, string title, string description, string icon, string style, MovementKind kind)
            {
                var tile = new Card { Padding = new Padding(12, 7, 12, 6) };
                var layout = Theme.Layout(1, 2);
                Theme.Rows(layout, -100, 25);
                var action = Button(Words.Get(title), 180, icon, () => NewMovement(preferred: kind), style);
                action.Dock = DockStyle.Fill;
                action.Margin = new Padding(0, 0, 0, 4);
                var caption = Theme.Label(Words.Get(description), 9, color: Theme.Muted);
                caption.Anchor = AnchorStyles.None;
                layout.Controls.Add(action, 0, 0);
                layout.Controls.Add(caption, 0, 1);
                tile.Controls.Add(layout);
                actions.Controls.Add(tile, column, 0);
            }
        }

        var metrics = Theme.Layout(7, 1);
        Theme.Columns(metrics, -25, 13, -25, 13, -25, 13, -25);
        AddMetric(0, Words.Get("Aktif ürünler"), Qty(active.Length), Words.Format("{0} ürün kategorisi", _categories.Count),
            "box", Theme.Primary, Theme.VioletTint, () => { _lowOnly = false; _categoriesTab = false; Display(Page.Products); });
        AddMetric(2, Words.Get("Toplam stok"), Qty(active.Sum(item => item.Balance)), Words.Get("Aktif ürünlerdeki adet"),
            "stack", Theme.Teal, Theme.TealTint, () => { _lowOnly = false; _categoriesTab = false; Display(Page.Products); });
        AddMetric(4, Words.Get("Düşük stok"), Qty(low.Length), Words.Format("{0} ürün stokta yok", low.Count(item => item.Balance == 0)),
            "alert", Theme.Amber, Theme.AmberTint, () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); });
        AddMetric(6, Words.Get("Bugünkü hareket"), Qty(todayEvents), Words.Get("Giriş ve çıkış işlemi"),
            "swap", Theme.Primary, Theme.VioletTint,
            IsPageAllowed(Page.Movements, Permissions) ? () => Display(Page.Movements) : null);
        root.Controls.Add(metrics, 0, 3);

        var middle = Theme.Layout(3, 1);
        Theme.Columns(middle, -63, 15, -37);
        middle.Controls.Add(ActivityCard(), 0, 0);
        middle.Controls.Add(LowCard(low), 2, 0);
        root.Controls.Add(middle, 0, 5);

        return root;

        void AddMetric(int column, string title, string value, string note, string icon, Color tone, Color tint, Action? onClick) =>
            metrics.Controls.Add(new MetricCard(title, value, note, icon, tone, tint, onClick)
            { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = $"{title}, {value}. {note}" }, column, 0);
    }

    private Control ActivityCard()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 38, 25, -100);
        var duration = EditDialog.Select(new[] { Words.Get("Son 7 gün"), Words.Get("Son 14 gün"), Words.Get("Son 30 gün") });
        duration.Width = 141;
        duration.AccessibleName = Words.Get("Grafik tarih aralığı");
        duration.SelectedIndex = _activityDays switch { 14 => 1, 30 => 2, _ => 0 };
        rows.Controls.Add(SectionTitle(Words.Get("Stok akışı"), duration), 0, 0);
        var legend = Theme.Flow();
        legend.Controls.Add(Legend(Words.Get("Stok girişi"), Theme.Primary));
        legend.Controls.Add(Legend(Words.Get("Stok çıkışı"), Color.FromArgb(37, 167, 151)));
        rows.Controls.Add(legend, 0, 1);
        var chart = new StockChart();
        rows.Controls.Add(chart, 0, 2);
        void LoadData()
        {
            var data = _store.Activity(_activityDays);
            chart.Set(data.Select(item => item.Day.ToString(Appearance.Arabic ? "dd/MM" : "dd MMM", Locale)).ToArray(),
            [
                new PlotSeries(Words.Get("Stok girişi"), Theme.Primary, data.Select(item => (float?)item.Inbound).ToArray()),
                new PlotSeries(Words.Get("Stok çıkışı"), Color.FromArgb(37, 167, 151), data.Select(item => (float?)item.Outbound).ToArray())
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
        rows.Controls.Add(SectionTitle(Words.Get("Uyarılar"), new Badge(Words.Format("{0} ürün", low.Count), Theme.Amber, Theme.AmberTint)
        { Width = 69, Height = 25, Anchor = AnchorStyles.None, AccessibleName = Words.Format("{0} düşük stoklu ürün", low.Count) }), 0, 0);
        if (low.Count == 0)
        {
            rows.Controls.Add(Theme.Label(Words.Get("Alt sınırda ürün yok."), 10, color: Theme.Muted), 0, 1);
        }
        for (var index = 0; index < Math.Min(4, low.Count); index++)
        {
            var item = low[index];
            var line = Theme.Layout(2, 2);
            Theme.Columns(line, -100, 92);
            Theme.Rows(line, 20, 18);
            var name = Theme.Label(item.Name, 10, true);
            name.AutoSize = false;
            name.Dock = DockStyle.Fill;
            name.AutoEllipsis = true;
            line.Controls.Add(name, 0, 0);
            line.Controls.Add(Theme.Label(Words.Format("Alt sınır {0}", Qty(item.LowLimit)), 8.5f, color: Theme.Muted), 0, 1);
            var empty = item.Balance == 0;
            var quantity = new Badge(empty ? Words.Get("Tükendi") : Words.Format("{0} adet", Qty(item.Balance)),
                empty ? Theme.Red : Theme.Amber, empty ? Theme.RedTint : Theme.AmberTint)
            { Width = 92, Height = 25, Anchor = AnchorStyles.None };
            line.Controls.Add(quantity, 1, 0);
            line.SetRowSpan(quantity, 2);
            rows.Controls.Add(line, 0, index + 1);
        }
        var view = Button(Words.Get("Uyarıları aç"), 155, "right", () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); }, "link");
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
