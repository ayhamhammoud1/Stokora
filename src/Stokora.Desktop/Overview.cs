using Stokora.Desktop.Design;
using DevExpress.XtraCharts;
using DevExpress.Utils;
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

        var shortcuts = new List<Control>();
        if (canSell) shortcuts.Add(Button(UiCopy.Pick("تسجيل بيع","Satış kaydet","Record sale"), 138, "pos", () => NewMovement(preferred: MovementKind.Sale), "hero"));
        if (canInventory) shortcuts.Add(Button(UiCopy.Pick("استلام بضاعة","Mal kabul","Receive stock"), 146, "truck", () => NewMovement(preferred: MovementKind.Receipt), "glass"));
        if (canCatalog) shortcuts.Add(Button(Words.Get("Ürün ekle"), 136, "plus", NewProduct, "glass"));
        shortcuts.Add(Button(UiCopy.Pick("مساعد الشراء", "Alım asistanı", "Buying assistant"), 162, "spark", () => { _askAssistant = true; Display(Page.Forecast); }, "glass"));
        var root = PageLayout(153, 108, 13, -100);
        var store = _isDemo ? UiCopy.Pick("المتجر التجريبي","Demo mağaza","Demo store") : Session.Store.StoreName;
        root.Controls.Add(new WorkspaceBanner(Words.Get("Mağaza özeti"),
            store + "   •   " + today.ToString(Appearance.Arabic ? "dddd، d MMMM yyyy" : "dddd, d MMMM yyyy", Locale),
            true, [.. shortcuts]), 0, 0);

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
        root.Controls.Add(metrics, 0, 1);

        var middle = Theme.Layout(3, 3);
        Theme.Columns(middle, -62, 13, -38);
        Theme.Rows(middle, -60, 13, -40);
        middle.Controls.Add(ActivityCard(), 0, 0);
        middle.Controls.Add(LowCard(low), 2, 0);
        middle.Controls.Add(HealthCard(active.Length, low.Length, low.Count(p => p.Balance == 0)), 2, 2);
        if (IsPageAllowed(Page.Movements, Permissions)) middle.Controls.Add(RecentCard(), 0, 2);
        else middle.SetRowSpan(middle.GetControlFromPosition(0, 0)!, 3);
        root.Controls.Add(middle, 0, 3);
        // Keep controls readable on small laptop screens and when Windows uses enlarged fonts.
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        root.MinimumSize = new Size(0, 736);
        viewport.Controls.Add(root);
        return viewport;

        void AddMetric(int column, string title, string value, string note, string icon, Color tone, Color tint, Action? onClick) =>
            metrics.Controls.Add(new MetricCard(title, value, note, icon, tone, tint, onClick)
            { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = $"{title}, {value}. {note}" }, column, 0);
    }

    private Control ActivityCard()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 38, 25, -100);
        var duration = EditDialog.Choices(new[] { Words.Get("Son 7 gün"), Words.Get("Son 14 gün"), Words.Get("Son 30 gün") });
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
            if (duration.SelectedIndex < 0) return;
            _activityDays = new[] { 7, 14, 30 }[duration.SelectedIndex];
            Run(LoadData);
        };
        LoadData();
        card.Controls.Add(rows);
        return card;
    }

    private Control RecentCard()
    {
        var card = new Card { Padding = new Padding(16, 10, 16, 10) };
        var rows = Theme.Layout(1, 2);
        Theme.Rows(rows, 36, -100);
        rows.Controls.Add(SectionTitle(UiCopy.Pick("آخر الحركات", "Son hareketler", "Recent movements"),
            Button(UiCopy.Pick("عرض الكل","Tümünü gör","View all"), 136, "right", () =>
                { _movementProduct = null; Display(Page.Movements); }, "link")), 0, 0);
        var grid = MovementGrid(compact: true);
        grid.View.OptionsView.ShowColumnHeaders = false;
        grid.View.OptionsSelection.EnableAppearanceFocusedRow = false;
        grid.View.Columns["note"].Visible = false;
        grid.View.Columns["quantity"].MinWidth = 55;
        grid.View.Columns["product"].MinWidth = 88;
        var latest = _store.Movements(limit: 8);
        FillMovements(grid, latest);
        rows.Controls.Add(WithEmpty(grid, latest.Count, Words.Get("Seçilen filtrelerde stok hareketi bulunamadı.")), 0, 1);
        grid.RowActivated += (_, _) =>
        {
            if (grid.Selected<MovementView>() is not { } move) return;
            _movementProduct = move.ProductId;
            Display(Page.Movements);
        };
        card.Controls.Add(rows);
        return card;
    }

    private static Control HealthCard(int total, int low, int empty)
    {
        var card = new Card { Padding = new Padding(16, 12, 16, 9) };
        var title = UiCopy.Pick("حالة المخزون", "Stok durumu", "Stock health");
        var rows = Theme.Layout(1, 2);
        Theme.Rows(rows, 32, -100);
        rows.Controls.Add(SectionTitle(title), 0, 0);
        var body = Theme.Layout(2, 1);
        Theme.Columns(body, -46, -54);
        var legend = Theme.Layout(1, 3);
        Theme.Rows(legend, -33, -33, -34);
        var chart = new ChartControl { Dock = DockStyle.Fill, AccessibleName = title, BackColor = Theme.Surface };
        chart.BorderOptions.Visibility = DefaultBoolean.False;
        chart.Legend.Visibility = DefaultBoolean.False;
        chart.ToolTipEnabled = DefaultBoolean.True;
        var series = new Series(title, ViewType.Doughnut) { LabelsVisibility = DefaultBoolean.False, ToolTipPointPattern = "{A}  {V}" };
        var view = (DoughnutSeriesView)series.View;
        view.HoleRadiusPercent = 70;
        view.Border.Visibility = DefaultBoolean.False;
        var states = new[] { (Words.Get("Yeterli"), total - low, Theme.Teal),
            (Words.Get("Düşük stok"), low - empty, Color.FromArgb(242, 159, 51)),
            (Words.Get("Tükendi"), empty, Theme.Red) };
        for (int i = 0; i < states.Length; i++)
        {
            var (label, count, color) = states[i];
            if (count > 0) series.Points.Add(new SeriesPoint(label, (double)count) { Color = color });
            var line = Legend(label, color);
            line.Dock = DockStyle.Fill;
            var row = Theme.Layout(2, 1);
            Theme.Columns(row, -100, 45);
            row.Controls.Add(line, 0, 0);
            var qty = Theme.Label(Qty(count), 10, true);
            qty.Anchor = AnchorStyles.Right;
            row.Controls.Add(qty, 1, 0);
            legend.Controls.Add(row, 0, i);
        }
        chart.Series.Add(series);
        if (total == 0)
        {
            chart.Dispose();
            var none = Theme.Label("—", 18, true, Theme.Muted);
            none.Anchor = AnchorStyles.None;
            body.Controls.Add(none, 0, 0);
        }
        else body.Controls.Add(chart, 0, 0);
        body.Controls.Add(legend, 1, 0);
        rows.Controls.Add(body, 0, 1);
        card.Controls.Add(rows);
        return card;
    }

    private Control LowCard(IReadOnlyList<ProductView> low)
    {
        var card = new Card { Padding = new Padding(16, 12, 16, 9) };
        var rows = Theme.Layout(1, 5);
        Theme.Rows(rows, 38, -25, -25, -25, -25);
        var view = Button(UiCopy.Pick("عرض الكل", "Tümünü gör", "View all"), 134, "right",
            () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); }, "link");
        view.Name = "ViewLow";
        rows.Controls.Add(SectionTitle(Words.Get("Uyarılar"), view), 0, 0);
        if (low.Count == 0)
            rows.Controls.Add(Theme.Label(Words.Get("Alt sınırda ürün yok."), 10, color: Theme.Muted), 0, 1);
        for (var index = 0; index < Math.Min(4, low.Count); index++)
        {
            var item = low[index];
            var line = Theme.Layout(3, 1);
            Theme.Columns(line, -60, -40, 105);
            var name = Theme.Label(item.Name, 10, true);
            name.AutoSize = false;
            name.Dock = DockStyle.Fill;
            name.TextAlign = ContentAlignment.MiddleLeft;
            name.AutoEllipsis = true;
            line.Controls.Add(name, 0, 0);
            var limit = Theme.Label(Words.Format("Alt sınır {0}", Qty(item.LowLimit)), 8.5f, color: Theme.Muted);
            limit.Anchor = AnchorStyles.Left;
            line.Controls.Add(limit, 1, 0);
            var empty = item.Balance == 0;
            var quantity = new Badge(empty ? Words.Get("Tükendi") : Words.Format("{0} adet", Qty(item.Balance)),
                empty ? Theme.Red : Theme.Amber, empty ? Theme.RedTint : Theme.AmberTint)
            { Width = 105, Height = 26, Anchor = AnchorStyles.None };
            line.Controls.Add(quantity, 2, 0);
            foreach (Control child in line.Controls)
            {
                child.Cursor = Cursors.Hand;
                _sidebarTips.SetToolTip(child, item.Name + " · " + UiCopy.Pick("توقّع الطلب", "Talep tahmini", "Forecast demand"));
                child.Click += (_, _) => { _lastForecastProduct = item.Id; _askAssistant = true; Display(Page.Forecast); };
            }
            rows.Controls.Add(line, 0, index + 1);
        }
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
            if (action is Design.StoreCommand button) button.Height = 32;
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
