using DevExpress.XtraEditors;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control FinancePage(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canExpenses = Permissions.CanManageExpenses;
        var today = _store.Today;

        var topActions = new List<Control>();
        StoreCommand? addExpBtn = null;
        if (canExpenses)
        {
            addExpBtn = Button(Pick("إضافة مصروف", "Gider ekle", "Add expense"), 148, "plus", () => { }, "primary");
            topActions.Add(addExpBtn);
        }

        var root = PageLayout(88, 52, 108, 12, -100);
        root.Controls.Add(new WorkspaceBanner(PageFinance, Pick(
            "صافي المبيعات، تكلفة البضاعة، مجمل الربح، المصاريف التشغيلية، وصافي الربح",
            "Net satış, maliyet, brüt kâr, işletme giderleri ve net kâr",
            "Net sales, COGS, gross profit, operating expenses, and net profit"), false, [.. topActions]), 0, 0);

        // Date range & presets
        var filterCard = new Card { Padding = new Padding(12, 8, 12, 8) };
        var fRow = Theme.Layout(5, 1);
        Theme.Columns(fRow, 70, 136, 70, 136, -100);
        var fromPick = new DateEdit { DateTime = today.AddDays(-29).ToDateTime(TimeOnly.MinValue), Dock = DockStyle.Top, Height = 32 };
        var toPick = new DateEdit { DateTime = today.ToDateTime(TimeOnly.MinValue), Dock = DockStyle.Top, Height = 32 };
        foreach (var d in new[] { fromPick, toPick })
        {
            d.Properties.AutoHeight = false;
            d.Properties.MaxValue = today.ToDateTime(TimeOnly.MinValue);
            d.Properties.ShowClear = false;
            d.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
            d.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
            d.Properties.Appearance.ForeColor = Theme.Ink;
            d.Properties.Appearance.Options.UseBackColor = true;
            d.Properties.Appearance.Options.UseForeColor = true;
        }
        var presets = Theme.Flow(reverse: true);
        void SetPreset(DateOnly f, DateOnly t)
        {
            fromPick.DateTime = f.ToDateTime(TimeOnly.MinValue);
            toPick.DateTime = t.ToDateTime(TimeOnly.MinValue);
        }
        var pToday = Button(Pick("اليوم", "Bugün", "Today"), 82, "", () => SetPreset(today, today));
        var p7 = Button(Pick("7 أيام", "7 gün", "7 days"), 82, "", () => SetPreset(today.AddDays(-6), today));
        var pMonth = Button(Pick("هذا الشهر", "Bu ay", "This month"), 102, "", () => SetPreset(new DateOnly(today.Year, today.Month, 1), today));
        var p30 = Button(Pick("30 يوم", "30 gün", "30 days"), 84, "", () => SetPreset(today.AddDays(-29), today));
        pToday.Height = p7.Height = pMonth.Height = p30.Height = 32;
        presets.Controls.AddRange([p30, pMonth, p7, pToday]);

        fRow.Controls.Add(Theme.Label(Words.Get("Başlangıç"), 9f, true, ThemeTokens.TextMuted), 0, 0);
        fRow.Controls.Add(fromPick, 1, 0);
        fRow.Controls.Add(Theme.Label(Words.Get("Bitiş"), 9f, true, ThemeTokens.TextMuted), 2, 0);
        fRow.Controls.Add(toPick, 3, 0);
        fRow.Controls.Add(presets, 4, 0);
        filterCard.Controls.Add(fRow);
        root.Controls.Add(filterCard, 0, 1);

        // 5 KPI cards host
        var metrics = Theme.Layout(9, 1);
        Theme.Columns(metrics, -20, 10, -20, 10, -20, 10, -20, 10, -20);
        root.Controls.Add(metrics, 0, 2);

        // Bottom split: Chart + Expenses grid
        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -46, 12, -54);

        var chartCard = new Card();
        var chartRows = Theme.Layout(1, 2);
        Theme.Rows(chartRows, 34, -100);
        chartRows.Controls.Add(SectionTitle(Pick("ملخص الأرباح والخسائر", "Kâr / Zarar özeti", "Profit & Loss breakdown")), 0, 0);
        var chart = new StockChart();
        chartRows.Controls.Add(chart, 0, 1);
        chartCard.Controls.Add(chartRows);
        split.Controls.Add(chartCard, 0, 0);

        var expCard = new Card();
        var expRows = Theme.Layout(1, 3);
        Theme.Rows(expRows, 34, -100, 44);
        expRows.Controls.Add(SectionTitle(Pick("المصاريف التشغيلية", "İşletme giderleri", "Operating expenses")), 0, 0);
        var expGrid = Table(compact: true);
        Column(expGrid, "day", Words.Get("TARİH"), 18, 86);
        Column(expGrid, "title", Pick("البند", "BAŞLIK", "TITLE"), 28, 96);
        Column(expGrid, "category", Pick("الفئة", "KATEGORİ", "CATEGORY"), 20, 80);
        Column(expGrid, "amount", Pick("المبلغ", "TUTAR", "AMOUNT"), 18, 82);
        Column(expGrid, "note", Pick("ملاحظة", "NOT", "NOTE"), 16, 70);
        var expWrap = WithEmpty(expGrid, 0, Pick("لا توجد مصاريف مسجلة في هذه الفترة.", "Bu dönemde kayıtlı gider yok.", "No expenses recorded in this period."));
        expRows.Controls.Add(expWrap, 0, 1);

        var expFoot = Theme.Flow();
        StoreCommand delBtn = null!;
        var delBusy = false;
        delBtn = Button(Pick("حذف المصروف", "Gideri sil", "Delete expense"), 142, "", async () =>
        {
            if (delBusy || !canExpenses || expGrid.Selected<ExpenseDto>() is not { } exp) return;
            if (!Confirm(this, Pick("حذف المصروف", "Gideri sil", "Delete expense"), $"{SampleName(exp.Title)} ({StoreServices.Money(exp.Amount, symbol)})")) return;
            delBusy = true;
            delBtn.Enabled = false;
            try
            {
                await _services.Finance.DeleteExpenseAsync(exp.Id);
                await LoadFinanceAsync();
            }
            catch (RuleException ex) { if (!IsDisposed) XtraMessageBox.Show(this, ex.Message, PageFinance, MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception ex)
            {
                Diagnostics.Write("delete-expense", ex);
                if (!IsDisposed) XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                delBusy = false;
                if (_screenGeneration == generation && !IsDisposed && !delBtn.IsDisposed)
                    delBtn.Enabled = canExpenses && expGrid.RowCount > 0;
            }
        });
        if (canExpenses) expFoot.Controls.Add(delBtn);
        expRows.Controls.Add(expFoot, 0, 2);
        expCard.Controls.Add(expRows);
        split.Controls.Add(expCard, 2, 0);
        root.Controls.Add(split, 0, 4);

        async Task LoadFinanceAsync()
        {
            var f = DateOnly.FromDateTime(fromPick.DateTime);
            var t = DateOnly.FromDateTime(toPick.DateTime);
            if (f > t) return;
            try
            {
                var pnl = await _services.Finance.GetProfitLossAsync(f, t);
                if (_screenGeneration != generation || IsDisposed || metrics.IsDisposed) return;

                ClearControls(metrics);
                void Put(int col, string lbl, decimal val, string sub, string icon, Color tone, Color tint) =>
                    metrics.Controls.Add(new MetricCard(lbl, StoreServices.Money(val, symbol), sub, icon, tone, tint)
                    { Dock = DockStyle.Fill, Margin = Padding.Empty }, col, 0);

                Put(0, Pick("صافي المبيعات", "Net satış", "Net sales"), pnl.NetSales,
                    $"{Pick("خصم", "İnd", "Disc")}: {pnl.Discounts:N2} • {Pick("مرتجع", "İade", "Ret")}: {pnl.ReturnsTotal:N2}",
                    "pos", Theme.Primary, Theme.VioletTint);
                Put(2, Pick("تكلفة البضاعة", "Maliyet (COGS)", "COGS"), pnl.TotalCogs ?? 0m,
                    Pick("التكلفة التاريخية", "Tarihsel maliyet", "Historical cost"), "box", Theme.Amber, Theme.AmberTint);
                Put(4, Pick("مجمل الربح", "Brüt kâr", "Gross profit"), pnl.GrossProfit ?? 0m,
                    Pick("قبل المصاريف", "Gider öncesi", "Before expenses"), "trend", Theme.Teal, Theme.TealTint);
                Put(6, Pick("المصاريف", "Giderler", "Expenses"), pnl.OperatingExpenses,
                    $"{pnl.Expenses.Count} {Pick("قيد", "kayıt", "items")}", "wallet", Theme.Red, Theme.RedTint);
                var net = pnl.NetProfit ?? 0m;
                Put(8, Pick("صافي الربح", "Net kâr", "Net profit"), net,
                    Pick("بعد كل المصاريف", "Gider sonrası", "After all expenses"), "spark",
                    net >= 0 ? Theme.Teal : Theme.Red, net >= 0 ? Theme.TealTint : Theme.RedTint);

                chart.Set(
                    [Pick("صافي المبيعات", "Net satış", "Sales"), Pick("التكلفة", "Maliyet", "COGS"),
                     Pick("مجمل الربح", "Brüt kâr", "Gross"), Pick("المصاريف", "Gider", "Expenses"), Pick("صافي الربح", "Net kâr", "Net")],
                    [new PlotSeries(symbol, Theme.Primary,
                        [(float)pnl.NetSales, (float)(pnl.TotalCogs ?? 0m), (float)(pnl.GrossProfit ?? 0m),
                         (float)pnl.OperatingExpenses, (float)(pnl.NetProfit ?? 0m)])],
                    bars: true);

                expGrid.LoadRows(pnl.Expenses, e => [
                    e.Day.ToDateTime(TimeOnly.MinValue), SampleName(e.Title), SampleName(e.Category),
                    StoreServices.Money(e.Amount, symbol), e.Note ?? "—"
                ]);
                UpdateEmpty(expWrap, expGrid);
                delBtn.Enabled = canExpenses && pnl.Expenses.Count > 0;
            }
            catch (UnauthorizedAccessException)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Display(Page.Overview);
            }
            catch (Exception ex) { Diagnostics.Write("finance-load", ex); }
        }

        if (addExpBtn is not null)
        {
            addExpBtn.Click += async (_, _) =>
            {
                using var dlg = new ExpenseDialog(_services, today, symbol);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                await LoadFinanceAsync();
                status.Text = Pick("تم تسجيل المصروف وتحديث صافي الربح.", "Gider kaydedildi ve net kâr güncellendi.", "Expense recorded and net profit updated.");
            };
        }

        fromPick.EditValueChanged += async (_, _) => await LoadFinanceAsync();
        toPick.EditValueChanged += async (_, _) => await LoadFinanceAsync();
        BeginInvoke(new Action(async () => { if (_screenGeneration == generation && !IsDisposed) await LoadFinanceAsync(); }));
        return root;
    }
}

internal sealed class ExpenseDialog : XtraForm
{
    private readonly Guid _requestId = Guid.NewGuid();

    internal ExpenseDialog(StoreServices services, DateOnly today, string symbol)
    {
        var title = Pick("إضافة مصروف تشغيلي", "İşletme gideri ekle", "Add operating expense");
        Text = title + " | " + Words.Get("Stokora");
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        RightToLeft = Stokora.Desktop.Appearance.Direction;
        RightToLeftLayout = Stokora.Desktop.Appearance.Arabic;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        ClientSize = new Size(490, 480);

        var root = Theme.Layout(1, 8);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Rows(root, 74, 56, 56, 56, 56, 56, -100, 44);
        root.Controls.Add(new WorkspaceBanner(title, Pick("يُخصم تلقائياً من صافي الربح في الفترة المختارة", "Seçilen dönemin net kârından düşülür", "Deducted from net profit for the selected period")), 0, 0);

        var expTitle = EditDialog.Editor("", 120);
        var expCat = EditDialog.Choices(new[]
        {
            Pick("إيجار", "Kira", "Rent"),
            Pick("كهرباء ومياه", "Elektrik / Su", "Utilities"),
            Pick("رواتب", "Maaş", "Salaries"),
            Pick("تغليف وشحن", "Paketleme / Kargo", "Shipping & Packaging"),
            Pick("صيانة", "Bakım", "Maintenance"),
            Pick("متنوعة", "Diğer", "Other")
        });
        var amount = new SpinEdit { Height = 34, Value = 0 };
        amount.Properties.AutoHeight = false;
        amount.Properties.IsFloatValue = true;
        amount.Properties.MinValue = 0.01m;
        amount.Properties.MaxValue = 99_999_999m;
        amount.Properties.EditMask = "N2";
        amount.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        amount.Properties.Appearance.ForeColor = Theme.Ink;
        amount.Properties.Appearance.Options.UseBackColor = true;
        amount.Properties.Appearance.Options.UseForeColor = true;
        var day = new DateEdit { DateTime = today.ToDateTime(TimeOnly.MinValue), Height = 34 };
        day.Properties.AutoHeight = false;
        day.Properties.MaxValue = today.ToDateTime(TimeOnly.MinValue);
        day.Properties.ShowClear = false;
        day.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        day.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        day.Properties.Appearance.ForeColor = Theme.Ink;
        day.Properties.Appearance.Options.UseBackColor = true;
        day.Properties.Appearance.Options.UseForeColor = true;
        var note = EditDialog.Editor("", 240);

        root.Controls.Add(Row(Pick("عنوان المصروف", "Gider başlığı", "Expense title"), expTitle), 0, 1);
        root.Controls.Add(Row(Pick("التصنيف", "Kategori", "Category"), expCat), 0, 2);
        root.Controls.Add(Row(Pick($"المبلغ ({symbol})", $"Tutar ({symbol})", $"Amount ({symbol})"), amount), 0, 3);
        root.Controls.Add(Row(Words.Get("Tarih"), day), 0, 4);
        root.Controls.Add(Row(Pick("ملاحظة", "Not", "Note"), note), 0, 5);

        var err = Theme.Label("", 9.25f, true, Theme.Red);
        err.AutoSize = false; err.Dock = DockStyle.Fill;
        root.Controls.Add(err, 0, 6);

        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.AddRange([save, cancel]);
        root.Controls.Add(btns, 0, 7);
        Controls.Add(root);
        AcceptButton = save; CancelButton = cancel;

        save.Click += async (_, _) =>
        {
            save.Enabled = false; err.Text = "";
            try
            {
                await services.Finance.AddExpenseAsync(new AddExpenseCommand(
                    expTitle.Text,
                    expCat.Text,
                    decimal.Round(amount.Value, 2, MidpointRounding.AwayFromZero),
                    DateOnly.FromDateTime(day.DateTime),
                    string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim(),
                    _requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) err.Text = RestrictedSectionNotice; }
            catch (Exception ex) { Diagnostics.Write("add-expense", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };

        static Control Row(string lbl, Control c)
        {
            var g = Theme.Layout(1, 2); Theme.Rows(g, 20, -100);
            g.Controls.Add(Theme.Label(lbl, 9f, true, ThemeTokens.TextMuted), 0, 0);
            c.Dock = DockStyle.Top; g.Controls.Add(c, 0, 1); return g;
        }
    }
}
