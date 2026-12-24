using Stokora.Core;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    // These pages use recorded units only. Money and supplier workflows require separate services.
    private Control OperationsPage(MovementKind kind)
    {
        var sales = kind == MovementKind.Sale;
        var today = _store.Today;
        var start = today.AddDays(-6);
        var records = _store.Movements(from: start, through: today).Where(item => item.Kind == kind).ToArray();
        var heading = PageTitle(sales ? Page.Pos : Page.Purchases);
        var action = Button(sales ? Pick("تسجيل بيع", "Satış kaydet", "Record sale")
            : Pick("استلام بضاعة", "Mal kabul", "Receive stock"),
            165, sales ? "pos" : "truck", () => NewMovement(preferred: kind), "primary");
        action.Enabled = _store.Allows(kind);
        var root = PageLayout(88, -46, 12, -54);
        root.Controls.Add(new WorkspaceBanner(heading, Pick("الكميات المسجّلة خلال آخر سبعة أيام",
            "Son yedi günde kaydedilen adetler", "Units recorded over the last seven days"), false, action), 0, 0);

        var summary = Theme.Layout(3, 1);
        Theme.Columns(summary, -65, 12, -35);
        var card = new Card();
        var plotRows = Theme.Layout(1, 2);
        Theme.Rows(plotRows, 32, -100);
        var units = sales ? Pick("الوحدات المباعة", "Satılan adet", "Units sold") : Pick("الوحدات المستلمة", "Teslim alınan adet", "Units received");
        plotRows.Controls.Add(SectionTitle(units), 0, 0);
        var days = Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToArray();
        var byDay = records.GroupBy(m => m.Day).ToDictionary(g => g.Key, g => g.Sum(m => (long)m.Quantity));
        var plot = new StockChart { AccessibleName = units };
        plot.Set(days.Select(day => day.ToString("dd/MM", Locale)).ToArray(),
            [new PlotSeries(units, sales ? Theme.Primary : Theme.Teal, days.Select(day => (float?)byDay.GetValueOrDefault(day)).ToArray())], bars: true);
        plotRows.Controls.Add(plot, 0, 1);
        card.Controls.Add(plotRows);
        summary.Controls.Add(card, 0, 0);
        var totals = Theme.Layout(1, 3);
        Theme.Rows(totals, -50, 10, -50);
        totals.Controls.Add(new MetricCard(units, Qty(byDay.Values.Sum()), Words.Get("Son 7 gün"),
            sales ? "pos" : "truck", Theme.Primary, Theme.VioletTint) { Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 0);
        totals.Controls.Add(new MetricCard(Pick("وحدات اليوم","Bugünkü adet","Units today"), Qty(byDay.GetValueOrDefault(today)),
            today.ToString("dd MMMM yyyy", Locale), "calendar", Theme.Teal, Theme.TealTint) { Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 2);
        summary.Controls.Add(totals, 2, 0);
        root.Controls.Add(summary, 0, 1);

        var table = new Card();
        var rows = Theme.Layout(1, 2);
        Theme.Rows(rows, 38, -100);
        var history = Button(Words.Get("Hareketleri gör"), 168, "swap", () =>
            { _movementProduct = null; Display(Page.Movements); }, "link");
        history.Visible = IsPageAllowed(Page.Movements, Permissions);
        rows.Controls.Add(SectionTitle(Words.Get("Hareket kayıtları"), history), 0, 0);
        var grid = MovementGrid();
        FillMovements(grid, records);
        rows.Controls.Add(WithEmpty(grid, records.Length, Words.Get("Seçilen filtrelerde stok hareketi bulunamadı.")), 0, 1);
        table.Controls.Add(rows);
        root.Controls.Add(table, 0, 3);
        return root;
    }

    private Control ReportsPage()
    {
        var active = _products.Where(p => !p.Archived).ToArray();
        var showFinancialNotice = !CanViewFinancialReportsSection(Permissions);
        var root = PageLayout(88, showFinancialNotice ? 36 : 0, -100);
        var print = Button(Pick("تقرير المخزون", "Stok raporu", "Stock report"), 160, "file",
            () => Run(() => ShowStockReport(active)), "primary");
        print.Visible = Permissions.CanExportReports;
        print.Enabled = active.Length != 0;
        root.Controls.Add(new WorkspaceBanner(PageTitle(Page.Reports), Pick("المخزون الحالي حسب الفئة",
            "Kategoriye göre mevcut stok", "Current stock by category"), false, print), 0, 0);
        if (showFinancialNotice)
        {
            var notice = new Badge(CostHiddenBadge, Theme.Amber, Theme.AmberTint)
            {
                Dock = DockStyle.Left,
                Width = 340,
                Height = 28,
                Margin = new Padding(0, 0, 0, 8),
                AccessibleName = CostHiddenBadge
            };
            root.Controls.Add(notice, 0, 1);
        }
        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -62, 12, -38);
        var card = new Card();
        var grid = Table();
        Column(grid, "category", Words.Get("KATEGORİ"), 40, 75);
        Column(grid, "items", Words.Get("Ürünler"), 18, 56, true);
        Column(grid, "balance", Words.Get("STOK"), 22, 56, true);
        Column(grid, "low", Words.Get("Düşük stok"), 20, 66, true);
        var grouped = active.ToLookup(p => p.CategoryId);
        grid.LoadRows(_categories, group =>
        {
            var items = grouped[group.Id];
            return [group.Name, items.LongCount(), items.Sum(p => p.Balance), items.LongCount(p => p.IsLow)];
        });
        var report = Theme.Layout(1, 3);
        Theme.Rows(report, -52, 14, -48);
        report.Controls.Add(WithEmpty(grid, _categories.Count, Words.Get("Bu filtrelerle eşleşen ürün yok.")), 0, 0);
        var top = _categories.Select(c => (c.Name, Units: grouped[c.Id].Sum(p => p.Balance)))
            .OrderByDescending(c => c.Units).Take(6).ToArray();
        var chart = new StockChart { AccessibleName = Words.Get("Toplam stok") };
        if (top.Length != 0)
            chart.Set(top.Select(c => c.Name).ToArray(),
                [new PlotSeries(Words.Get("Toplam stok"), Theme.Primary, top.Select(c => (float?)c.Units).ToArray())], bars: true);
        report.Controls.Add(chart, 0, 2);
        card.Controls.Add(report);
        split.Controls.Add(card, 0, 0);
        var side = Theme.Layout(1, 3);
        Theme.Rows(side, 208, 12, -100);
        side.Controls.Add(HealthCard(active.Length, active.Count(p => p.IsLow), active.Count(p => p.Balance == 0)), 0, 0);
        side.Controls.Add(LowCard(active.Where(p => p.IsLow).OrderBy(p => p.Balance).ToArray()), 0, 2);
        split.Controls.Add(side, 2, 0);
        root.Controls.Add(split, 0, 2);
        return root;
    }

    private Control WorkspaceSettings(int generation)
    {
        var root = PageLayout(88, 142, 14, 142, 14, 142, -100);
        root.Controls.Add(new WorkspaceBanner(PageTitle(Page.Settings), _isDemo
            ? Pick("المتجر التجريبي", "Demo mağaza", "Demo store") : Session.Store.StoreName), 0, 0);
        void Setting(int at, string title, string note, Control control)
        {
            var card = new Card { Padding = new Padding(22, 16, 22, 16) };
            var row = Theme.Layout(2, 1);
            Theme.Columns(row, -100, 230);
            var info = Theme.Layout(1, 2);
            Theme.Rows(info, 40, -100);
            info.Controls.Add(SectionTitle(title), 0, 0);
            var label = Theme.Label(note, 10, color: Theme.Muted);
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            info.Controls.Add(label, 0, 1);
            row.Controls.Add(info, 0, 0);
            control.Dock = DockStyle.None;
            control.Size = new Size(220, 46);
            control.Anchor = AnchorStyles.None;
            row.Controls.Add(control, 1, 0);
            card.Controls.Add(row);
            root.Controls.Add(card, 0, at);
        }
        Setting(1, Pick("اللغة والمظهر", "Dil ve görünüm", "Language and appearance"),
            Pick("تُحفظ اختياراتك على هذا الجهاز.", "Seçimleriniz bu bilgisayara kaydedilir.", "Your preferences are saved on this computer."),
            Appearance.Picker(_folder, RefreshAppearance));
        Setting(3, Pick("الحساب الحالي", "Geçerli hesap", "Current account"),
            (_isDemo ? Pick("جلسة تجريبية", "Demo oturumu", "Demo session") : Session.FullName) + "   •   " + RoleLabel(Session.Role),
            Button(Words.Get(_isDemo ? "Giriş yap" : "Oturumu kapat"), 170, "logout", async () => await SignOutAndReturnAsync()));
        if (Permissions.CanBackupAndRestore)
            Setting(5, Words.Get("Verileri yedekle"),
                Pick("احفظ نسخة من بيانات المتجر في مكان تختاره.", "Mağaza verilerinizin bir kopyasını kaydedin.", "Save a copy of this store’s data to a folder of your choice."),
                Button(Words.Get("Verileri yedekle"), 175, "disk", Backup, "primary"));
        _ = generation;
        return root;
    }
}
