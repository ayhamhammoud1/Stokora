using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraReports.UI;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Guid _returnRequestId = Guid.NewGuid();

    internal async Task<ReturnReport> BuildReturnReportAsync(SalesReturnReceiptDto receipt)
    {
        Bitmap? logo = null;
        try
        {
            if (CurrentStore.LogoRelativePath is { Length: > 0 } rel)
            {
                var abs = await _services.Images.ResolveAbsolutePathAsync(rel);
                logo = StoreServices.LoadBitmapNoLock(abs);
            }
            if (_isDemo)
                receipt = receipt with { Lines = receipt.Lines.Select(l => l with { ProductNameSnapshot = SampleName(l.ProductNameSnapshot) }).ToArray() };
            return new ReturnReport(receipt, CurrentStore, logo);
        }
        catch
        {
            logo?.Dispose();
            throw;
        }
    }

    private async Task PrintReturnReceiptAsync(SalesReturnReceiptDto receipt)
    {
        using var report = await BuildReturnReportAsync(receipt);
        using var tool = new ReportPrintTool(report);
        tool.ShowPreviewDialog();
    }

    private Control ReturnsPage(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var root = PageLayout(88, 62, 12, -100);
        root.Controls.Add(new WorkspaceBanner(PageReturns, Pick(
            "البحث برقم الفاتورة، إرجاع كلي أو جزئي، معاينة الاسترداد الرسمي، وإصدار إيصال المرتجع",
            "Fatura numarasıyla arama, tam/kısmi iade, resmi iade özeti ve iade makbuzu",
            "Search by invoice number, full or partial returns, live refund preview, and return receipt")), 0, 0);

        // Search & quick invoice picker bar
        var searchCard = new Card { Padding = new Padding(14, 10, 14, 10) };
        var sRow = Theme.Layout(5, 1);
        Theme.Columns(sRow, 118, -50, 122, 14, -50);
        var searchLbl = Theme.Label(Pick("رقم الفاتورة", "Fatura no", "Invoice #"), 9.5f, true);
        searchLbl.Anchor = AnchorStyles.Left;
        var invoiceInput = EditDialog.Editor("", 64);
        invoiceInput.Name = "ReturnInvoiceSearch";
        invoiceInput.Dock = DockStyle.Top;
        invoiceInput.Properties.NullValuePrompt = Pick("أدخل رقم الفاتورة مثل INV-...", "Fatura numarası girin...", "Enter invoice number...");
        var searchBtn = Button(Pick("بحث", "Ara", "Search"), 114, "search", () => { }, "primary");
        searchBtn.Name = "ReturnSearchButton";
        searchBtn.Dock = DockStyle.Top;
        searchBtn.Height = 34;

        var recentPicker = new ComboBoxEdit { Name = "ReturnRecentPicker", Dock = DockStyle.Top, Height = 34 };
        recentPicker.Properties.AutoHeight = false;
        recentPicker.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        recentPicker.Properties.NullText = Pick("أو اختر من آخر الفواتير...", "Veya son faturalardan seçin...", "Or pick a recent invoice...");
        recentPicker.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        recentPicker.Properties.Appearance.ForeColor = Theme.Ink;
        recentPicker.Properties.Appearance.Options.UseBackColor = true;
        recentPicker.Properties.Appearance.Options.UseForeColor = true;

        sRow.Controls.Add(searchLbl, 0, 0);
        sRow.Controls.Add(invoiceInput, 1, 0);
        sRow.Controls.Add(searchBtn, 2, 0);
        sRow.Controls.Add(recentPicker, 4, 0);
        searchCard.Controls.Add(sRow);
        root.Controls.Add(searchCard, 0, 1);

        // Main split: Returnable Lines (left) + Refund Preview & Actions (right)
        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -62, 14, -38);

        var linesCard = new Card { Padding = new Padding(16, 12, 16, 12) };
        var linesLayout = Theme.Layout(1, 3);
        Theme.Rows(linesLayout, 42, -100, 42);

        var invoiceHeader = Theme.Label(Pick("ابحث عن فاتورة لبدء عملية الإرجاع", "İade başlatmak için bir fatura arayın", "Search an invoice to start a return"), 10.5f, true, ThemeTokens.TextPrimary);
        invoiceHeader.Dock = DockStyle.Fill;
        invoiceHeader.AutoSize = false;
        invoiceHeader.TextAlign = ContentAlignment.MiddleLeft;
        linesLayout.Controls.Add(invoiceHeader, 0, 0);

        var linesHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeTokens.Surface, Margin = Padding.Empty };
        linesLayout.Controls.Add(linesHost, 0, 1);

        var lineBtns = Theme.Flow();
        var returnAllBtn = Button(Pick("إرجاع الكل", "Tümünü iade et", "Return all"), 138, "returns", () => { }, "secondary");
        returnAllBtn.Name = "ReturnAllButton";
        var clearQtyBtn = Button(Pick("تصفير الكميات", "Sıfırla", "Clear quantities"), 138, "close", () => { }, "secondary");
        returnAllBtn.Enabled = clearQtyBtn.Enabled = false;
        lineBtns.Controls.Add(returnAllBtn);
        lineBtns.Controls.Add(clearQtyBtn);
        linesLayout.Controls.Add(lineBtns, 0, 2);
        linesCard.Controls.Add(linesLayout);
        split.Controls.Add(linesCard, 0, 0);

        // RIGHT: Official Refund Preview & Confirmation
        var summaryCard = new Card { Padding = new Padding(16, 14, 16, 14) };
        var sumRows = Theme.Layout(1, 6);
        Theme.Rows(sumRows, 34, 70, -100, 68, 46, 46);
        sumRows.Controls.Add(SectionTitle(Pick("معاينة الاسترداد الرسمي", "Resmi iade özeti", "Official refund preview")), 0, 0);

        var reasonGroup = Theme.Layout(1, 2);
        Theme.Rows(reasonGroup, 22, -100);
        reasonGroup.Controls.Add(Theme.Label(Pick("سبب الإرجاع (اختياري)", "İade nedeni (opsiyonel)", "Return reason (optional)"), 9f, true, ThemeTokens.TextMuted), 0, 0);
        var reasonBox = EditDialog.Editor("", 200);
        reasonBox.Name = "ReturnReasonBox";
        reasonBox.Dock = DockStyle.Top;
        reasonGroup.Controls.Add(reasonBox, 0, 1);
        sumRows.Controls.Add(reasonGroup, 0, 1);

        var breakdownBox = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeTokens.SurfaceSubtle, Padding = new Padding(12), Margin = new Padding(0, 6, 0, 8) };
        var breakdownLbl = Theme.Label(Pick("حدد الكميات المرتجعة لعرض حساب الاسترداد الرسمي.", "İade adetlerini seçtiğinizde resmi tutar hesaplanır.", "Select return quantities to preview the official refund."), 9.25f, false, ThemeTokens.TextMuted);
        breakdownLbl.Dock = DockStyle.Fill;
        breakdownLbl.AutoSize = false;
        breakdownBox.Controls.Add(breakdownLbl);
        sumRows.Controls.Add(breakdownBox, 0, 2);

        var totalBanner = new Card { Padding = new Padding(14, 10, 14, 10), Margin = new Padding(0, 0, 0, 8), BackColor = ThemeTokens.SurfaceElevated };
        var tRow = Theme.Layout(2, 1);
        Theme.Columns(tRow, -50, -50);
        var totalCaption = Theme.Label(Pick("المبلغ المسترد", "Toplam iade", "Refund total"), 10f, true, ThemeTokens.TextMuted);
        totalCaption.Anchor = AnchorStyles.Left;
        var totalValue = Theme.Label(StoreServices.Money(0m, symbol), 16f, true, ThemeTokens.Rose);
        totalValue.Name = "ReturnPreviewTotal";
        totalValue.Anchor = AnchorStyles.Right;
        tRow.Controls.Add(totalCaption, 0, 0);
        tRow.Controls.Add(totalValue, 1, 0);
        totalBanner.Controls.Add(tRow);
        sumRows.Controls.Add(totalBanner, 0, 3);

        var confirmBtn = Button(Pick("تأكيد المرتجع", "İadeyi onayla", "Confirm return"), 200, "check", () => { }, "primary");
        confirmBtn.Name = "ConfirmReturnButton";
        confirmBtn.Dock = DockStyle.Fill;
        confirmBtn.Height = 40;
        confirmBtn.Enabled = false;
        sumRows.Controls.Add(confirmBtn, 0, 4);

        var printBtn = Button(Pick("طباعة إيصال المرتجع", "İade makbuzunu yazdır", "Print return receipt"), 200, "file", () => { }, "secondary");
        printBtn.Name = "PrintReturnReceiptButton";
        printBtn.Dock = DockStyle.Fill;
        printBtn.Height = 40;
        printBtn.Enabled = false;
        sumRows.Controls.Add(printBtn, 0, 5);

        summaryCard.Controls.Add(sumRows);
        split.Controls.Add(summaryCard, 2, 0);
        root.Controls.Add(split, 0, 3);

        // State
        ReturnableInvoiceDto? currentInvoice = null;
        SalesReturnReceiptDto? lastReceipt = null;
        SalesReturnReceiptDto? latestPreview = null;
        var qtyInputs = new Dictionary<int, SpinEdit>();
        var previewSeq = 0;
        var busy = false;
        var suppressRecentEvent = false;

        ReturnLineCommand[] SelectedLines() => qtyInputs
            .Select(kv => new ReturnLineCommand(kv.Key, (int)Math.Round(kv.Value.Value)))
            .Where(l => l.Quantity > 0)
            .ToArray();

        string SettlementNote(SalesReturnReceiptDto dto)
        {
            var rule = Pick(
                "يُخصم مبلغ المرتجع من المتبقي على الفاتورة أولاً، ويُرد أي مبلغ زائد للعميل.",
                "İade tutarı önce faturanın kalan borcundan düşülür, fazlası müşteriye iade edilir.",
                "The return reduces any remaining invoice balance first, and any excess is refunded to the customer.");
            var detail = Pick(
                $"تخفيض المتبقي: {StoreServices.Money(dto.DebtReduction, symbol)}  •  يُرد للعميل: {StoreServices.Money(dto.PayoutAmount, symbol)}",
                $"Kalan borçtan düşülen: {StoreServices.Money(dto.DebtReduction, symbol)}  •  Müşteriye iade: {StoreServices.Money(dto.PayoutAmount, symbol)}",
                $"Balance reduction: {StoreServices.Money(dto.DebtReduction, symbol)}  •  Customer payout: {StoreServices.Money(dto.PayoutAmount, symbol)}");
            return $"{detail}\n{rule}";
        }

        async Task RefreshPreviewAsync()
        {
            var seq = ++previewSeq;
            latestPreview = null;
            if (currentInvoice is null)
            {
                totalValue.Text = StoreServices.Money(0m, symbol);
                breakdownLbl.Text = Pick("ابحث عن فاتورة لبدء الإرجاع.", "İade için bir fatura arayın.", "Search an invoice to begin.");
                confirmBtn.Enabled = false;
                return;
            }
            var lines = SelectedLines();
            if (lines.Length == 0)
            {
                totalValue.Text = StoreServices.Money(0m, symbol);
                breakdownLbl.Text = Pick("حدد كمية واحدة على الأقل لمعاينة المبلغ المسترد.", "İade özeti için en az bir adet girin.", "Enter at least one quantity to preview refund.");
                confirmBtn.Enabled = false;
                return;
            }
            try
            {
                var preview = await _services.Returns.PreviewReturnAsync(
                    new CreateReturnCommand(currentInvoice.InvoiceId, lines, reasonBox.Text.Trim(), _returnRequestId));
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq) return;
                latestPreview = preview;
                totalValue.Text = StoreServices.Money(preview.RefundTotal, symbol);
                breakdownLbl.ForeColor = ThemeTokens.TextPrimary;
                breakdownLbl.Text = string.Join("\n\n", preview.Lines.Select(l =>
                    $"{SampleName(l.ProductNameSnapshot)} ({l.ProductSkuSnapshot}) × {l.Quantity}\n" +
                    Pick($"   خصم مسترد: {StoreServices.Money(l.DiscountShareRefund, symbol)}  •  ضريبة: {StoreServices.Money(l.TaxShareRefund, symbol)}  •  الصافي: {StoreServices.Money(l.LineRefundTotal, symbol)}",
                         $"   İndirim: {StoreServices.Money(l.DiscountShareRefund, symbol)}  •  KDV: {StoreServices.Money(l.TaxShareRefund, symbol)}  •  Tutar: {StoreServices.Money(l.LineRefundTotal, symbol)}",
                         $"   Discount: {StoreServices.Money(l.DiscountShareRefund, symbol)}  •  Tax: {StoreServices.Money(l.TaxShareRefund, symbol)}  •  Net: {StoreServices.Money(l.LineRefundTotal, symbol)}")))
                    + "\n\n" + SettlementNote(preview);
                confirmBtn.Enabled = !busy;
            }
            catch (RuleException ex)
            {
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq) return;
                totalValue.Text = StoreServices.Money(0m, symbol);
                breakdownLbl.ForeColor = ThemeTokens.Rose;
                breakdownLbl.Text = ex.Message;
                confirmBtn.Enabled = false;
            }
            catch (Exception ex)
            {
                Diagnostics.Write("return-preview", ex);
                if (_screenGeneration != generation || IsDisposed || seq != previewSeq) return;
                confirmBtn.Enabled = false;
            }
        }

        void RenderInvoiceLines(ReturnableInvoiceDto? invoice)
        {
            ClearControls(linesHost);
            qtyInputs.Clear();
            currentInvoice = invoice;
            if (invoice is null)
            {
                invoiceHeader.Text = Pick("لم يتم العثور على الفاتورة.", "Fatura bulunamadı.", "Invoice not found.");
                var empty = Theme.Label(Pick("تحقق من رقم الفاتورة أو اختر فاتورة من القائمة.", "Fatura numarasını kontrol edin veya listeden seçin.", "Check the invoice number or pick one from the list."), 10f, false, ThemeTokens.TextMuted);
                empty.Dock = DockStyle.Fill;
                empty.AutoSize = false;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                linesHost.Controls.Add(empty);
                returnAllBtn.Enabled = clearQtyBtn.Enabled = false;
                return;
            }

            var custLabel = invoice.CustomerName ?? Pick("عميل نقدي", "Perakende müşteri", "Walk-in customer");
            invoiceHeader.Text = $"{invoice.InvoiceNumber}   •   {invoice.CreatedAt:dd.MM.yyyy HH:mm}   •   {custLabel}";

            var stack = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = invoice.Lines.Count + 1,
                Dock = DockStyle.Top,
                Height = invoice.Lines.Count * 84 + 8,
                BackColor = ThemeTokens.Surface,
                Margin = Padding.Empty
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (var r = 0; r < invoice.Lines.Count; r++)
                stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            for (var i = 0; i < invoice.Lines.Count; i++)
            {
                var line = invoice.Lines[i];
                var rowPanel = new Card
                {
                    Dock = DockStyle.Top,
                    Height = 76,
                    Padding = new Padding(12, 8, 12, 8),
                    Margin = new Padding(0, 0, 0, 8),
                    BackColor = ThemeTokens.SurfaceElevated
                };
                var cols = Theme.Layout(3, 1);
                Theme.Columns(cols, -100, 124, 118);

                var info = Theme.Layout(1, 2);
                Theme.Rows(info, 28, -100);
                info.Controls.Add(Theme.Label($"{SampleName(line.ProductNameSnapshot)}   ({line.ProductSkuSnapshot})", 10f, true, ThemeTokens.TextPrimary), 0, 0);
                info.Controls.Add(Theme.Label(Pick(
                    $"مباع: {line.SoldQuantity}  •  مرتجع سابقاً: {line.AlreadyReturnedQuantity}  •  متبقي للإرجاع: {line.RemainingReturnableQuantity}",
                    $"Satılan: {line.SoldQuantity}  •  İade edilen: {line.AlreadyReturnedQuantity}  •  Kalan: {line.RemainingReturnableQuantity}",
                    $"Sold: {line.SoldQuantity}  •  Returned: {line.AlreadyReturnedQuantity}  •  Remaining: {line.RemainingReturnableQuantity}"),
                    8.75f, false, line.RemainingReturnableQuantity > 0 ? ThemeTokens.TextMuted : ThemeTokens.Amber), 0, 1);
                cols.Controls.Add(info, 0, 0);

                var unitPrice = Theme.Label(StoreServices.Money(line.UnitNetRefundable, symbol), 9.5f, true, ThemeTokens.Accent);
                unitPrice.Dock = DockStyle.Fill;
                unitPrice.AutoSize = false;
                unitPrice.TextAlign = ContentAlignment.MiddleCenter;
                cols.Controls.Add(unitPrice, 1, 0);

                var spin = new SpinEdit
                {
                    Name = $"ReturnQty_{line.OriginalInvoiceItemId}",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(6, 12, 0, 12),
                    Enabled = line.RemainingReturnableQuantity > 0
                };
                spin.Properties.AutoHeight = false;
                spin.Properties.IsFloatValue = false;
                spin.Properties.MinValue = 0;
                spin.Properties.MaxValue = Math.Max(0, line.RemainingReturnableQuantity);
                spin.Properties.EditMask = "n0";
                spin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
                spin.Properties.Appearance.ForeColor = Theme.Ink;
                spin.Properties.Appearance.Options.UseBackColor = true;
                spin.Properties.Appearance.Options.UseForeColor = true;
                spin.Value = 0;
                spin.EditValueChanged += async (_, _) => await RefreshPreviewAsync();
                cols.Controls.Add(spin, 2, 0);

                rowPanel.Controls.Add(cols);
                stack.Controls.Add(rowPanel, 0, i);
                qtyInputs[line.OriginalInvoiceItemId] = spin;
            }
            linesHost.Controls.Add(stack);

            var hasRemaining = invoice.Lines.Any(l => l.RemainingReturnableQuantity > 0);
            returnAllBtn.Enabled = clearQtyBtn.Enabled = hasRemaining;
        }

        async Task SearchInvoiceAsync(string? rawNumber = null)
        {
            var number = (rawNumber ?? invoiceInput.Text).Trim();
            if (string.IsNullOrWhiteSpace(number)) return;
            invoiceInput.Text = number;
            try
            {
                var found = await _services.Returns.GetReturnableInvoiceAsync(number);
                if (_screenGeneration != generation || IsDisposed) return;
                RenderInvoiceLines(found);
                await RefreshPreviewAsync();
            }
            catch (UnauthorizedAccessException)
            {
                if (_screenGeneration != generation || IsDisposed) return;
                DevExpress.XtraEditors.XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("return-search", ex);
                if (_screenGeneration != generation || IsDisposed) return;
                DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        searchBtn.Click += async (_, _) => await SearchInvoiceAsync();
        invoiceInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchInvoiceAsync();
            }
        };
        recentPicker.SelectedIndexChanged += async (_, _) =>
        {
            if (suppressRecentEvent || recentPicker.SelectedItem is not RecentInvoiceChoice choice) return;
            await SearchInvoiceAsync(choice.Invoice.InvoiceNumber);
        };
        returnAllBtn.Click += (_, _) =>
        {
            if (currentInvoice is null) return;
            foreach (var line in currentInvoice.Lines)
                if (qtyInputs.TryGetValue(line.OriginalInvoiceItemId, out var spin))
                    spin.Value = line.RemainingReturnableQuantity;
        };
        clearQtyBtn.Click += (_, _) =>
        {
            foreach (var spin in qtyInputs.Values) spin.Value = 0;
        };
        confirmBtn.Click += async (_, _) =>
        {
            if (busy || currentInvoice is null) return;
            var lines = SelectedLines();
            if (lines.Length == 0) return;

            var preConfirm = latestPreview is { } p
                ? Pick($"سيتم تسجيل مرتجع للفاتورة {currentInvoice.InvoiceNumber}.\nإجمالي المرتجع: {StoreServices.Money(p.RefundTotal, symbol)}\n{SettlementNote(p)}\n\nهل تريد تأكيد المرتجع؟",
                       $"{currentInvoice.InvoiceNumber} faturası için iade kaydedilecek.\nToplam iade: {StoreServices.Money(p.RefundTotal, symbol)}\n{SettlementNote(p)}\n\nİadeyi onaylıyor musunuz?",
                       $"Record return for invoice {currentInvoice.InvoiceNumber}?\nTotal return: {StoreServices.Money(p.RefundTotal, symbol)}\n{SettlementNote(p)}")
                : Pick("يُخصم مبلغ المرتجع من المتبقي على الفاتورة أولاً، ويُرد أي مبلغ زائد للعميل.\n\nهل تريد تأكيد المرتجع؟",
                       "İade tutarı önce faturanın kalan borcundan düşülür, fazlası müşteriye iade edilir.\n\nİadeyi onaylıyor musunuz?",
                       "The return reduces the remaining invoice balance first, and any excess is refunded to the customer.\n\nConfirm return?");
            if (!Confirm(this, PageReturns, preConfirm)) return;

            busy = true;
            confirmBtn.Enabled = false;
            try
            {
                var receipt = await _services.Returns.CreateReturnAsync(
                    new CreateReturnCommand(currentInvoice.InvoiceId, lines, reasonBox.Text.Trim(), _returnRequestId));
                if (_screenGeneration != generation || IsDisposed) return;
                _returnRequestId = Guid.NewGuid();
                lastReceipt = receipt;
                printBtn.Enabled = true;
                reasonBox.Text = "";
                status.Text = Pick(
                    $"تم تسجيل المرتجع {receipt.ReturnNumber} بمبلغ {StoreServices.Money(receipt.RefundTotal, symbol)}.",
                    $"İade {receipt.ReturnNumber} kaydedildi ({StoreServices.Money(receipt.RefundTotal, symbol)}).",
                    $"Return {receipt.ReturnNumber} saved ({StoreServices.Money(receipt.RefundTotal, symbol)}).");
                var refreshed = await _services.Returns.GetReturnableInvoiceAsync(currentInvoice.InvoiceNumber);
                if (_screenGeneration != generation || IsDisposed) return;
                RenderInvoiceLines(refreshed);
                await RefreshPreviewAsync();
                if (XtraMessageBox.Show(this,
                    Pick($"تم تأكيد المرتجع {receipt.ReturnNumber}.\nإجمالي المرتجع: {StoreServices.Money(receipt.RefundTotal, symbol)}\n{SettlementNote(receipt)}\n\nهل تريد طباعة إيصال المرتجع الآن؟",
                         $"İade {receipt.ReturnNumber} onaylandı.\nToplam iade: {StoreServices.Money(receipt.RefundTotal, symbol)}\n{SettlementNote(receipt)}\n\nİade makbuzunu şimdi yazdırmak ister misiniz?",
                         $"Return {receipt.ReturnNumber} confirmed.\nTotal return: {StoreServices.Money(receipt.RefundTotal, symbol)}\n{SettlementNote(receipt)}\n\nPrint the return receipt now?"),
                    PageReturns, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try { await PrintReturnReceiptAsync(receipt); }
                    catch (Exception printEx)
                    {
                        Diagnostics.Write("return-print-after-save", printEx);
                        if (!IsDisposed)
                            XtraMessageBox.Show(this, Pick(
                                "تم حفظ المرتجع بنجاح، لكن تعذّرت الطباعة الآن. يمكنك إعادة الطباعة من زر طباعة إيصال المرتجع.",
                                "İade kaydedildi ancak makbuz şu an yazdırılamadı. Makbuzu tekrar yazdırmayı deneyin.",
                                "Return was saved, but printing failed. Use the Print return receipt button to try again."),
                                receipt.ReturnNumber, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (RuleException ex)
            {
                if (_screenGeneration != generation || IsDisposed) return;
                XtraMessageBox.Show(this, ex.Message, PageReturns, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (UnauthorizedAccessException)
            {
                if (_screenGeneration != generation || IsDisposed) return;
                XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("return-confirm", ex);
                if (_screenGeneration != generation || IsDisposed) return;
                XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                busy = false;
                if (_screenGeneration == generation && !IsDisposed) confirmBtn.Enabled = SelectedLines().Length > 0;
            }
        };
        printBtn.Click += async (_, _) =>
        {
            if (lastReceipt is null || !printBtn.Enabled) return;
            printBtn.Enabled = false;
            try { await PrintReturnReceiptAsync(lastReceipt); }
            catch (Exception ex)
            {
                Diagnostics.Write("return-print", ex);
                if (!IsDisposed)
                    XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_screenGeneration == generation && !IsDisposed && !printBtn.IsDisposed)
                    printBtn.Enabled = lastReceipt is not null;
            }
        };

        // Load recent invoices for quick selection
        BeginInvoke(new Action(async () =>
        {
            try
            {
                var recent = await _services.Pos.QueryInvoicesAsync(new InvoiceQuery(PageNumber: 1, PageSize: 25));
                if (_screenGeneration != generation || IsDisposed || recentPicker.IsDisposed) return;
                suppressRecentEvent = true;
                recentPicker.Properties.Items.Clear();
                foreach (var inv in recent.Items)
                    recentPicker.Properties.Items.Add(new RecentInvoiceChoice(inv, symbol));
                suppressRecentEvent = false;
            }
            catch (Exception ex) { Diagnostics.Write("return-recent-load", ex); }
        }));

        return root;
    }

    private sealed record RecentInvoiceChoice(RecentInvoiceRowDto Invoice, string Symbol)
    {
        public override string ToString() =>
            $"{Invoice.InvoiceNumber}  •  {Invoice.CreatedAt:dd.MM HH:mm}  •  {StoreServices.Money(Invoice.NetTotal, Symbol)}";
    }
}
