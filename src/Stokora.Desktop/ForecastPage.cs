using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Forecast(int generation)
    {
        var root = PageLayout(77, 59, 14, 105, 12, -62, 12, -38);
        root.Controls.Add(Heading(Words.Get("Talep Tahmini"), Words.Get("Gelecek hafta kaç adet almalıyım?")), 0, 0);
        var filter = new Card { Padding = new Padding(14, 10, 12, 8) };
        var filterRow = Theme.Layout(4, 1);
        Theme.Columns(filterRow, 65, -100, 172, 176);
        var prompt = Theme.Label(Words.Get("Ürün"), 10, true);
        prompt.Anchor = AnchorStyles.Left;
        filterRow.Controls.Add(prompt, 0, 0);
        var activeProducts = _products.Where(item => !item.Archived).OrderBy(item => item.Sku).ToArray();
        var product = EditDialog.Select(activeProducts);
        product.AccessibleName = Words.Get("Tahmin ürünü");
        product.Dock = DockStyle.Top;
        if (_lastForecastProduct.HasValue && activeProducts.FirstOrDefault(item => item.Id == _lastForecastProduct) is { } last)
            product.SelectedItem = last;
        if (!_lastForecastProduct.HasValue && _isDemo && activeProducts.FirstOrDefault(item => item.Sku == "KHV-001") is { } sample)
            product.SelectedItem = sample;
        filterRow.Controls.Add(product, 1, 0);
        var calculate = new ActionButton(Words.Get("Tahmini hesapla"), 171, "spark", "primary");
        var validate = new ActionButton(Words.Get("Modeli değerlendir"), 162);
        filterRow.Controls.Add(calculate, 3, 0);
        filterRow.Controls.Add(validate, 2, 0);
        filter.Controls.Add(filterRow);
        root.Controls.Add(filter, 0, 1);

        var metric = Theme.Layout(7, 1);
        Theme.Columns(metric, -25, 12, -25, 12, -25, 12, -25);
        root.Controls.Add(metric, 0, 3);
        var plot = new Card { Padding = new Padding(18, 10, 18, 8) };
        var plotRows = Theme.Layout(1, 4);
        Theme.Rows(plotRows, 30, 23, -100, 42);
        plotRows.Controls.Add(SectionTitle(Words.Get("Satış ve tahmin")), 0, 0);
        var legend = Theme.Flow();
        legend.Controls.Add(Legend(Words.Get("Gerçek satış"), Theme.Teal));
        legend.Controls.Add(Legend(Words.Get("ML.NET SSA"), Theme.Primary));
        plotRows.Controls.Add(legend, 0, 1);
        var chart = new StockChart { AccessibleName = Words.Get("Günlük satış ve tahmin grafiği") };
        plotRows.Controls.Add(chart, 0, 2);
        var hint = Theme.Label("", 10, true, Theme.Teal);
        hint.Dock = DockStyle.Fill;
        hint.AutoSize = false;
        plotRows.Controls.Add(hint, 0, 3);
        plot.Controls.Add(plotRows);
        root.Controls.Add(plot, 0, 5);

        var tableCard = new Card { Padding = new Padding(18, 10, 18, 8) };
        var tableLayout = Theme.Layout(1, 2);
        Theme.Rows(tableLayout, 33, -100);
        tableLayout.Controls.Add(SectionTitle(Words.Get("7 günlük tahmin detayları")), 0, 0);
        var grid = Table(compact: true);
        grid.AccessibleName = Words.Get("Günlük talep tahminleri tablosu");
        Column(grid, "day", Words.Get("TAHMİN TARİHİ"), 55);
        Column(grid, "units", Words.Get("BEKLENEN ADET"), 45);
        grid.Columns["day"]!.ValueType = typeof(DateOnly);
        grid.Columns["day"]!.DefaultCellStyle.Format = "dd MMMM, dddd";
        grid.Columns["units"]!.ValueType = typeof(double);
        grid.Columns["units"]!.DefaultCellStyle.Format = "N1";
        var details = WithEmpty(grid, 0, Words.Get("Bir ürün seçip tahmini hesaplayın."));
        tableLayout.Controls.Add(details, 0, 1);
        tableCard.Controls.Add(tableLayout);
        root.Controls.Add(tableCard, 0, 7);

        IReadOnlyList<DailyDemand>? currentHistory = null;
        var busy = false;
        var store = _store;
        calculate.Click += async (_, _) => await Estimate();
        validate.Click += async (_, _) => await Evaluate();
        product.SelectedIndexChanged += (_, _) => Reset();
        Reset();
        if (_askAssistant)
        {
            _askAssistant = false;
            BeginInvoke(new Action(() => { if (_screenGeneration == generation && !IsDisposed) calculate.PerformClick(); }));
        }
        return root;

        void DrawMetrics(ProductView? selected, ForecastResult? result)
        {
            ClearControls(metric);
            Put(0, Words.Get("7 günlük talep"), result is { Available: true } ? result.Demand.ToString("N1", Locale) : "—",
                Words.Get("Beklenen satış adedi"), "trend", Theme.Primary, Theme.VioletTint);
            Put(2, Words.Get("Mevcut stok"), selected is null ? "—" : Qty(selected.Balance), Words.Get("Satılabilir adet"), "box", Theme.Teal, Theme.TealTint);
            Put(4, Words.Get("Güvenlik stoku"), selected is null ? "—" : Qty(selected.SafetyStock), Words.Get("Tampon olarak ayrılan adet"), "stack", Theme.Amber, Theme.AmberTint);
            Put(6, Words.Get("Önerilen alım"), result is { Available: true } ? Qty(result.Suggested) : "—",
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
            grid.Rows.Clear();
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
            grid.Rows.Clear();
            Empty(Words.Get("Tahmin hesaplanıyor…"));
            try
            {
                var today = store.Today;
                var reply = await Task.Run(() =>
                {
                    var history = store.History(selected.Id, today.AddDays(-1));
                    return (History: history, Estimate: new ForecastService(new SsaForecaster())
                        .Get(history, today, selected.SafetyStock, selected.Balance));
                });
                if (_screenGeneration != generation || IsDisposed) return;
                currentHistory = reply.History;
                var result = reply.Estimate;
                DrawMetrics(selected, result);
                var past = result.History.TakeLast(23).ToArray();
                var historyValues = past.Select(item => item.Units).Concat(Enumerable.Repeat<float?>(null, result.Future.Count)).ToArray();
                var futureValues = Enumerable.Repeat<float?>(null, past.Length).Concat(result.Future.Select(item => item.Units)).ToArray();
                if (past.Length > 0 && result.Available) futureValues[past.Length - 1] = past[^1].Units;
                chart.Set(past.Concat(result.Future).Select(item => item.Day.ToString(Appearance.Arabic ? "dd/MM" : "dd MMM", Locale)).ToArray(),
                [
                    new PlotSeries(Words.Get("Gerçek satış"), Theme.Teal, historyValues),
                    new PlotSeries(Words.Get("Tahmin"), Theme.Primary, futureValues, Dashed: true)
                ], separateAt: result.Available ? past.Length : -1);
                foreach (var day in result.Future) grid.Rows.Add(day.Day, (double)day.Units!.Value);
                grid.ClearSelection();
                hint.Text = result.Available
                    ? Words.Format("{0} için tahmini talep {1:N1} adet. Stok {2:N0}, güvenlik stoku {3:N0}. Önerilen alım {4:N0} adet.", selected.Name, result.Demand, selected.Balance, selected.SafetyStock, result.Suggested)
                    : Words.Format("{0} güvenilir gün var. En az {1} kesintisiz gün gerekir.", result.TrainingDays, ForecastService.MinimumDays);
                Empty(Words.Get("Tahmin için yeterli veri yok."));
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
                MessageBox.Show(this, message, Words.Get("Zaman sıralı model değerlendirmesi"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
