using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private readonly TaskCompletionSource _firstOverview = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task FirstOverview => _firstOverview.Task;

    private Control Overview(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var today = _store.Today;
        var canSell = Permissions.CanSellPos;
        var canCatalog = Permissions.CanManageCatalogAndPrices;
        var canPurchases = Permissions.CanManagePurchasesAndSuppliers && Permissions.CanViewCostAndProfit;
        var canInventory = Permissions.CanManageInventory;
        var canFinancial = Permissions.CanViewFinancialReports;
        var canCost = Permissions.CanViewCostAndProfit;
        var showSalesList = canFinancial || canSell;

        var shortcuts = new List<Control>();
        if (canSell) shortcuts.Add(Button(Pick("نقطة البيع", "Hızlı Kasa", "Open POS"), 142, "pos", () => Display(Page.Pos), "hero"));
        if (canPurchases) shortcuts.Add(Button(Pick("المشتريات", "Satın alma", "Purchases"), 134, "truck", () => Display(Page.Purchases), "glass"));
        else if (canInventory) shortcuts.Add(Button(Pick("استلام بضاعة", "Mal kabul", "Receive stock"), 146, "truck", () => NewMovement(preferred: MovementKind.Receipt), "glass"));
        if (canCatalog) shortcuts.Add(Button(Words.Get("Ürün ekle"), 136, "plus", NewProduct, "glass"));
        shortcuts.Add(Button(Pick("المساعد الذكي", "Akıllı Asistan", "AI Advisor"), 154, "spark", () => { _askAssistant = true; Display(Page.Forecast); }, "glass"));

        var root = PageLayout(154, 0, 108, 12, -100);
        var storeName = _isDemo ? Pick("المتجر التجريبي", "Demo mağaza", "Demo store") : CurrentStore.StoreName;
        root.Controls.Add(new WorkspaceBanner(Words.Get("Mağaza özeti"),
            storeName + "   •   " + today.ToString(Desktop.Appearance.Arabic ? "dddd، d MMMM yyyy" : "dddd, d MMMM yyyy", Locale),
            true, [.. shortcuts]), 0, 0);

        // Optional AI recommendation strip (visible when TopAiRecommendationText is non-empty)
        var aiStrip = new Card { Padding = new Padding(14, 6, 14, 6), Margin = new Padding(0, 8, 0, 6), AccentBorder = true, Visible = false, Cursor = Cursors.Hand };
        var aiRow = Theme.Layout(2, 1);
        Theme.Columns(aiRow, -100, 158);
        var aiTipLbl = Theme.Label("", 9.25f, true, ThemeTokens.Accent);
        aiTipLbl.Name = "OverviewAiTip";
        aiTipLbl.Dock = DockStyle.Fill;
        aiTipLbl.AutoSize = false;
        aiTipLbl.AutoEllipsis = true;
        aiTipLbl.TextAlign = ContentAlignment.MiddleLeft;
        aiTipLbl.Cursor = Cursors.Hand;
        var aiGoBtn = Button(Pick("عرض المساعد", "Asistana git", "Open Advisor"), 148, "spark", () => { _askAssistant = true; Display(Page.Forecast); }, "link");
        aiGoBtn.Dock = DockStyle.Fill;
        aiGoBtn.Height = 28;
        aiRow.Controls.Add(aiTipLbl, 0, 0);
        aiRow.Controls.Add(aiGoBtn, 1, 0);
        aiStrip.Controls.Add(aiRow);
        aiTipLbl.Click += (_, _) => { _askAssistant = true; Display(Page.Forecast); };
        root.Controls.Add(aiStrip, 0, 1);

        // 4 KPI MetricCards host
        var metrics = Theme.Layout(7, 1);
        Theme.Columns(metrics, -25, 13, -25, 13, -25, 13, -25);
        root.Controls.Add(metrics, 0, 2);

        // Middle & bottom split
        var middle = Theme.Layout(3, 3);
        Theme.Columns(middle, -62, 13, -38);
        Theme.Rows(middle, -58, 13, -42);

        // Main Revenue Chart Card
        var chartCard = new Card();
        var chartRows = Theme.Layout(1, 3);
        Theme.Rows(chartRows, 38, 24, -100);
        var rangePicker = new ComboBoxEdit { Name = "DashboardRangePicker", Width = 166, Height = 32 };
        rangePicker.Properties.AutoHeight = false;
        rangePicker.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        rangePicker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        rangePicker.Properties.Appearance.ForeColor = Theme.Ink;
        rangePicker.Properties.Appearance.Options.UseBackColor = true;
        rangePicker.Properties.Appearance.Options.UseForeColor = true;
        foreach (var r in new[] { ChartRange.Daily, ChartRange.Weekly, ChartRange.Monthly })
            rangePicker.Properties.Items.Add(new RangeChoice(r));
        rangePicker.SelectedIndex = _dashboardRange switch { ChartRange.Weekly => 1, ChartRange.Monthly => 2, _ => 0 };
        var chartHeading = !showSalesList
            ? Words.Get("Stok akışı")
            : canCost
                ? Pick("المبيعات والأرباح", "Satış ve kâr", "Sales & profit")
                : Pick("المبيعات", "Satışlar", "Sales");
        chartRows.Controls.Add(SectionTitle(chartHeading, rangePicker), 0, 0);

        var legend = Theme.Flow();
        chartRows.Controls.Add(legend, 0, 1);
        var chartHost = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.Surface };
        var revenueChart = new StockChart { Name = "DashboardRevenueChart" };
        var chartEmpty = Theme.Label(Pick("بيانات المبيعات غير متاحة لدورك الحالي.", "Satış grafiği mevcut rolünüz için kısıtlı.", "Sales chart is not available for your current role."), 9.75f, false, ThemeTokens.TextMuted);
        chartEmpty.Dock = DockStyle.Fill;
        chartEmpty.AutoSize = false;
        chartEmpty.TextAlign = ContentAlignment.MiddleCenter;
        chartEmpty.Visible = false;
        chartHost.Controls.Add(chartEmpty);
        chartHost.Controls.Add(revenueChart);
        chartRows.Controls.Add(chartHost, 0, 2);
        chartCard.Controls.Add(chartRows);
        middle.Controls.Add(chartCard, 0, 0);

        // Right Top: Best Sellers & Alerts
        var highlightsCard = new Card { Padding = new Padding(16, 12, 16, 10) };
        middle.Controls.Add(highlightsCard, 2, 0);

        // Right Bottom: Health Doughnut
        var healthHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = ThemeTokens.Canvas };
        middle.Controls.Add(healthHost, 2, 2);

        // Bottom Left: Recent Invoices (or Movements for InventoryClerk)
        if (showSalesList)
        {
            var invCard = new Card { Padding = new Padding(16, 10, 16, 10) };
            var invRows = Theme.Layout(1, 2);
            Theme.Rows(invRows, 36, -100);
            var viewAllInv = Button(Pick("عرض الكل", "Tümünü gör", "View all"), 126, "right",
                () => { _posHistoryTab = true; Display(Page.Pos); }, "link");
            viewAllInv.Visible = canSell;
            invRows.Controls.Add(SectionTitle(Pick("آخر الفواتير", "Son faturalar", "Recent invoices"), canSell ? viewAllInv : null), 0, 0);
            var invGrid = Table(compact: true);
            invGrid.Name = "DashboardInvoicesGrid";
            Column(invGrid, "number", Pick("رقم الفاتورة", "FATURA NO", "INVOICE #"), 24, 110);
            Column(invGrid, "date", Words.Get("TARİH"), 18, 92);
            Column(invGrid, "customer", Pick("العميل", "MÜŞTERİ", "CUSTOMER"), 20, 96);
            Column(invGrid, "net", Pick("الصافي", "NET", "TOTAL"), 19, 86);
            if (canCost) Column(invGrid, "profit", Pick("الربح", "KÂR", "PROFIT"), 19, 84);
            var invWrap = WithEmpty(invGrid, 0, Pick("لا توجد فواتير مسجلة بعد.", "Henüz fatura kaydı yok.", "No invoices yet."));
            invRows.Controls.Add(invWrap, 0, 1);
            invCard.Controls.Add(invRows);
            middle.Controls.Add(invCard, 0, 2);

            void BindInvoices(DashboardSummaryDto s)
            {
                invGrid.LoadRows(s.RecentInvoices, r => canCost
                    ? [r.InvoiceNumber, r.CreatedAt.ToString("dd.MM HH:mm"), r.CustomerName ?? Pick("نقدي", "Perakende", "Walk-in"),
                       StoreServices.Money(r.NetTotal, symbol), r.GrossProfit.HasValue ? StoreServices.Money(r.GrossProfit.Value, symbol) : "—"]
                    : [r.InvoiceNumber, r.CreatedAt.ToString("dd.MM HH:mm"), r.CustomerName ?? Pick("نقدي", "Perakende", "Walk-in"),
                       StoreServices.Money(r.NetTotal, symbol)]);
                UpdateEmpty(invWrap, invGrid);
            }

            rangePicker.SelectedIndexChanged += async (_, _) =>
            {
                if (rangePicker.SelectedItem is not RangeChoice rc) return;
                _dashboardRange = rc.Range;
                await LoadDashboardAsync(BindInvoices);
            };
            BeginInvoke(new Action(async () => await LoadDashboardAsync(BindInvoices)));
        }
        else
        {
            if (IsPageAllowed(Page.Movements, Permissions)) middle.Controls.Add(RecentCard(generation), 0, 2);
            else middle.SetRowSpan(chartCard, 3);
            rangePicker.SelectedIndexChanged += async (_, _) =>
            {
                if (rangePicker.SelectedItem is not RangeChoice rc) return;
                _dashboardRange = rc.Range;
                await LoadDashboardAsync(null);
            };
            BeginInvoke(new Action(async () => await LoadDashboardAsync(null)));
        }

        root.Controls.Add(middle, 0, 4);

        const int minOverviewHeight = 820;
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, BackColor = ThemeTokens.Canvas };
        void SyncOverviewViewport()
        {
            if (viewport.IsDisposed || root.IsDisposed) return;
            var needScroll = viewport.ClientSize.Height > 0 && viewport.ClientSize.Height < minOverviewHeight;
            if (needScroll)
            {
                if (root.Dock != DockStyle.Top) root.Dock = DockStyle.Top;
                root.Height = minOverviewHeight;
            }
            else if (root.Dock != DockStyle.Fill)
            {
                root.Dock = DockStyle.Fill;
            }
        }
        viewport.SizeChanged += (_, _) => SyncOverviewViewport();
        viewport.Controls.Add(root);
        SyncOverviewViewport();
        return viewport;

        void AddMetric(int col, string title, string value, string note, string icon, Color tone, Color tint, Action? onClick) =>
            metrics.Controls.Add(new MetricCard(title, value, note, icon, tone, tint, onClick)
            { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = $"{title}, {value}. {note}" }, col, 0);

        void RenderHighlights(IReadOnlyList<ProductHighlightDto> items)
        {
            ClearControls(highlightsCard);
            var hRows = Theme.Layout(1, 5);
            Theme.Rows(hRows, 36, -25, -25, -25, -25);
            var view = Button(Pick("عرض الكل", "Tümünü gör", "View all"), 126, "right",
                () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); }, "link");
            view.Name = "ViewLow";
            var fullTitle = Pick("الأكثر مبيعاً والتنبيهات", "Çok satanlar ve uyarılar", "Top sellers & alerts");
            var compactTitle = Pick("أبرز الأصناف", "Öne çıkanlar", "Highlights");
            var heading = SectionTitle(fullTitle, out var label, view);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.SizeChanged += (_, _) => label.Text =
                TextRenderer.MeasureText(fullTitle, label.Font, Size.Empty, TextFormatFlags.NoPrefix).Width
                    > label.ClientSize.Width ? compactTitle : fullTitle;
            hRows.Controls.Add(heading, 0, 0);
            if (items.Count == 0)
                hRows.Controls.Add(Theme.Label(Pick("لا توجد تنبيهات حالياً.", "Şu an uyarı yok.", "No alerts right now."), 9.5f, color: Theme.Muted), 0, 1);

            for (var i = 0; i < Math.Min(4, items.Count); i++)
            {
                var item = items[i];
                var line = Theme.Layout(3, 1);
                Theme.Columns(line, -58, -42, 102);
                var name = Theme.Label(SampleName(item.Name), 9.75f, true);
                name.AutoSize = false;
                name.Dock = DockStyle.Fill;
                name.TextAlign = ContentAlignment.MiddleLeft;
                name.AutoEllipsis = true;
                line.Controls.Add(name, 0, 0);
                var sub = item.SoldUnits7d > 0
                    ? Pick($"بيع {item.SoldUnits7d} (7 أيام)", $"7g: {item.SoldUnits7d} satış", $"7d: {item.SoldUnits7d} sold")
                    : Words.Format("Alt sınır {0}", Qty(item.LowLimit));
                var subLbl = Theme.Label(sub, 8.25f, color: Theme.Muted);
                subLbl.Anchor = AnchorStyles.Left;
                line.Controls.Add(subLbl, 1, 0);

                var badgeText = item.Balance == 0 ? Words.Get("Tükendi") : Words.Format("{0} adet", Qty(item.Balance));
                var (ink, tint) = item.Balance == 0 ? (Theme.Red, Theme.RedTint)
                    : item.IsLow ? (Theme.Amber, Theme.AmberTint)
                    : (Theme.Teal, Theme.TealTint);
                var qtyBadge = new Badge(badgeText, ink, tint) { Width = 98, Height = 26, Anchor = AnchorStyles.None };
                line.Controls.Add(qtyBadge, 2, 0);
                foreach (Control child in line.Controls)
                {
                    child.Cursor = Cursors.Hand;
                    _sidebarTips.SetToolTip(child, SampleName(item.Name) + " · " + PageAdvisor);
                    child.Click += (_, _) => { _lastForecastProduct = item.ProductId; _askAssistant = true; Display(Page.Forecast); };
                }
                hRows.Controls.Add(line, 0, i + 1);
            }
            highlightsCard.Controls.Add(hRows);
        }

        async Task LoadDashboardAsync(Action<DashboardSummaryDto>? onInvoices)
        {
            try
            {
                var summary = await _services.Dashboard.GetSummaryAsync(_dashboardRange);
                if (_screenGeneration != generation || IsDisposed || metrics.IsDisposed) return;

                // AI tip strip
                var hasTip = !string.IsNullOrWhiteSpace(summary.TopAiRecommendationText);
                aiStrip.Visible = hasTip;
                root.RowStyles[1] = new RowStyle(SizeType.Absolute, hasTip ? 48 : 0);
                if (hasTip) aiTipLbl.Text = "✦  " + summary.TopAiRecommendationText;

                // 4 role-aware KPI cards
                ClearControls(metrics);
                if (showSalesList)
                    AddMetric(0, Pick("مبيعات اليوم", "Bugünkü satış", "Today's sales"), StoreServices.Money(summary.TodaySales, symbol),
                        ChartRangeLabel(_dashboardRange), "pos", Theme.Primary, Theme.VioletTint, canSell ? () => Display(Page.Pos) : null);
                else
                    AddMetric(0, Words.Get("Aktif ürünler"), Qty(summary.ActiveProductCount),
                        Words.Format("{0} ürün kategorisi", _categories.Count), "box", Theme.Primary, Theme.VioletTint, () => { _lowOnly = false; _categoriesTab = false; Display(Page.Products); });

                if (summary.TodayNetProfit.HasValue)
                    AddMetric(2, Pick("صافي ربح اليوم", "Bugünkü net kâr", "Today's net profit"), StoreServices.Money(summary.TodayNetProfit.Value, symbol),
                        Pick($"مجمل: {StoreServices.Money(summary.TodayGrossProfit ?? 0m, symbol)}",
                             $"Brüt: {StoreServices.Money(summary.TodayGrossProfit ?? 0m, symbol)}",
                             $"Gross: {StoreServices.Money(summary.TodayGrossProfit ?? 0m, symbol)}"),
                        "wallet", Theme.Teal, Theme.TealTint, CanViewFinancialReportsSection(Permissions) ? () => Display(Page.Finance) : null);
                else
                    AddMetric(2, Words.Get("Aktif ürünler"), Qty(summary.ActiveProductCount),
                        Pick($"سلامة المخزون {summary.StoreHealthScore}%", $"Stok sağlığı %{summary.StoreHealthScore}", $"Health {summary.StoreHealthScore}%"),
                        "box", Theme.Teal, Theme.TealTint, () => { _lowOnly = false; _categoriesTab = false; Display(Page.Products); });

                if (summary.InventoryCostValue.HasValue)
                    AddMetric(4, Pick("قيمة المخزون", "Stok değeri", "Inventory value"), StoreServices.Money(summary.InventoryCostValue.Value, symbol),
                        Pick($"{summary.ActiveProductCount} صنف نشط", $"{summary.ActiveProductCount} aktif ürün", $"{summary.ActiveProductCount} active items"),
                        "stack", ThemeTokens.Cyan, ThemeTokens.CyanSoft, () => Display(Page.Products));
                else
                    AddMetric(4, Pick("الأصناف الراكدة", "Durgun ürünler", "Dead stock"), Qty(summary.DeadStockCount),
                        Pick("بدون بيع آخر 30 يوم", "30 gündür satış yok", "No sales in 30d"),
                        "box", Theme.Amber, Theme.AmberTint, () => { _askAssistant = true; Display(Page.Forecast); });

                AddMetric(6, Words.Get("Düşük stok"), Qty(summary.LowStockCount),
                    Pick($"مؤشر الصحة: {summary.StoreHealthScore}%", $"Sağlık skoru: %{summary.StoreHealthScore}", $"Health score: {summary.StoreHealthScore}%"),
                    "alert", summary.LowStockCount > 0 ? Theme.Amber : Theme.Teal,
                    summary.LowStockCount > 0 ? Theme.AmberTint : Theme.TealTint,
                    () => { _lowOnly = true; _categoriesTab = false; Display(Page.Products); });

                // Revenue / Profit chart
                ClearControls(legend);
                if (summary.RevenueSeries.Count == 0)
                {
                    revenueChart.Visible = false;
                    chartEmpty.Visible = true;
                }
                else
                {
                    chartEmpty.Visible = false;
                    revenueChart.Visible = true;
                    var labels = summary.RevenueSeries.Select(p => p.Label).ToArray();
                    var series = new List<PlotSeries>
                    {
                        new(Pick("المبيعات", "Satış", "Sales"), Theme.Primary, summary.RevenueSeries.Select(p => (float?)p.Sales).ToArray())
                    };
                    legend.Controls.Add(Legend(Pick("المبيعات", "Satış", "Sales"), Theme.Primary));
                    if (summary.RevenueSeries.Any(p => p.GrossProfit.HasValue))
                    {
                        series.Add(new PlotSeries(Pick("مجمل الربح", "Brüt kâr", "Gross profit"), ThemeTokens.Cyan, summary.RevenueSeries.Select(p => (float?)p.GrossProfit).ToArray()));
                        legend.Controls.Add(Legend(Pick("مجمل الربح", "Brüt kâr", "Gross profit"), ThemeTokens.Cyan));
                    }
                    if (summary.RevenueSeries.Any(p => p.NetProfit.HasValue))
                    {
                        series.Add(new PlotSeries(Pick("صافي الربح", "Net kâr", "Net profit"), Theme.Teal, summary.RevenueSeries.Select(p => (float?)p.NetProfit).ToArray()));
                        legend.Controls.Add(Legend(Pick("صافي الربح", "Net kâr", "Net profit"), Theme.Teal));
                    }
                    revenueChart.Set(labels, [.. series], bars: true);
                }

                RenderHighlights(summary.BestSellersAndAlerts);
                ClearControls(healthHost);
                var emptyCount = _products.Count(p => !p.Archived && p.Balance == 0);
                healthHost.Controls.Add(HealthCard(summary.ActiveProductCount, summary.LowStockCount, emptyCount, summary.StoreHealthScore));
                onInvoices?.Invoke(summary);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("dashboard-load", ex);
            }
            finally { _firstOverview.TrySetResult(); }
        }
    }

    private sealed record RangeChoice(ChartRange Range)
    {
        public override string ToString() => ChartRangeLabel(Range);
    }

    private Control RecentCard(int generation)
    {
        var card = new Card { Padding = new Padding(16, 10, 16, 10) };
        var rows = Theme.Layout(1, 2);
        Theme.Rows(rows, 36, -100);
        rows.Controls.Add(SectionTitle(Pick("آخر الحركات", "Son hareketler", "Recent movements"),
            Button(Pick("عرض الكل", "Tümünü gör", "View all"), 136, "right", () =>
                { _movementProduct = null; Display(Page.Movements); }, "link")), 0, 0);
        var grid = Table(compact: true);
        Column(grid, "day", Words.Get("TARİH"), 16, 78);
        Column(grid, "product", Words.Get("Header.ÜRÜN"), 40, 88);
        Column(grid, "type", Words.Get("Header.HAREKET TÜRÜ"), 26, 86);
        Column(grid, "quantity", Words.Get("Header.ADET"), 18, 55, number: true);
        grid.Tint("type", value => value switch
        {
            var v when v == MovementKindLabel(StockMovementKind.Sale) || v == MovementKindLabel(StockMovementKind.Decrease) => (Theme.Amber, Theme.AmberTint),
            var v when v == MovementKindLabel(StockMovementKind.Opening) || v == MovementKindLabel(StockMovementKind.Increase) => (Theme.Primary, Theme.VioletTint),
            _ => (Theme.Teal, Theme.TealTint)
        });
        grid.View.OptionsView.ShowColumnHeaders = false;
        grid.View.OptionsSelection.EnableAppearanceFocusedRow = false;
        var wrap = WithEmpty(grid, 0, Words.Get("Seçilen filtrelerde stok hareketi bulunamadı."));
        rows.Controls.Add(wrap, 0, 1);
        grid.RowActivated += (_, _) =>
        {
            if (grid.Selected<InventoryMovementRowDto>() is not { } move) return;
            _movementProduct = move.ProductId;
            Display(Page.Movements);
        };
        BeginInvoke(new Action(async () =>
        {
            try
            {
                var latest = await _services.Movements.QueryAsync(new MovementQuery(PageNumber: 1, PageSize: 8));
                if (_screenGeneration != generation || IsDisposed || grid.IsDisposed) return;
                grid.LoadRows(latest.Items, m =>
                    [m.Day.ToDateTime(TimeOnly.MinValue), SampleName(m.ProductName), MovementKindLabel(m.Kind), (long)m.Delta]);
                UpdateEmpty(wrap, grid);
            }
            catch (Exception ex) { Diagnostics.Write("overview-recent-moves", ex); }
        }));
        card.Controls.Add(rows);
        return card;
    }

    private static Control HealthCard(int total, int low, int empty, int? score = null)
    {
        var card = new Card { Padding = new Padding(16, 12, 16, 9) };
        var title = score.HasValue
            ? Pick($"حالة المخزون ({score}%)", $"Stok durumu (%{score})", $"Stock health ({score}%)")
            : Pick("حالة المخزون", "Stok durumu", "Stock health");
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
        var sufficient = Math.Max(0, total - low);
        var lowNonZero = Math.Max(0, low - empty);
        var states = new[] { (Words.Get("Yeterli"), sufficient, Theme.Teal),
            (Words.Get("Düşük stok"), lowNonZero, Color.FromArgb(242, 159, 51)),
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

    private static Control SectionTitle(string title, Control? action = null) =>
        SectionTitle(title, out _, action);

    private static Control SectionTitle(string title, out Label titleLabel, Control? action = null)
    {
        var header = Theme.Layout(2, 1);
        Theme.Columns(header, -100, action is null ? 1 : action.Width + 2);
        titleLabel = Theme.Label(title, 13.5f, true);
        titleLabel.Dock = DockStyle.Fill;
        titleLabel.TextAlign = ContentAlignment.TopLeft;
        header.Controls.Add(titleLabel, 0, 0);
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
