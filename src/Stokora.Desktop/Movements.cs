using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Movements(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canAdjust = Permissions.CanManageInventory;
        var canExport = Permissions.CanExportReports;
        var showCost = Permissions.CanViewCostAndProfit;

        var topActions = new List<Control>();
        StoreCommand? adjBtn = null;
        if (canAdjust)
        {
            adjBtn = Button(Pick("تسوية جرد", "Sayım düzeltme", "Stock adjustment"), 166, "plus", () => { }, "primary");
            adjBtn.Name = "RecordAdjustmentButton";
            topActions.Add(adjBtn);
        }

        var root = PageLayout(87, -100);
        root.Controls.Add(topActions.Count > 0
            ? Heading(Words.Get("Stok Hareketleri"), Words.Get("Mal kabul, satış, iade ve sayım kayıtlarını inceleyin."), 190, [.. topActions])
            : Heading(Words.Get("Stok Hareketleri"), Words.Get("Mal kabul, satış, iade ve sayım kayıtlarını inceleyin.")), 0, 0);

        var card = new Card();
        var rows = Theme.Layout(1, 5);
        Theme.Rows(rows, 38, 60, 40, -100, 44);

        var all = new ProductView(0, Words.Get("Tüm ürünler"), "", 0, "", 0, 0, false, 0, _store.Today);
        var product = EditDialog.Choices(new[] { all }.Concat(_products));
        product.CustomDisplayText += (_, args) =>
        {
            if (args.Value is ProductView item) args.DisplayText = item.Id == 0 ? item.Name : item.ToString();
        };
        product.Dock = DockStyle.Top;
        product.AccessibleName = Words.Get("Hareket ürün filtresi");
        if (_movementProduct.HasValue) product.SelectedItem = _products.FirstOrDefault(item => item.Id == _movementProduct);

        static DateEdit DateFilter(string caption)
        {
            var picker = new DateEdit { AccessibleName = caption, Dock = DockStyle.Top };
            picker.Properties.AutoHeight = false;
            picker.Height = 34;
            picker.Properties.NullText = "—";
            picker.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
            picker.Properties.ShowClear = true;
            picker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
            picker.Properties.Appearance.ForeColor = Theme.Ink;
            picker.Properties.Appearance.Options.UseBackColor = true;
            picker.Properties.Appearance.Options.UseForeColor = true;
            picker.EditValue = null;
            return picker;
        }
        var from = DateFilter(Words.Get("Başlangıç tarihi"));
        var through = DateFilter(Words.Get("Bitiş tarihi"));
        var kindBox = new ComboBoxEdit { Dock = DockStyle.Top, Height = 34, AccessibleName = Words.Get("Hareket türü filtresi") };
        kindBox.Properties.AutoHeight = false;
        kindBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        kindBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        kindBox.Properties.Appearance.ForeColor = Theme.Ink;
        kindBox.Properties.Appearance.Options.UseBackColor = true;
        kindBox.Properties.Appearance.Options.UseForeColor = true;
        kindBox.Properties.Items.Add(new KindChoice(null, Words.Get("Tüm hareketler")));
        foreach (var k in Enum.GetValues<StockMovementKind>())
            kindBox.Properties.Items.Add(new KindChoice(k, MovementKindLabel(k)));
        kindBox.SelectedIndex = 0;

        var grid = Table(compact: false);
        grid.Name = "MovementsGrid";
        Column(grid, "day", Words.Get("TARİH"), 13, 88);
        Column(grid, "product", Words.Get("Header.ÜRÜN"), 24, 130);
        Column(grid, "sku", Words.Get("SKU"), 11, 74);
        Column(grid, "type", Words.Get("Header.HAREKET TÜRÜ"), 15, 96);
        Column(grid, "quantity", Words.Get("Header.ADET"), 9, 58, number: true);
        if (showCost) Column(grid, "cost", Pick("التكلفة", "MALİYET", "UNIT COST"), 11, 82);
        Column(grid, "note", Words.Get("Header.İŞLEM NOTU"), 20, 96);
        grid.Tint("type", value => value switch
        {
            var v when v == MovementKindLabel(StockMovementKind.Sale) || v == MovementKindLabel(StockMovementKind.Decrease) => (Theme.Amber, Theme.AmberTint),
            var v when v == MovementKindLabel(StockMovementKind.Opening) || v == MovementKindLabel(StockMovementKind.Increase) => (Theme.Primary, Theme.VioletTint),
            _ => (Theme.Teal, Theme.TealTint)
        });

        IReadOnlyList<InventoryMovementRowDto> loadedRows = [];
        var pageNumber = 1;
        var totalCount = 0;
        const int pageSize = 30;
        var loadSeq = 0;
        var pagingBusy = false;

        MovementQuery BuildQuery(int page, int size)
        {
            var selected = (product.SelectedItem as ProductView)?.Id;
            _movementProduct = selected > 0 ? selected : null;
            DateOnly? first = from.EditValue is DateTime start ? DateOnly.FromDateTime(start) : null;
            DateOnly? last = through.EditValue is DateTime end ? DateOnly.FromDateTime(end) : null;
            var kind = (kindBox.SelectedItem as KindChoice)?.Kind;
            return new MovementQuery(_movementProduct, first, last, kind, page, size);
        }

        StoreCommand export = null!;
        export = Button(Words.Get("CSV aktar"), 148, "file", async () =>
        {
            if (!canExport || totalCount == 0) return;
            export.Enabled = false;
            try
            {
                var q = BuildQuery(1, 250);
                var allRows = await PageNavigator.AllAsync(n => _services.Movements.QueryAsync(q with { PageNumber = n, PageSize = 250 }));
                if (_screenGeneration != generation || IsDisposed) return;
                Run(() => ExportMovements(allRows));
            }
            catch (Exception ex)
            {
                Diagnostics.Write("movements-export", ex);
                if (_screenGeneration == generation && !IsDisposed)
                    ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
            }
            finally
            {
                if (_screenGeneration == generation && !IsDisposed && !export.IsDisposed)
                    export.Enabled = canExport && totalCount > 0;
            }
        });
        export.Visible = canExport;
        rows.Controls.Add(SectionTitle(Words.Get("Hareket kayıtları"), canExport ? export : null), 0, 0);

        var filters = Theme.Layout(4, 2);
        Theme.Columns(filters, -100, 142, 142, 168);
        Theme.Rows(filters, 17, -100);
        void AddFilter(int col, string label, Control control)
        {
            filters.Controls.Add(Theme.Label(label, 8.5f, true, Theme.Muted), col, 0);
            control.Margin = new Padding(0, 1, 8, 0);
            filters.Controls.Add(control, col, 1);
        }
        AddFilter(0, Words.Get("Ürün"), product);
        AddFilter(1, Words.Get("Başlangıç"), from);
        AddFilter(2, Words.Get("Bitiş"), through);
        AddFilter(3, Words.Get("Hareket türü"), kindBox);
        rows.Controls.Add(filters, 0, 1);

        var summary = Theme.Label("", 9, true, Theme.Muted);
        summary.Dock = DockStyle.Fill;
        summary.TextAlign = ContentAlignment.MiddleLeft;
        rows.Controls.Add(summary, 0, 2);

        var table = WithEmpty(grid, 0, Words.Get("Seçilen filtrelerde stok hareketi bulunamadı."));
        rows.Controls.Add(table, 0, 3);

        // Pagination footer
        var pager = Theme.Layout(3, 1);
        Theme.Columns(pager, 130, -100, 130);
        StoreCommand prevBtn = null!;
        StoreCommand nextBtn = null!;
        Label pageLbl = null!;
        prevBtn = Button(Pick("السابق", "Önceki", "Previous"), 118, "", async () => { if (!pagingBusy && pageNumber > 1) { pageNumber--; await ReloadAsync(); } });
        prevBtn.Name = "MovementsPrevBtn";
        nextBtn = Button(Pick("التالي", "Sonraki", "Next"), 118, "", async () => { if (!pagingBusy && pageNumber * pageSize < totalCount) { pageNumber++; await ReloadAsync(); } });
        nextBtn.Name = "MovementsNextBtn";
        pageLbl = Theme.Label("", 9f, true, ThemeTokens.TextMuted);
        pageLbl.Name = "MovementsPageLabel";
        pageLbl.Dock = DockStyle.Fill;
        pageLbl.AutoSize = false;
        pageLbl.TextAlign = ContentAlignment.MiddleCenter;
        pager.Controls.Add(prevBtn, 0, 0);
        pager.Controls.Add(pageLbl, 1, 0);
        pager.Controls.Add(nextBtn, 2, 0);
        rows.Controls.Add(pager, 0, 4);

        async Task ReloadAsync()
        {
            var seq = ++loadSeq;
            pagingBusy = true;
            prevBtn.Enabled = nextBtn.Enabled = false;
            var query = BuildQuery(pageNumber, pageSize);

            if (query.From.HasValue && query.To.HasValue && query.From.Value > query.To.Value)
            {
                loadedRows = [];
                totalCount = 0;
                summary.Text = Words.Get("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
                summary.ForeColor = Theme.Red;
                grid.ClearRows();
                UpdateEmpty(table, grid);
                export.Enabled = false;
                pagingBusy = false;
                return;
            }

            try
            {
                var result = await _services.Movements.QueryAsync(query);
                if (_screenGeneration != generation || IsDisposed || seq != loadSeq || grid.IsDisposed) return;
                loadedRows = result.Items;
                totalCount = result.TotalCount;

                grid.LoadRows(loadedRows, m =>
                {
                    var note = FormatMovementNote(m);
                    return showCost
                        ? [m.Day.ToDateTime(TimeOnly.MinValue), SampleName(m.ProductName), m.ProductSku, MovementKindLabel(m.Kind), (long)m.Delta,
                           m.UnitCostSnapshot.HasValue ? StoreServices.Money(m.UnitCostSnapshot.Value, symbol) : "—", note]
                        : [m.Day.ToDateTime(TimeOnly.MinValue), SampleName(m.ProductName), m.ProductSku, MovementKindLabel(m.Kind), (long)m.Delta, note];
                });
                UpdateEmpty(table, grid);

                var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
                pageLbl.Text = Pick($"صفحة {pageNumber} من {totalPages}", $"Sayfa {pageNumber} / {totalPages}", $"Page {pageNumber} of {totalPages}");
                prevBtn.Enabled = pageNumber > 1;
                nextBtn.Enabled = pageNumber < totalPages;
                export.Enabled = canExport && totalCount > 0;

                // Compute unified totals across all filtered pages (bounded to avoid slow scans on huge ledgers).
                long incoming;
                long outgoing;
                bool allPagesTotals;
                if (totalCount <= pageSize)
                {
                    incoming = loadedRows.Where(m => m.Delta > 0).Sum(m => (long)m.Delta);
                    outgoing = loadedRows.Where(m => m.Delta < 0).Sum(m => -(long)m.Delta);
                    allPagesTotals = true;
                }
                else if (totalCount <= 2500)
                {
                    var allFiltered = await PageNavigator.AllAsync(n => _services.Movements.QueryAsync(query with { PageNumber = n, PageSize = 250 }));
                    if (_screenGeneration != generation || IsDisposed || seq != loadSeq || summary.IsDisposed) return;
                    incoming = allFiltered.Where(m => m.Delta > 0).Sum(m => (long)m.Delta);
                    outgoing = allFiltered.Where(m => m.Delta < 0).Sum(m => -(long)m.Delta);
                    allPagesTotals = true;
                }
                else
                {
                    incoming = loadedRows.Where(m => m.Delta > 0).Sum(m => (long)m.Delta);
                    outgoing = loadedRows.Where(m => m.Delta < 0).Sum(m => -(long)m.Delta);
                    allPagesTotals = false;
                }

                var scopeNote = allPagesTotals ? "" : Pick(" (الصفحة الحالية)", " (bu sayfa)", " (this page)");
                summary.Text = Words.Format("{0:N0} kayıt", totalCount)
                    + "     •     " + Words.Get("Stok girişi") + scopeNote + "   " + Qty(incoming)
                    + "     •     " + Words.Get("Stok çıkışı") + scopeNote + "   " + Qty(outgoing);
                summary.ForeColor = Theme.Muted;
            }
            catch (RuleException ex)
            {
                if (_screenGeneration != generation || IsDisposed || seq != loadSeq) return;
                summary.Text = ex.Message;
                summary.ForeColor = Theme.Red;
            }
            catch (Exception ex) { Diagnostics.Write("movements-load", ex); }
            finally
            {
                if (seq == loadSeq) pagingBusy = false;
            }
        }

        if (adjBtn is not null)
        {
            adjBtn.Click += async (_, _) =>
            {
                var active = _products.Where(p => !p.Archived).ToArray();
                if (active.Length == 0)
                {
                    DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("Önce etkin bir ürün oluşturun."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using var dlg = new StockAdjustmentDialog(_services.Movements, active, _movementProduct, _store.Today);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                pageNumber = 1;
                status.Text = Words.Get("Hareket kaydedildi. Stok güncellendi.");
                await ReloadAsync();
            };
        }

        product.SelectedIndexChanged += async (_, _) => { pageNumber = 1; await ReloadAsync(); };
        from.EditValueChanged += async (_, _) => { pageNumber = 1; await ReloadAsync(); };
        through.EditValueChanged += async (_, _) => { pageNumber = 1; await ReloadAsync(); };
        kindBox.SelectedIndexChanged += async (_, _) => { pageNumber = 1; await ReloadAsync(); };

        card.Controls.Add(rows);
        root.Controls.Add(card, 0, 1);
        BeginInvoke(new Action(async () => await ReloadAsync()));
        return root;
    }

    private sealed record KindChoice(StockMovementKind? Kind, string Label)
    {
        public override string ToString() => Label;
    }

    private string FormatMovementNote(InventoryMovementRowDto m)
    {
        var note = m.Note ?? "";
        if (_isDemo && note is "Sentetik demo açılışı" or "Demo tedarik girişi" or "Demo günlük satışı" or "Demo mağaza satışı")
            note = Words.Get(note);
        var source = m.SourceDocumentType switch
        {
            nameof(SalesInvoice) => Pick("فاتورة بيع", "Satış faturası", "Invoice"),
            nameof(PurchaseOrder) => Pick("طلب شراء", "Satın alma", "Purchase"),
            nameof(SalesReturn) => Pick("مرتجع", "İade", "Return"),
            _ => m.SourceDocumentType
        };
        if (!string.IsNullOrWhiteSpace(source))
            note = string.IsNullOrWhiteSpace(note) ? source : $"{source} • {note}";
        return note;
    }

    private void ExportMovements(IReadOnlyList<InventoryMovementRowDto> items)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = Words.Get("CSV dosyası (*.csv)|*.csv"), AddExtension = true,
            FileName = $"stok-hareketleri-{_store.Today:yyyy-MM-dd}.csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(Words.Get("Tarih;Ürün;SKU;Hareket türü;Adet;İşlem notu"));
        foreach (var item in items)
            writer.WriteLine(string.Join(';', item.Day.ToString("yyyy-MM-dd"), Cell(SampleName(item.ProductName)), Cell(item.ProductSku),
                Cell(MovementKindLabel(item.Kind)), item.Delta.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Cell(FormatMovementNote(item))));
        status.Text = Words.Format("{0:N0} hareket CSV dosyasına aktarıldı.", items.Count);

        static string Cell(string value)
        {
            var trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}

internal sealed class StockAdjustmentDialog : XtraForm
{
    private sealed record AdjKindItem(StockMovementKind Kind)
    {
        public override string ToString() => MovementKindLabel(Kind);
    }

    public StockAdjustmentDialog(IInventoryMovementService service, IReadOnlyList<ProductView> products, int? preselectedProductId, DateOnly today)
    {
        var heading = Pick("تسوية جرد المخزون", "Stok sayım düzeltmesi", "Stock count adjustment");
        Text = heading + " | Stokora";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        RightToLeft = Stokora.Desktop.Appearance.Direction;
        RightToLeftLayout = Stokora.Desktop.Appearance.Arabic;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        ClientSize = new Size(500, 466);

        var root = Theme.Layout(1, 8);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 62, 62, 62, 62, 62, -100, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Pick("تسجيل زيادة أو نقص جرد مع توثيق السبب", "Gerekçesiyle birlikte sayım artışı veya azalışı kaydedin", "Record count increase or decrease with reason")), 0, 0);

        Control Field(string label, Control input)
        {
            var g = Theme.Layout(1, 2);
            Theme.Rows(g, 20, -100);
            g.Controls.Add(Theme.Label(label, 9f, true), 0, 0);
            input.Dock = DockStyle.Top;
            g.Controls.Add(input, 0, 1);
            return g;
        }

        var prodBox = EditDialog.Choices(products);
        if (preselectedProductId.HasValue && products.FirstOrDefault(p => p.Id == preselectedProductId.Value) is { } match)
            prodBox.SelectedItem = match;
        else if (products.Count > 0) prodBox.SelectedIndex = 0;

        var kindBox = new ComboBoxEdit { Height = 34 };
        kindBox.Properties.AutoHeight = false;
        kindBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        kindBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        kindBox.Properties.Appearance.ForeColor = Theme.Ink;
        kindBox.Properties.Appearance.Options.UseBackColor = true;
        kindBox.Properties.Appearance.Options.UseForeColor = true;
        kindBox.Properties.Items.Add(new AdjKindItem(StockMovementKind.Increase));
        kindBox.Properties.Items.Add(new AdjKindItem(StockMovementKind.Decrease));
        kindBox.SelectedIndex = 0;

        var qtySpin = new SpinEdit { Height = 34, Value = 1 };
        qtySpin.Properties.AutoHeight = false;
        qtySpin.Properties.IsFloatValue = false;
        qtySpin.Properties.MinValue = 1;
        qtySpin.Properties.MaxValue = 1_000_000;
        qtySpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        qtySpin.Properties.Appearance.ForeColor = Theme.Ink;
        qtySpin.Properties.Appearance.Options.UseBackColor = true;
        qtySpin.Properties.Appearance.Options.UseForeColor = true;

        var dayEdit = new DateEdit { DateTime = today.ToDateTime(TimeOnly.MinValue), Height = 34 };
        dayEdit.Properties.AutoHeight = false;
        dayEdit.Properties.MaxValue = today.ToDateTime(TimeOnly.MinValue);
        dayEdit.Properties.ShowClear = false;
        dayEdit.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        dayEdit.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        dayEdit.Properties.Appearance.ForeColor = Theme.Ink;
        dayEdit.Properties.Appearance.Options.UseBackColor = true;
        dayEdit.Properties.Appearance.Options.UseForeColor = true;

        var reasonBox = EditDialog.Editor("", 240);
        reasonBox.Properties.NullValuePrompt = Pick("سبب التسوية (إلزامي)", "Düzeltme nedeni (zorunlu)", "Adjustment reason (required)");

        root.Controls.Add(Field(Words.Get("Ürün"), prodBox), 0, 1);
        root.Controls.Add(Field(Words.Get("Hareket türü"), kindBox), 0, 2);
        root.Controls.Add(Field(Pick("الكمية", "Adet", "Quantity"), qtySpin), 0, 3);
        root.Controls.Add(Field(Words.Get("TARİH"), dayEdit), 0, 4);
        root.Controls.Add(Field(Pick("السبب", "Neden", "Reason"), reasonBox), 0, 5);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 6);

        var requestId = Guid.NewGuid();
        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(save);
        btns.Controls.Add(cancel);
        root.Controls.Add(btns, 0, 7);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(root);

        save.Click += async (_, _) =>
        {
            err.Text = "";
            if (prodBox.SelectedItem is not ProductView prod || kindBox.SelectedItem is not AdjKindItem kind) return;
            save.Enabled = false;
            try
            {
                await service.RecordAdjustmentAsync(new RecordAdjustmentCommand(
                    prod.Id, kind.Kind, (int)Math.Round(qtySpin.Value),
                    DateOnly.FromDateTime(dayEdit.DateTime.Date), reasonBox.Text.Trim(), requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("movement-adjust", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };
    }
}
