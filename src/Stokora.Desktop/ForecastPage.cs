using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Forecast(int generation)
    {
        var root = PageLayout(77, 59, 14, 107, 14, -65, 14, -35);
        root.Controls.Add(Heading("Talep Tahmini", "Son satışlardan 7 günlük talebi ve önerilen alım miktarını hesaplayın."), 0, 0);
        var filter = new Card { Padding = new Padding(14, 10, 12, 8) };
        var filterRow = Theme.Layout(4, 1);
        Theme.Columns(filterRow, 65, -100, 172, 176);
        var prompt = Theme.Label("Ürün", 10, true);
        prompt.Anchor = AnchorStyles.Left;
        filterRow.Controls.Add(prompt, 0, 0);
        var activeProducts = _products.Where(item => !item.Archived).OrderBy(item => item.Sku).ToArray();
        var product = EditDialog.Select(activeProducts);
        product.AccessibleName = "Tahmin ürünü";
        product.Dock = DockStyle.Top;
        if (_lastForecastProduct.HasValue && activeProducts.FirstOrDefault(item => item.Id == _lastForecastProduct) is { } last)
            product.SelectedItem = last;
        filterRow.Controls.Add(product, 1, 0);
        var calculate = new ActionButton("Tahmini hesapla", 171, "spark", "primary");
        var validate = new ActionButton("Modeli değerlendir", 162);
        filterRow.Controls.Add(calculate, 3, 0);
        filterRow.Controls.Add(validate, 2, 0);
        filter.Controls.Add(filterRow);
        root.Controls.Add(filter, 0, 1);

        var metric = Theme.Layout(7, 1);
        Theme.Columns(metric, -25, 12, -25, 12, -25, 12, -25);
        root.Controls.Add(metric, 0, 3);
        var plot = new Card();
        var plotRows = Theme.Layout(1, 4);
        Theme.Rows(plotRows, 35, 23, -100, 23);
        plotRows.Controls.Add(SectionTitle("Satış ve tahmin"), 0, 0);
        var legend = Theme.Flow();
        legend.Controls.Add(Legend("Gerçek satış", Theme.Teal));
        legend.Controls.Add(Legend("ML.NET SSA", Theme.Primary));
        plotRows.Controls.Add(legend, 0, 1);
        var chart = new StockChart { AccessibleName = "Günlük satış ve tahmin grafiği" };
        plotRows.Controls.Add(chart, 0, 2);
        var hint = Theme.Label("", 8.5f, color: Theme.Muted);
        plotRows.Controls.Add(hint, 0, 3);
        plot.Controls.Add(plotRows);
        root.Controls.Add(plot, 0, 5);

        var tableCard = new Card();
        var tableLayout = Theme.Layout(1, 2);
        Theme.Rows(tableLayout, 33, -100);
        tableLayout.Controls.Add(SectionTitle("7 günlük tahmin detayları"), 0, 0);
        var grid = Table(compact: true);
        grid.AccessibleName = "Günlük talep tahminleri tablosu";
        Column(grid, "day", "TAHMİN TARİHİ", 55);
        Column(grid, "units", "BEKLENEN ADET", 45);
        grid.Columns["day"]!.ValueType = typeof(DateOnly);
        grid.Columns["day"]!.DefaultCellStyle.Format = "dd MMMM, dddd";
        grid.Columns["units"]!.ValueType = typeof(double);
        grid.Columns["units"]!.DefaultCellStyle.Format = "N1";
        var details = WithEmpty(grid, 0, "Bir ürün seçip tahmini hesaplayın.");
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
        return root;

        void DrawMetrics(ProductView? selected, ForecastResult? result)
        {
            ClearControls(metric);
            Put(0, "7 günlük talep", result is { Available: true } ? result.Demand.ToString("N1", Turkish) : "—",
                "Beklenen satış adedi", "trend", Theme.Primary, Theme.VioletTint);
            Put(2, "Mevcut stok", selected is null ? "—" : Qty(selected.Balance), "Satılabilir adet", "box", Theme.Teal, Theme.TealTint);
            Put(4, "Güvenlik stoku", selected is null ? "—" : Qty(selected.SafetyStock), "Tampon olarak ayrılan adet", "stack", Theme.Amber, Theme.AmberTint);
            Put(6, "Önerilen alım", result is { Available: true } ? Qty(result.Suggested) : "—",
                "7 gün tedarik süresi", "spark", Theme.Primary, Theme.VioletTint);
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
            hint.Text = "Satışta geçen son 42 kesintisiz gün gerekir. Boşluklar satış sıfırı olarak sayılmaz.";
            Empty(selected is null ? "Tahmin için önce aktif bir ürün oluşturun." : "Bir ürün seçip tahmini hesaplayın.");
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
            hint.Text = "Satış geçmişi okunuyor ve yerel model hesaplanıyor…";
            grid.Rows.Clear();
            Empty("Tahmin hesaplanıyor…");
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
                chart.Set(past.Concat(result.Future).Select(item => item.Day.ToString("dd MMM", Turkish)).ToArray(),
                [
                    new PlotSeries("Gerçek satış", Theme.Teal, historyValues),
                    new PlotSeries("Tahmin", Theme.Primary, futureValues, Dashed: true)
                ], separateAt: result.Available ? past.Length : -1);
                foreach (var day in result.Future) grid.Rows.Add(day.Day, (double)day.Units!.Value);
                grid.ClearSelection();
                hint.Text = result.Available
                    ? $"{result.TrainingDays} güvenilir gün   •   Son tamamlanan gün {today.AddDays(-1):dd.MM.yyyy}   •   Alım kararı kullanıcıya aittir."
                    : $"{result.TrainingDays} güvenilir gün var. En az {ForecastService.MinimumDays} kesintisiz gün gerekir.";
                Empty("Tahmin için yeterli veri yok.");
            }
            catch (Exception exception)
            {
                Diagnostics.Write("forecast", exception);
                if (_screenGeneration != generation || IsDisposed) return;
                DrawMetrics(selected, null);
                chart.Set([], []);
                hint.Text = "Tahmin hesaplanamadı. Biraz sonra yeniden deneyin.";
                Empty("Tahmin hesaplanamadı.");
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
                var message = evaluation is null ? "Dört haftalık değerlendirme için yeterli güvenilir gün bulunamadı." :
                    $"Ortalama mutlak hata (adet/gün)\nSSA: {evaluation.SsaMae:N2}   •   7 günlük ortalama: {evaluation.AverageMae:N2}\n\n" +
                    string.Join("\n", evaluation.Rounds.Select(item =>
                        $"{item.Start:dd.MM.yyyy}   |   Eğitim: {item.TrainingCount} gün   |   SSA: {item.SsaMae:N2}   |   Ortalama: {item.AverageMae:N2}"));
                MessageBox.Show(this, message, "Zaman sıralı model değerlendirmesi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                Diagnostics.Write("evaluation", exception);
                if (_screenGeneration == generation && !IsDisposed) hint.Text = "Model değerlendirmesi tamamlanamadı.";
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
