using Stokora.Core;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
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
}
