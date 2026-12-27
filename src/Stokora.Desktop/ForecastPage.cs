using DevExpress.XtraEditors;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Forecast(int generation)
    {
        var canForecastTab = Permissions.CanManageInventory || Permissions.CanViewFinancialReports;
        if (_askAssistant || !canForecastTab)
        {
            _advisorForecastTab = false;
            _askAssistant = false;
        }

        var root = PageLayout(88, canForecastTab ? 46 : 0, -100);
        root.Controls.Add(new WorkspaceBanner(PageAdvisor, Pick(
            "إجابات مبنية على بيانات متجرك الحقيقية وتوقعات الطلب المحلية لمدة 7 أيام",
            "Gerçek mağaza verilerine dayalı yanıtlar ve yerel 7 günlük talep tahmini",
            "Answers backed by live store data plus local 7-day demand forecasting")), 0, 0);

        if (canForecastTab)
        {
            var tabs = Theme.Flow();
            tabs.Controls.Add(Button(Pick("المساعد الذكي", "Akıllı asistan", "AI Advisor"), 168, "spark",
                () => { _advisorForecastTab = false; Display(Page.Forecast); }, _advisorForecastTab ? "secondary" : "primary"));
            tabs.Controls.Add(Button(Pick("توقع الطلب", "Talep tahmini", "Demand forecast"), 178, "trend",
                () => { _advisorForecastTab = true; Display(Page.Forecast); }, _advisorForecastTab ? "primary" : "secondary"));
            root.Controls.Add(tabs, 0, 1);
        }

        root.Controls.Add(_advisorForecastTab && canForecastTab ? DemandForecastTab(generation) : MerchantAdvisorTab(generation), 0, 2);
        return root;
    }

    private Control MerchantAdvisorTab(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var activeProducts = _products.Where(p => !p.Archived).OrderBy(p => p.Sku).ToArray();
        var canInventoryOrFinancial = Permissions.CanManageInventory || Permissions.CanViewFinancialReports;
        var canFinancial = Permissions.CanViewFinancialReports;
        var canFinancialAndCost = Permissions.CanViewFinancialReports && Permissions.CanViewCostAndProfit;

        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -38, 14, -62);

        // LEFT: 6 interactive question buttons + product picker for restock:{productId}
        var qCard = new Card { Padding = new Padding(14, 12, 14, 12) };
        var qLayout = Theme.Layout(1, 9);
        Theme.Rows(qLayout, 34, 44, 44, 44, 44, 44, 60, 44, -100);
        qLayout.Controls.Add(SectionTitle(Pick("اسأل مساعد ستوكورا", "Stokora Asistan'a sor", "Ask Stokora Advisor")), 0, 0);

        var productPick = EditDialog.Choices(activeProducts);
        productPick.Name = "AdvisorProductPicker";
        productPick.Dock = DockStyle.Top;
        if (_lastForecastProduct.HasValue && activeProducts.FirstOrDefault(p => p.Id == _lastForecastProduct) is { } last)
            productPick.SelectedItem = last;
        else if (_isDemo && activeProducts.FirstOrDefault(p => p.Sku == "KHV-001") is { } demo)
            productPick.SelectedItem = demo;
        else if (activeProducts.Length > 0)
            productPick.SelectedIndex = 0;

        // RIGHT: Answer card + Contextual StockChart
        var rightSplit = Theme.Layout(1, 3);
        Theme.Rows(rightSplit, -52, 12, -48);

        var answerCard = new Card { Padding = new Padding(18, 14, 18, 14) };
        var aRows = Theme.Layout(1, 5);
        Theme.Rows(aRows, 34, 30, -100, 48, 48);

        var answerHeader = Theme.Label(Pick("اختر سؤالاً من القائمة لعرض التحليل المباشر.", "Analizi görmek için bir soru seçin.", "Choose a question to inspect live store insights."), 11.5f, true, ThemeTokens.TextPrimary);
        answerHeader.Dock = DockStyle.Fill;
        answerHeader.TextAlign = ContentAlignment.MiddleLeft;
        aRows.Controls.Add(answerHeader, 0, 0);

        var badgeHost = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.Surface, Margin = Padding.Empty };
        var restrictedBadge = new Badge(RestrictedSectionNotice, Theme.Amber, Theme.AmberTint)
        {
            Name = "AdvisorRestrictedBadge",
            Dock = Desktop.Appearance.Arabic ? DockStyle.Right : DockStyle.Left,
            Width = 380,
            Height = 26,
            Visible = false
        };
        badgeHost.Controls.Add(restrictedBadge);
        aRows.Controls.Add(badgeHost, 0, 1);

        var answerBody = new Label
        {
            Name = "AdvisorAnswerText",
            Dock = DockStyle.Fill,
            AutoSize = false,
            UseMnemonic = false,
            Font = Typography.Get(10.25f, false),
            ForeColor = ThemeTokens.TextPrimary,
            BackColor = ThemeTokens.Surface,
            Text = ""
        };
        aRows.Controls.Add(answerBody, 0, 2);

        var formulaBox = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.SurfaceSubtle, Padding = new Padding(10, 6, 10, 6), Margin = new Padding(0, 4, 0, 2) };
        var formulaLbl = Theme.Label("", 8.5f, false, ThemeTokens.Accent);
        formulaLbl.Name = "AdvisorFormulaText";
        formulaLbl.Dock = DockStyle.Fill;
        formulaLbl.AutoSize = false;
        formulaBox.Controls.Add(formulaLbl);
        aRows.Controls.Add(formulaBox, 0, 3);

        var limitBox = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.SurfaceSubtle, Padding = new Padding(10, 6, 10, 6), Margin = new Padding(0, 2, 0, 0) };
        var limitLbl = Theme.Label("", 8.25f, false, ThemeTokens.TextMuted);
        limitLbl.Name = "AdvisorLimitationsText";
        limitLbl.Dock = DockStyle.Fill;
        limitLbl.AutoSize = false;
        limitBox.Controls.Add(limitLbl);
        aRows.Controls.Add(limitBox, 0, 4);
        answerCard.Controls.Add(aRows);
        rightSplit.Controls.Add(answerCard, 0, 0);

        var chartCard = new Card { Padding = new Padding(16, 10, 16, 10) };
        var cRows = Theme.Layout(1, 2);
        Theme.Rows(cRows, 30, -100);
        cRows.Controls.Add(SectionTitle(Pick("التصوّر البياني المرتبط بالإجابة", "Yanıta bağlı grafik", "Contextual chart"), out var chartTitleLabel), 0, 0);
        var chart = new StockChart { Name = "AdvisorChart", AccessibleName = Pick("رسم بياني للمساعد الذكي", "Asistan grafiği", "Advisor chart") };
        cRows.Controls.Add(chart, 0, 1);
        chartCard.Controls.Add(cRows);
        rightSplit.Controls.Add(chartCard, 0, 2);
        split.Controls.Add(rightSplit, 2, 0);

        var activeSeq = 0;
        var qButtons = new Dictionary<string, StoreCommand>();

        async Task AskAsync(string questionKey)
        {
            var seq = ++activeSeq;
            foreach (var (k, b) in qButtons)
            {
                var selected = k == questionKey || (k == "restock" && questionKey.StartsWith("restock:", StringComparison.OrdinalIgnoreCase));
                b.Kind = selected ? "primary" : "secondary";
            }

            answerHeader.Text = AdvisorQuestionLabel(questionKey);
            answerBody.Text = Pick("جارٍ تحليل بيانات المتجر...", "Mağaza verileri analiz ediliyor...", "Analyzing store data...");
            formulaLbl.Text = "";
            limitLbl.Text = "";
            restrictedBadge.Visible = false;
            chart.Set([], []);

            try
            {
                var answer = await _services.Advisor.AskAsync(questionKey);
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;

                answerBody.Text = answer.AnswerText;
                answerBody.ForeColor = answer.RestrictedByPermissions ? ThemeTokens.Amber : ThemeTokens.TextPrimary;
                formulaLbl.Text = string.IsNullOrWhiteSpace(answer.FormulaUsed)
                    ? ""
                    : Pick("المعادلة: ", "Formül: ", "Formula: ") + answer.FormulaUsed;
                limitLbl.Text = string.IsNullOrWhiteSpace(answer.LimitationsNote)
                    ? ""
                    : Pick("حدود التوصية: ", "Kısıtlar: ", "Limitations: ") + answer.LimitationsNote;
                restrictedBadge.Visible = answer.RestrictedByPermissions;

                if (answer.RestrictedByPermissions)
                {
                    chartTitleLabel.Text = Pick("هذه البيانات محجوبة حسب صلاحيات دورك", "Bu veriler rolünüz için gizli", "Data restricted for your role");
                    chart.Set([], []);
                    return;
                }

                await RenderContextChartAsync(questionKey, seq);
            }
            catch (UnauthorizedAccessException)
            {
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                answerBody.Text = RestrictedSectionNotice;
                answerBody.ForeColor = ThemeTokens.Amber;
                restrictedBadge.Visible = true;
                chartTitleLabel.Text = Pick("هذه البيانات محجوبة حسب صلاحيات دورك", "Bu veriler rolünüz için gizli", "Data restricted for your role");
                chart.Set([], []);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("advisor-ask", ex);
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                answerBody.Text = Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin.");
                answerBody.ForeColor = ThemeTokens.Rose;
            }
        }

        async Task RenderContextChartAsync(string key, int seq)
        {
            var today = _store.Today;
            if (key == "low_stock")
            {
                var page = await _services.Catalog.QueryAsync(new ProductQuery(LowOnly: true, IncludeArchived: false, SortBy: "Balance", Descending: false, PageSize: 8));
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                var items = page.Items;
                chartTitleLabel.Text = Pick("الأصناف الناقصة مقابل الحد الأدنى", "Düşük stok vs alt sınır", "Low stock vs minimum limit");
                chart.Set(items.Select(p => ShortName(SampleName(p.Name))).ToArray(),
                    [new PlotSeries(Words.Get("STOK"), Theme.Amber, items.Select(p => (float?)p.Balance).ToArray()),
                     new PlotSeries(Words.Get("Alt sınır"), Theme.Primary, items.Select(p => (float?)p.LowLimit).ToArray())], bars: true);
            }
            else if (key == "dead_stock" && canInventoryOrFinancial)
            {
                var page = await _services.Catalog.QueryAsync(new ProductQuery(DeadStockOnly: true, IncludeArchived: false, SortBy: "Balance", Descending: true, PageSize: 8));
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                var items = page.Items;
                chartTitleLabel.Text = Pick("الرصيد المتبقي للأصناف الراكدة", "Durgun ürün stokları", "Dead stock balances");
                chart.Set(items.Select(p => ShortName(SampleName(p.Name))).ToArray(),
                    [new PlotSeries(Words.Get("STOK"), Theme.Amber, items.Select(p => (float?)p.Balance).ToArray())], bars: true);
            }
            else if (key == "top_sellers" && canFinancial)
            {
                // Use DashboardService's net top-sellers (already adjusted for returns), never raw InventoryStore movements.
                var dash = await _services.Dashboard.GetSummaryAsync(ChartRange.Daily);
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                var sales = dash.BestSellersAndAlerts
                    .Where(x => x.SoldUnits7d > 0)
                    .OrderByDescending(x => x.SoldUnits7d)
                    .Take(8)
                    .ToArray();
                chartTitleLabel.Text = Pick("الأكثر مبيعاً بعد المرتجعات (آخر 7 أيام)", "İade sonrası en çok satanlar (son 7 gün)", "Net top sellers (last 7 days)");
                chart.Set(sales.Select(x => ShortName(SampleName(x.Name))).ToArray(),
                    [new PlotSeries(Pick("الوحدات المباعة", "Satılan adet", "Net units sold"), Theme.Teal, sales.Select(x => (float?)x.SoldUnits7d).ToArray())], bars: true);
            }
            else if (key == "stock_value" && canFinancialAndCost)
            {
                var items = await PageNavigator.AllAsync(n => _services.Catalog.QueryAsync(new ProductQuery(PageNumber: n, PageSize: 250)));
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                var byCat = items
                    .GroupBy(p => p.CategoryName)
                    .Select(g => (Name: SampleName(g.Key), Value: g.Sum(p => (p.WeightedCost ?? 0m) * p.Balance)))
                    .OrderByDescending(x => x.Value)
                    .Take(8)
                    .ToArray();
                chartTitleLabel.Text = Pick($"قيمة المخزون حسب الفئة ({symbol})", $"Kategoriye göre stok değeri ({symbol})", $"Stock value by category ({symbol})");
                chart.Set(byCat.Select(x => ShortName(x.Name)).ToArray(),
                    [new PlotSeries(symbol, Theme.Primary, byCat.Select(x => (float?)x.Value).ToArray())], bars: true);
            }
            else if (key == "profit" && canFinancialAndCost)
            {
                var pl = await _services.Finance.GetProfitLossAsync(today.AddDays(-6), today);
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                chartTitleLabel.Text = Pick($"ملخص الأرباح والخسائر — آخر 7 أيام ({symbol})", $"Kâr/Zarar özeti — son 7 gün ({symbol})", $"P&L summary — last 7 days ({symbol})");
                chart.Set(
                    [Pick("صافي المبيعات", "Net satış", "Net sales"),
                     Pick("التكلفة", "Maliyet", "COGS"),
                     Pick("مجمل الربح", "Brüt kâr", "Gross"),
                     Pick("المصاريف", "Gider", "Expenses"),
                     Pick("صافي الربح", "Net kâr", "Net")],
                    [new PlotSeries(symbol, Theme.Teal, [(float?)pl.NetSales, (float?)(pl.TotalCogs ?? 0m), (float?)(pl.GrossProfit ?? 0m), (float?)pl.OperatingExpenses, (float?)(pl.NetProfit ?? 0m)])],
                    bars: true);
            }
            else if (key.StartsWith("restock:", StringComparison.OrdinalIgnoreCase) && canInventoryOrFinancial && int.TryParse(key["restock:".Length..], out var pid))
            {
                var fc = await _services.Advisor.ComputeProductForecastAsync(pid);
                if (_screenGeneration != generation || IsDisposed || seq != activeSeq) return;
                chartTitleLabel.Text = Pick($"توقع الطلب — {SampleName(fc.ProductName)}", $"Talep tahmini — {SampleName(fc.ProductName)}", $"Demand forecast — {SampleName(fc.ProductName)}");
                var pts = fc.Points;
                var sep = pts.TakeWhile(p => p.HistoricalDemand.HasValue).Count();
                chart.Set(
                    pts.Select(p => p.Day.ToString("dd/MM", Locale)).ToArray(),
                    [new PlotSeries(Words.Get("Gerçek satış"), Theme.Teal, pts.Select(p => (float?)p.HistoricalDemand).ToArray()),
                     new PlotSeries(Words.Get("Tahmin"), Theme.Primary, pts.Select(p => (float?)p.PredictedDemand).ToArray(), Dashed: true)],
                    separateAt: fc.HasEnoughHistory && sep > 0 ? sep : -1);
            }
            else
            {
                chartTitleLabel.Text = Pick("هذه البيانات محجوبة حسب صلاحيات دورك", "Bu veriler rolünüz için gizli", "Data restricted for your role");
                chart.Set([], []);
            }
        }

        StoreCommand AddQ(int row, string key, string icon, bool locked = false)
        {
            var label = AdvisorQuestionLabel(key) + (locked ? " 🔒" : "");
            var btn = new StoreCommand(label, 240, icon, "secondary")
            {
                Name = key.StartsWith("restock:", StringComparison.Ordinal) ? "AdvisorQ_restock" : $"AdvisorQ_{key}",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 4)
            };
            if (locked) btn.ToolTip = RestrictedSectionNotice;
            var mapKey = key.StartsWith("restock:", StringComparison.Ordinal) ? "restock" : key;
            qButtons[mapKey] = btn;
            btn.Click += async (_, _) =>
            {
                if (mapKey == "restock")
                {
                    if (productPick.SelectedItem is not ProductView selected) return;
                    _lastForecastProduct = selected.Id;
                    await AskAsync($"restock:{selected.Id}");
                }
                else
                {
                    await AskAsync(key);
                }
            };
            qLayout.Controls.Add(btn, 0, row);
            return btn;
        }

        AddQ(1, "low_stock", "alert");
        AddQ(2, "dead_stock", "box", locked: !canInventoryOrFinancial);
        AddQ(3, "top_sellers", "trend", locked: !canFinancial);
        AddQ(4, "stock_value", "stack", locked: !canFinancialAndCost);
        AddQ(5, "profit", "wallet", locked: !canFinancialAndCost);

        var prodLblWrap = Theme.Layout(1, 2);
        prodLblWrap.Margin = new Padding(0, 6, 0, 2);
        Theme.Rows(prodLblWrap, 20, -100);
        prodLblWrap.Controls.Add(Theme.Label(Pick("اختر صنفاً لحساب كمية الشراء:", "Ürün seçin (alım önerisi):", "Pick product for restock:"), 8f, true, ThemeTokens.TextMuted), 0, 0);
        prodLblWrap.Controls.Add(productPick, 0, 1);
        qLayout.Controls.Add(prodLblWrap, 0, 6);

        var restockBtn = AddQ(7, "restock:0", "spark", locked: !canInventoryOrFinancial);
        restockBtn.Enabled = activeProducts.Length > 0;

        qCard.Controls.Add(qLayout);
        split.Controls.Add(qCard, 0, 0);

        BeginInvoke(new Action(async () =>
        {
            if (_screenGeneration != generation || IsDisposed) return;
            await AskAsync("low_stock");
        }));

        return split;
    }

    private static string ShortName(string name) => name.Length > 14 ? name[..13] + "…" : name;

    private Control DemandForecastTab(int generation)
    {
        var root = Theme.Layout(1, 6);
        Theme.Rows(root, 61, 12, 108, 13, -100, 4);
        Theme.Columns(root, -100);

        var filter = new Card { Padding = new Padding(14, 10, 12, 8) };
        var filterRow = Theme.Layout(4, 1);
        Theme.Columns(filterRow, 65, -100, 172, 176);
        var prompt = Theme.Label(Words.Get("Ürün"), 10, true);
        prompt.Anchor = AnchorStyles.Left;
        filterRow.Controls.Add(prompt, 0, 0);
        var activeProducts = _products.Where(item => !item.Archived).OrderBy(item => item.Sku).ToArray();
        var product = EditDialog.Choices(activeProducts);
        product.AccessibleName = Words.Get("Tahmin ürünü");
        product.Dock = DockStyle.Top;
        if (_lastForecastProduct.HasValue && activeProducts.FirstOrDefault(item => item.Id == _lastForecastProduct) is { } last)
            product.SelectedItem = last;
        if (!_lastForecastProduct.HasValue && _isDemo && activeProducts.FirstOrDefault(item => item.Sku == "KHV-001") is { } sample)
            product.SelectedItem = sample;
        filterRow.Controls.Add(product, 1, 0);
        var calculate = new StoreCommand(Words.Get("Tahmini hesapla"), 171, "spark", "primary");
        var validate = new StoreCommand(Words.Get("Modeli değerlendir"), 162);
        filterRow.Controls.Add(calculate, 3, 0);
        filterRow.Controls.Add(validate, 2, 0);
        filter.Controls.Add(filterRow);
        root.Controls.Add(filter, 0, 0);

        var metric = Theme.Layout(7, 1);
        Theme.Columns(metric, -25, 12, -25, 12, -25, 12, -25);
        root.Controls.Add(metric, 0, 2);

        var plot = new Card { Padding = new Padding(18, 10, 18, 8) };
        var plotRows = Theme.Layout(1, 4);
        Theme.Rows(plotRows, 34, 25, -100, 59);
        plotRows.Controls.Add(SectionTitle(Words.Get("Satış ve tahmin")), 0, 0);
        var legend = Theme.Flow();
        legend.Controls.Add(Legend(Words.Get("Gerçek satış"), Theme.Teal));
        legend.Controls.Add(Legend(Words.Get("Tahmin"), Theme.Primary));
        plotRows.Controls.Add(legend, 0, 1);
        var chart = new StockChart { AccessibleName = Words.Get("Günlük satış ve tahmin grafiği") };
        plotRows.Controls.Add(chart, 0, 2);
        var hint = Theme.Label("", 10, true, Theme.Teal);
        hint.Dock = DockStyle.Fill;
        hint.AutoSize = false;
        plotRows.Controls.Add(hint, 0, 3);
        plot.Controls.Add(plotRows);
        var panels = Theme.Layout(3, 1);
        Theme.Columns(panels, -65, 13, -35);
        panels.Controls.Add(plot, 0, 0);
        root.Controls.Add(panels, 0, 4);

        var tableCard = new Card { Padding = new Padding(18, 10, 18, 8) };
        var tableLayout = Theme.Layout(1, 2);
        Theme.Rows(tableLayout, 33, -100);
        tableLayout.Controls.Add(SectionTitle(Words.Get("7 günlük tahmin detayları")), 0, 0);
        var grid = Table(compact: true);
        grid.AccessibleName = Words.Get("Günlük talep tahminleri tablosu");
        Column(grid, "day", Words.Get("TAHMİN TARİHİ"), 55);
        Column(grid, "units", Words.Get("BEKLENEN ADET"), 45);
        var details = WithEmpty(grid, 0, Words.Get("Bir ürün seçip tahmini hesaplayın."));
        tableLayout.Controls.Add(details, 0, 1);
        tableCard.Controls.Add(tableLayout);
        panels.Controls.Add(tableCard, 2, 0);

        IReadOnlyList<DailyDemand>? currentHistory = null;
        var busy = false;
        var store = _store;
        calculate.Name = "CalculateForecast";
        calculate.Click += async (_, _) => await Estimate();
        validate.Click += async (_, _) => await Evaluate();
        product.SelectedIndexChanged += (_, _) => Reset();
        Reset();
        if (_isDemo && activeProducts.Length > 0)
            BeginInvoke(new Action(() => { if (_screenGeneration == generation && !IsDisposed) calculate.PerformClick(); }));
        return root;

        void DrawMetrics(ProductView? selected, DemandForecastResultDto? result)
        {
            ClearControls(metric);
            var predictedTotal = result is { HasEnoughHistory: true }
                ? result.Points.Where(p => p.PredictedDemand.HasValue).Sum(p => p.PredictedDemand!.Value)
                : (int?)null;
            Put(0, Words.Get("7 günlük talep"), predictedTotal.HasValue ? predictedTotal.Value.ToString("N0", Locale) : "—",
                result?.MeanAbsoluteError is decimal mae ? $"MAE: {mae:N2}" : Words.Get("Beklenen satış adedi"), "trend", Theme.Primary, Theme.VioletTint);
            Put(2, Words.Get("Mevcut stok"), selected is null ? "—" : Qty(selected.Balance), Words.Get("Satılabilir adet"), "box", Theme.Teal, Theme.TealTint);
            Put(4, Words.Get("Güvenlik stoku"), selected is null ? "—" : Qty(selected.SafetyStock), Words.Get("Tampon olarak ayrılan adet"), "stack", Theme.Amber, Theme.AmberTint);
            Put(6, Words.Get("Önerilen alım"), result is { HasEnoughHistory: true } ? Qty(result.SuggestedOrderQuantity) : "—",
                Words.Get("7 gün tedarik süresi"), "spark", Theme.Primary, Theme.VioletTint);
            void Put(int column, string label, string value, string note, string icon, Color tone, Color tint) =>
                metric.Controls.Add(new MetricCard(label, value, note, icon, tone, tint)
                { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = $"{label}, {value}. {note}." }, column, 0);
        }

        void Reset()
        {
            var selected = product.SelectedItem as ProductView;
            _lastForecastProduct = selected?.Id;
            currentHistory = null;
            DrawMetrics(selected, null);
            grid.ClearRows();
            chart.Set([], []);
            hint.Text = Words.Get("Satışta geçen son 42 kesintisiz gün gerekir. Boşluklar satış sıfırı olarak sayılmaz.");
            Empty(selected is null ? Words.Get("Tahmin için önce aktif bir ürün oluşturun.") : Words.Get("Bir ürün seçip tahmini hesaplayın."));
            calculate.Enabled = selected is not null && !busy;
            validate.Enabled = false;
        }

        void Empty(string message)
        {
            details.Controls.OfType<Label>().Single().Text = message;
            UpdateEmpty(details, grid);
        }

        async Task Estimate()
        {
            if (busy || product.SelectedItem is not ProductView selected) return;
            busy = true;
            product.Enabled = calculate.Enabled = validate.Enabled = false;
            hint.Text = Words.Get("Satış geçmişi okunuyor ve yerel model hesaplanıyor…");
            grid.ClearRows();
            Empty(Words.Get("Tahmin hesaplanıyor…"));
            try
            {
                var result = await _services.Advisor.ComputeProductForecastAsync(selected.Id);
                var today = store.Today;
                var history = await Task.Run(() => store.History(selected.Id, today.AddDays(-1)));
                if (_screenGeneration != generation || IsDisposed) return;
                currentHistory = history;
                DrawMetrics(selected, result);

                var pts = result.Points;
                var sep = pts.TakeWhile(p => p.HistoricalDemand.HasValue).Count();
                chart.Set(pts.Select(p => p.Day.ToString(Desktop.Appearance.Arabic ? "dd/MM" : "dd MMM", Locale)).ToArray(),
                [
                    new PlotSeries(Words.Get("Gerçek satış"), Theme.Teal, pts.Select(p => (float?)p.HistoricalDemand).ToArray()),
                    new PlotSeries(Words.Get("Tahmin"), Theme.Primary, pts.Select(p => (float?)p.PredictedDemand).ToArray(), Dashed: true)
                ], separateAt: result.HasEnoughHistory && sep > 0 ? sep : -1);

                var future = pts.Where(p => p.PredictedDemand.HasValue).ToArray();
                grid.LoadRows(future, day => [day.Day.ToDateTime(TimeOnly.MinValue), (double)day.PredictedDemand!.Value]);
                hint.Text = result.ExplanationText;
                Empty(Words.Get("Tahmin için yeterli veri yok."));
            }
            catch (UnauthorizedAccessException)
            {
                if (_screenGeneration != generation || IsDisposed) return;
                DrawMetrics(selected, null);
                chart.Set([], []);
                hint.Text = RestrictedSectionNotice;
                Empty(RestrictedSectionNotice);
            }
            catch (Exception exception)
            {
                Diagnostics.Write("forecast", exception);
                if (_screenGeneration != generation || IsDisposed) return;
                DrawMetrics(selected, null);
                chart.Set([], []);
                hint.Text = Words.Get("Tahmin hesaplanamadı. Biraz sonra yeniden deneyin.");
                Empty(Words.Get("Tahmin hesaplanamadı."));
            }
            finally
            {
                busy = false;
                if (_screenGeneration == generation && !IsDisposed)
                {
                    product.Enabled = calculate.Enabled = true;
                    validate.Enabled = currentHistory?.Count >= ForecastService.MinimumDays + 28;
                }
            }
        }

        async Task Evaluate()
        {
            if (busy || currentHistory is not { } history) return;
            busy = true;
            product.Enabled = calculate.Enabled = validate.Enabled = false;
            try
            {
                var evaluation = await Task.Run(() => new ForecastService(new SsaForecaster()).Evaluate(history));
                if (_screenGeneration != generation || IsDisposed) return;
                var message = evaluation is null ? Words.Get("Dört haftalık değerlendirme için yeterli güvenilir gün bulunamadı.") :
                    Words.Format("Ortalama mutlak hata (adet/gün)\nSSA: {0:N2}   •   7 günlük ortalama: {1:N2}\n\n", evaluation.SsaMae, evaluation.AverageMae) +
                    string.Join("\n", evaluation.Rounds.Select(item =>
                        Words.Format("{0:dd.MM.yyyy}   |   Eğitim: {1} gün   |   SSA: {2:N2}   |   Ortalama: {3:N2}", item.Start, item.TrainingCount, item.SsaMae, item.AverageMae)));
                XtraMessageBox.Show(this, message, Words.Get("Zaman sıralı model değerlendirmesi"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                Diagnostics.Write("evaluation", exception);
                if (_screenGeneration == generation && !IsDisposed) hint.Text = Words.Get("Model değerlendirmesi tamamlanamadı.");
            }
            finally
            {
                busy = false;
                if (_screenGeneration == generation && !IsDisposed)
                    product.Enabled = calculate.Enabled = validate.Enabled = true;
            }
        }
    }
}
