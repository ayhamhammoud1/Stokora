using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control ReportsPage(int generation)
    {
        var today = _store.Today;
        var canExport = Permissions.CanExportReports;
        var allowedTypes = GetPermittedReportTypes(Permissions);

        var exportButtons = new List<Control>();
        StoreCommand? pdfBtn = null, csvBtn = null, htmlBtn = null;
        if (canExport && allowedTypes.Count > 0)
        {
            pdfBtn = Button(Pick("تصدير PDF", "PDF aktar", "Export PDF"), 130, "file", () => { }, "primary");
            pdfBtn.Name = "ExportPdfButton";
            csvBtn = Button(Pick("تصدير CSV", "CSV aktar", "Export CSV"), 124, "file", () => { }, "secondary");
            csvBtn.Name = "ExportCsvButton";
            htmlBtn = Button(Pick("تصدير HTML", "HTML aktar", "Export HTML"), 132, "file", () => { }, "secondary");
            htmlBtn.Name = "ExportHtmlButton";
            exportButtons.AddRange([htmlBtn, csvBtn, pdfBtn]);
        }

        var root = PageLayout(88, 62, 12, -100);
        root.Controls.Add(new WorkspaceBanner(PageTitle(Page.Reports), Pick(
            "معاينة التقارير المعتمدة وتصديرها بصيغة PDF وCSV وHTML وفق صلاحيات الدور",
            "Yetkili raporları önizleyin ve PDF, CSV veya HTML olarak dışa aktarın",
            "Preview authorized reports and export PDF, CSV, or HTML"), false, [.. exportButtons]), 0, 0);

        // Filter bar card
        var filterCard = new Card { Padding = new Padding(14, 10, 14, 10) };
        var fRow = Theme.Layout(6, 1);
        Theme.Columns(fRow, 236, 14, -100, 14, 134, 0);

        var typePicker = new ComboBoxEdit { Name = "ReportTypePicker", Dock = DockStyle.Top, Height = 34 };
        typePicker.Properties.AutoHeight = false;
        typePicker.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        typePicker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        typePicker.Properties.Appearance.ForeColor = Theme.Ink;
        typePicker.Properties.Appearance.Options.UseBackColor = true;
        typePicker.Properties.Appearance.Options.UseForeColor = true;
        foreach (var rt in allowedTypes)
            typePicker.Properties.Items.Add(new ReportTypeChoice(rt));
        if (typePicker.Properties.Items.Count > 0) typePicker.SelectedIndex = 0;

        // Contextual filter host (date range for period reports, category for stock reports)
        var ctxHost = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.Surface, Margin = Padding.Empty };

        var datePanel = Theme.Layout(4, 1);
        Theme.Columns(datePanel, 88, 146, 68, 146);
        var fromEdit = MakeReportDate(new DateOnly(today.Year, today.Month, 1), today);
        var toEdit = MakeReportDate(today, today);
        var fromLbl = Theme.Label(Words.Get("Başlangıç"), 8.75f, true, ThemeTokens.TextMuted);
        fromLbl.Anchor = AnchorStyles.Left;
        var toLbl = Theme.Label(Words.Get("Bitiş"), 8.75f, true, ThemeTokens.TextMuted);
        toLbl.Anchor = AnchorStyles.Left;
        datePanel.Controls.Add(fromLbl, 0, 0);
        datePanel.Controls.Add(fromEdit, 1, 0);
        datePanel.Controls.Add(toLbl, 2, 0);
        datePanel.Controls.Add(toEdit, 3, 0);

        var catPanel = Theme.Layout(2, 1);
        Theme.Columns(catPanel, 90, 260);
        var catPicker = new ComboBoxEdit { Name = "ReportCategoryPicker", Dock = DockStyle.Top, Height = 34 };
        catPicker.Properties.AutoHeight = false;
        catPicker.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        catPicker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        catPicker.Properties.Appearance.ForeColor = Theme.Ink;
        catPicker.Properties.Appearance.Options.UseBackColor = true;
        catPicker.Properties.Appearance.Options.UseForeColor = true;
        catPicker.Properties.Items.Add(new ReportCategoryChoice(null, Words.Get("Tüm kategoriler")));
        catPicker.SelectedIndex = 0;
        catPanel.Controls.Add(Theme.Label(Words.Get("KATEGORİ"), 8.75f, true, ThemeTokens.TextMuted), 0, 0);
        catPanel.Controls.Add(catPicker, 1, 0);

        ctxHost.Controls.Add(datePanel);
        ctxHost.Controls.Add(catPanel);

        var previewBtn = Button(Pick("تحديث المعاينة", "Önizle", "Preview"), 126, "refresh", () => { }, "secondary");
        previewBtn.Name = "PreviewReportButton";
        previewBtn.Dock = DockStyle.Top;
        previewBtn.Height = 34;

        fRow.Controls.Add(typePicker, 0, 0);
        fRow.Controls.Add(ctxHost, 2, 0);
        fRow.Controls.Add(previewBtn, 4, 0);
        filterCard.Controls.Add(fRow);
        root.Controls.Add(filterCard, 0, 1);

        // Preview Card
        var showCostNotice = !Permissions.CanViewCostAndProfit;
        var card = new Card { Padding = new Padding(16, 12, 16, 12) };
        var pRows = Theme.Layout(1, showCostNotice ? 4 : 3);
        if (showCostNotice) Theme.Rows(pRows, 34, 32, -100, 44);
        else Theme.Rows(pRows, 34, -100, 44);

        var titleLbl = Theme.Label("", 11f, true, ThemeTokens.TextPrimary);
        titleLbl.Name = "ReportTitleLabel";
        titleLbl.Dock = DockStyle.Fill;
        titleLbl.AutoSize = false;
        titleLbl.TextAlign = ContentAlignment.MiddleLeft;
        pRows.Controls.Add(titleLbl, 0, 0);

        if (showCostNotice)
        {
            var badge = new Badge(CostHiddenBadge, Theme.Amber, Theme.AmberTint)
            {
                Dock = Desktop.Appearance.Arabic ? DockStyle.Right : DockStyle.Left,
                Width = 340,
                Height = 26,
                Margin = new Padding(0, 0, 0, 4)
            };
            pRows.Controls.Add(badge, 0, 1);
        }

        var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.Surface };
        pRows.Controls.Add(gridHost, 0, showCostNotice ? 2 : 1);

        var summaryBar = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.SurfaceSubtle, Padding = new Padding(12, 6, 12, 6), Margin = new Padding(0, 8, 0, 0) };
        var summaryLbl = Theme.Label("", 10.25f, true, ThemeTokens.Accent);
        summaryLbl.Name = "ReportSummaryLabel";
        summaryLbl.Dock = DockStyle.Fill;
        summaryLbl.AutoSize = false;
        summaryLbl.TextAlign = ContentAlignment.MiddleLeft;
        summaryBar.Controls.Add(summaryLbl);
        pRows.Controls.Add(summaryBar, 0, showCostNotice ? 3 : 2);

        card.Controls.Add(pRows);
        root.Controls.Add(card, 0, 3);

        var suppressFilter = false;
        var previewSeq = 0;

        ReportFilterCommand? BuildCommand(ReportFormat format)
        {
            if (typePicker.SelectedItem is not ReportTypeChoice choice) return null;
            var t = choice.Type;
            var isStock = t is ReportType.StockCount or ReportType.InventoryValuation;
            var isPeriod = t is ReportType.SalesSummary or ReportType.ProfitAndLoss;
            DateOnly? from = isPeriod ? DateOnly.FromDateTime(fromEdit.DateTime.Date) : null;
            DateOnly? to = isPeriod ? DateOnly.FromDateTime(toEdit.DateTime.Date) : null;
            int? catId = isStock ? (catPicker.SelectedItem as ReportCategoryChoice)?.CategoryId : null;
            return new ReportFilterCommand(t, from, to, catId, format);
        }

        void SyncFilterVisibility()
        {
            var t = (typePicker.SelectedItem as ReportTypeChoice)?.Type;
            datePanel.Visible = t is ReportType.SalesSummary or ReportType.ProfitAndLoss;
            catPanel.Visible = t is ReportType.StockCount or ReportType.InventoryValuation;
        }

        async Task RefreshPreviewAsync()
        {
            SyncFilterVisibility();
            var cmd = BuildCommand(ReportFormat.Pdf);
            if (cmd is null)
            {
                titleLbl.Text = RestrictedSectionNotice;
                summaryLbl.Text = "";
                ClearControls(gridHost);
                return;
            }
            var seq = ++previewSeq;
            try
            {
                var preview = await _services.Reports.PreviewAsync(cmd);
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq || gridHost.IsDisposed) return;
                titleLbl.Text = preview.Title;
                summaryLbl.ForeColor = ThemeTokens.Accent;
                summaryLbl.Text = preview.SummaryLine;

                ClearControls(gridHost);
                var grid = Table(compact: true);
                grid.Name = "ReportPreviewGrid";
                var colWeight = preview.Headers.Count > 0 ? Math.Max(10, 100 / preview.Headers.Count) : 20;
                for (var i = 0; i < preview.Headers.Count; i++)
                    grid.AddColumn($"col{i}", preview.Headers[i], colWeight, 72, typeof(string), null);
                grid.LoadRows(preview.Rows, r => r.Cast<object>().ToArray());
                gridHost.Controls.Add(WithEmpty(grid, preview.Rows.Count, Pick("لا توجد بيانات مطابقة للفترة أو الفلتر المحدد.", "Seçilen filtrelere uygun kayıt bulunamadı.", "No records match the selected filters.")));
            }
            catch (RuleException ex)
            {
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq) return;
                summaryLbl.ForeColor = ThemeTokens.Rose;
                summaryLbl.Text = ex.Message;
            }
            catch (UnauthorizedAccessException)
            {
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq) return;
                titleLbl.Text = RestrictedSectionNotice;
                ClearControls(gridHost);
            }
            catch (Exception ex) { Diagnostics.Write("report-preview", ex); }
        }

        var exportBusy = false;
        void SetExportEnabled(bool enabled)
        {
            if (pdfBtn is { IsDisposed: false }) pdfBtn.Enabled = enabled;
            if (csvBtn is { IsDisposed: false }) csvBtn.Enabled = enabled;
            if (htmlBtn is { IsDisposed: false }) htmlBtn.Enabled = enabled;
        }

        async Task ExportAsync(ReportFormat format)
        {
            if (exportBusy) return;
            var cmd = BuildCommand(format);
            if (cmd is null) return;
            exportBusy = true;
            SetExportEnabled(false);
            try
            {
                var result = await _services.Reports.ExportAsync(cmd);
                if (_screenGeneration != generation || IsDisposed) return;
                var filter = format switch
                {
                    ReportFormat.Pdf => "PDF (*.pdf)|*.pdf",
                    ReportFormat.Csv => "CSV (*.csv)|*.csv",
                    _ => "HTML (*.html)|*.html"
                };
                using var dlg = new SaveFileDialog
                {
                    Filter = filter,
                    AddExtension = true,
                    FileName = result.SuggestedFileName
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                await File.WriteAllBytesAsync(dlg.FileName, result.Content);
                if (_screenGeneration != generation || IsDisposed) return;
                status.Text = Pick($"تم تصدير التقرير: {Path.GetFileName(dlg.FileName)}", $"Rapor dışa aktarıldı: {Path.GetFileName(dlg.FileName)}", $"Report exported: {Path.GetFileName(dlg.FileName)}");
                XtraMessageBox.Show(this,
                    Pick($"تم حفظ ملف التقرير بنجاح:\n{dlg.FileName}", $"Rapor dosyası kaydedildi:\n{dlg.FileName}", $"Report saved successfully:\n{dlg.FileName}"),
                    PageTitle(Page.Reports), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (RuleException ex) { if (!IsDisposed) XtraMessageBox.Show(this, ex.Message, PageTitle(Page.Reports), MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (UnauthorizedAccessException) { if (!IsDisposed) XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (Exception ex)
            {
                Diagnostics.Write("report-export", ex);
                if (!IsDisposed) XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                exportBusy = false;
                if (_screenGeneration == generation && !IsDisposed) SetExportEnabled(true);
            }
        }

        typePicker.SelectedIndexChanged += async (_, _) => { if (!suppressFilter) await RefreshPreviewAsync(); };
        fromEdit.EditValueChanged += async (_, _) => { if (!suppressFilter) await RefreshPreviewAsync(); };
        toEdit.EditValueChanged += async (_, _) => { if (!suppressFilter) await RefreshPreviewAsync(); };
        catPicker.SelectedIndexChanged += async (_, _) => { if (!suppressFilter) await RefreshPreviewAsync(); };
        previewBtn.Click += async (_, _) => await RefreshPreviewAsync();
        if (pdfBtn is not null) pdfBtn.Click += async (_, _) => await ExportAsync(ReportFormat.Pdf);
        if (csvBtn is not null) csvBtn.Click += async (_, _) => await ExportAsync(ReportFormat.Csv);
        if (htmlBtn is not null) htmlBtn.Click += async (_, _) => await ExportAsync(ReportFormat.HtmlReceipt);

        SyncFilterVisibility();
        BeginInvoke(new Action(async () =>
        {
            try
            {
                var cats = await _services.Categories.GetAllAsync();
                if (_screenGeneration != generation || IsDisposed || catPicker.IsDisposed) return;
                suppressFilter = true;
                catPicker.Properties.Items.Clear();
                catPicker.Properties.Items.Add(new ReportCategoryChoice(null, Words.Get("Tüm kategoriler")));
                foreach (var c in cats) catPicker.Properties.Items.Add(new ReportCategoryChoice(c.Id, SampleName(c.Name)));
                catPicker.SelectedIndex = 0;
                suppressFilter = false;
            }
            catch (Exception ex) { Diagnostics.Write("report-cats", ex); }
            await RefreshPreviewAsync();
        }));

        return root;
    }

    private static List<ReportType> GetPermittedReportTypes(PermissionSet p)
    {
        var list = new List<ReportType>();
        if (p.CanViewFinancialReports)
        {
            list.Add(ReportType.SalesSummary);
            if (p.CanViewCostAndProfit) list.Add(ReportType.ProfitAndLoss);
            list.Add(ReportType.StockCount);
            if (p.CanViewCostAndProfit) list.Add(ReportType.InventoryValuation);
            list.Add(ReportType.PartyBalances);
        }
        else if (p.CanManageInventory)
        {
            list.Add(ReportType.StockCount);
        }
        return list;
    }

    private static DateEdit MakeReportDate(DateOnly value, DateOnly max)
    {
        var picker = new DateEdit { DateTime = value.ToDateTime(TimeOnly.MinValue), Dock = DockStyle.Top, Height = 34 };
        picker.Properties.AutoHeight = false;
        picker.Properties.MaxValue = max.ToDateTime(TimeOnly.MinValue);
        picker.Properties.ShowClear = false;
        picker.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        picker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        picker.Properties.Appearance.ForeColor = Theme.Ink;
        picker.Properties.Appearance.Options.UseBackColor = true;
        picker.Properties.Appearance.Options.UseForeColor = true;
        return picker;
    }

    private sealed record ReportTypeChoice(ReportType Type)
    {
        public override string ToString() => ReportTypeLabel(Type);
    }

    private sealed record ReportCategoryChoice(int? CategoryId, string Name)
    {
        public override string ToString() => Name;
    }
}
