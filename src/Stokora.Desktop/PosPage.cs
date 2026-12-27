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
    private readonly List<CheckoutLineCommand> _posCart = [];
    private readonly List<PaymentLineCommand> _posPayments = [];
    private decimal _posDiscount;
    private int? _posCustomerId;
    private Guid _posRequestId = Guid.NewGuid();

    private void AddItemToPosCart(int productId, int qty)
    {
        var idx = _posCart.FindIndex(l => l.ProductId == productId);
        if (idx >= 0) _posCart[idx] = _posCart[idx] with { Quantity = _posCart[idx].Quantity + qty };
        else _posCart.Add(new CheckoutLineCommand(productId, qty));
    }

    private Control PosPage(int generation)
    {
        var root = PageLayout(84, 46, -100);
        root.Controls.Add(new WorkspaceBanner(PagePos, Pick(
            "مسح الباركود، السلة، الدفع الجزئي والآجل، والفواتير الرسمية",
            "Barkod okutma, sepet, parçalı/veresiye ödeme ve resmi fatura",
            "Barcode entry, cart, partial/credit payments, and printable invoices")), 0, 0);

        var tabs = Theme.Flow();
        tabs.Controls.Add(Button(Pick("بيع جديد (POS)", "Yeni satış", "New sale"), 142, "pos",
            () => { _posHistoryTab = false; Display(Page.Pos); }, _posHistoryTab ? "secondary" : "primary"));
        tabs.Controls.Add(Button(Pick("سجل الفواتير", "Fatura geçmişi", "Invoices"), 140, "file",
            () => { _posHistoryTab = true; Display(Page.Pos); }, _posHistoryTab ? "primary" : "secondary"));
        root.Controls.Add(tabs, 0, 1);

        root.Controls.Add(_posHistoryTab ? InvoicesHistoryView(generation) : PosCheckoutView(generation), 0, 2);
        return root;
    }

    private async Task PrintInvoiceAsync(InvoiceReceiptDto receipt)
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
            using var report = new InvoiceReport(receipt, CurrentStore, logo);
            logo = null;
            using var tool = new ReportPrintTool(report);
            tool.ShowPreviewDialog();
        }
        finally { logo?.Dispose(); }
    }

    private Control PosCheckoutView(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canDiscount = Permissions.CanApplyDiscounts;
        var previewSeq = 0;
        CheckoutPreviewDto? latestPreview = null;
        var productCache = new Dictionary<int, ProductCardDto>();
        var busy = false;

        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -56, 14, -44);

        // LEFT: Barcode scanner + search + clickable product grid
        var leftCard = new Card { Padding = new Padding(14) };
        var leftLayout = Theme.Layout(1, 3);
        Theme.Rows(leftLayout, 42, 42, -100);

        FlowLayoutPanel cartList = null!;
        SpinEdit payAmount = null!, discSpin = null!;
        LookUpEdit custLookup = null!;
        Label totalsText = null!;
        StoreCommand completeBtn = null!, addPayBtn = null!, fullCashBtn = null!, fullCardBtn = null!;

        var scanRow = Theme.Layout(2, 1);
        Theme.Columns(scanRow, -100, 112);
        var barcodeBox = EditDialog.Editor("", 64);
        barcodeBox.Properties.NullValuePrompt = Pick("امسح الباركود أو SKU ثم Enter (F2)", "Barkod veya SKU girin + Enter (F2)", "Scan barcode or SKU + Enter (F2)");
        barcodeBox.Dock = DockStyle.Top;
        var scanBtn = Button(Pick("إضافة", "Ekle", "Add"), 102, "plus", async () => await ScanBarcodeAsync(), "primary");
        scanBtn.Dock = DockStyle.Top;
        scanBtn.Height = 34;
        scanRow.Controls.Add(barcodeBox, 0, 0);
        scanRow.Controls.Add(scanBtn, 1, 0);
        leftLayout.Controls.Add(scanRow, 0, 0);
        _focusBarcodeAction = () => { if (!barcodeBox.IsDisposed) barcodeBox.Focus(); };

        var filterRow = Theme.Layout(2, 1);
        Theme.Columns(filterRow, -62, -38);
        var searchBox = new DevExpress.XtraEditors.SearchControl { Height = 34, Margin = new Padding(0, 2, 8, 0), Dock = DockStyle.Top };
        searchBox.Properties.AutoHeight = false;
        searchBox.Properties.NullValuePrompt = Pick("بحث عن منتج...", "Ürün ara...", "Search products...");
        searchBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        searchBox.Properties.Appearance.ForeColor = Theme.Ink;
        var allCat = new CategoryView(0, Words.Get("Tüm kategoriler"), 0);
        var catPicker = EditDialog.Choices(new[] { allCat }.Concat(_categories));
        catPicker.Dock = DockStyle.Top;
        filterRow.Controls.Add(searchBox, 0, 0);
        filterRow.Controls.Add(catPicker, 1, 0);
        leftLayout.Controls.Add(filterRow, 0, 1);

        var catalogFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            BackColor = Theme.Surface,
            Padding = new Padding(2)
        };
        var catalogPages = new PageNavigator("Checkout", catalogFlow);
        leftLayout.Controls.Add(catalogPages.View, 0, 2);
        leftCard.Controls.Add(leftLayout);
        split.Controls.Add(leftCard, 0, 0);

        // RIGHT: Cart, Customer, Discount, Mixed/Partial Payments, Official Totals Preview
        var rightCard = new Card { Padding = new Padding(14) };
        var rightLayout = Theme.Layout(1, 7);
        Theme.Rows(rightLayout, 32, -100, 42, 42, 74, 128, 44);

        // Also reset the fields shown to the cashier, not just the cart backing state.
        void ClearSale()
        {
            _posCart.Clear();
            _posPayments.Clear();
            _posCustomerId = null;
            _posDiscount = 0;
            _posRequestId = Guid.NewGuid();
            latestPreview = null;
            custLookup.EditValue = null;
            discSpin.Value = 0;
            payAmount.Value = 0m;
        }

        var clearCart = Button(Pick("تفريغ السلة", "Temizle", "Clear"), 110, "", () =>
        {
            ClearSale();
            RenderCart();
            _ = RefreshPreviewAsync();
        }, "link");
        rightLayout.Controls.Add(SectionTitle(Pick("سلة البيع الحالية", "Aktif sepet", "Active cart"), clearCart), 0, 0);

        cartList = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = false,
            FlowDirection = FlowDirection.TopDown,
            BackColor = ThemeTokens.SurfaceSubtle,
            Padding = new Padding(6)
        };
        rightLayout.Controls.Add(cartList, 0, 1);

        // Customer selector + quick create
        var custRow = Theme.Layout(3, 1);
        Theme.Columns(custRow, 70, -100, 96);
        custRow.Controls.Add(Theme.Label(Pick("العميل:", "Müşteri:", "Customer:"), 9f, true, ThemeTokens.TextMuted), 0, 0);
        custLookup = new LookUpEdit { Height = 32, Dock = DockStyle.Top };
        custLookup.Properties.AutoHeight = false;
        custLookup.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        custLookup.Properties.Appearance.ForeColor = Theme.Ink;
        custLookup.Properties.Appearance.Options.UseBackColor = true;
        custLookup.Properties.Appearance.Options.UseForeColor = true;
        custLookup.Properties.DisplayMember = nameof(CustomerSummaryDto.Name);
        custLookup.Properties.ValueMember = nameof(CustomerSummaryDto.Id);
        custLookup.Properties.Columns.Add(new LookUpColumnInfo(nameof(CustomerSummaryDto.Name), Pick("العميل", "Müşteri", "Customer")));
        custLookup.Properties.ShowHeader = false;
        custLookup.Properties.ShowFooter = false;
        custLookup.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        custLookup.Properties.NullText = Pick("عميل نقدي", "Perakende", "Walk-in");
        custLookup.EditValue = _posCustomerId;
        var addCustBtn = Button(Pick("+ عميل", "+ Yeni", "+ New"), 86, "", async () =>
        {
            using var dlg = new CustomerDialog(_services, null);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await LoadCustomersAsync(dlg.SavedCustomerId);
        });
        addCustBtn.Height = 32;
        custRow.Controls.Add(custLookup, 1, 0);
        custRow.Controls.Add(addCustBtn, 2, 0);
        rightLayout.Controls.Add(custRow, 0, 2);

        // Discount row
        var discRow = Theme.Layout(2, 1);
        Theme.Columns(discRow, -46, -54);
        discRow.Controls.Add(Theme.Label(Pick($"الخصم ({symbol}):", $"İndirim ({symbol}):", $"Discount ({symbol}):"), 9f, true, ThemeTokens.TextMuted), 0, 0);
        discSpin = new SpinEdit { Height = 32, Dock = DockStyle.Top, Enabled = canDiscount, Value = _posDiscount };
        discSpin.Properties.AutoHeight = false;
        discSpin.Properties.IsFloatValue = true;
        discSpin.Properties.MinValue = 0;
        discSpin.Properties.MaxValue = 9_999_999m;
        discSpin.Properties.EditMask = "N2";
        discSpin.Properties.Appearance.BackColor = canDiscount ? ThemeTokens.SurfaceSubtle : ThemeTokens.Canvas;
        discSpin.Properties.Appearance.ForeColor = Theme.Ink;
        discSpin.Properties.Appearance.Options.UseBackColor = true;
        discSpin.Properties.Appearance.Options.UseForeColor = true;
        discRow.Controls.Add(discSpin, 1, 0);
        rightLayout.Controls.Add(discRow, 0, 3);

        // Mixed / Partial Payments panel
        var payBox = Theme.Layout(1, 2);
        Theme.Rows(payBox, 36, -100);
        var payInputRow = Theme.Layout(3, 1);
        Theme.Columns(payInputRow, -38, -36, -26);
        var methodCombo = EditDialog.Choices(Enum.GetValues<PaymentMethod>().Select(PaymentMethodLabel).ToArray());
        methodCombo.Dock = DockStyle.Top;
        payAmount = new SpinEdit { Height = 32, Dock = DockStyle.Top, Value = 0m };
        payAmount.Properties.AutoHeight = false;
        payAmount.Properties.IsFloatValue = true;
        payAmount.Properties.MinValue = 0m;
        payAmount.Properties.MaxValue = 99_999_999m;
        payAmount.Properties.EditMask = "N2";
        payAmount.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        payAmount.Properties.Appearance.ForeColor = Theme.Ink;
        payAmount.Properties.Appearance.Options.UseBackColor = true;
        payAmount.Properties.Appearance.Options.UseForeColor = true;
        addPayBtn = Button(Pick("+ دفعة", "+ Ekle", "+ Pay"), 84, "", async () =>
        {
            var amount = decimal.Round(payAmount.Value, 2, MidpointRounding.AwayFromZero);
            if (latestPreview == null || amount <= 0) return;
            if (amount > latestPreview.RemainingCreditBalance)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("الدفعة أكبر من المبلغ المتبقي.", "Ödeme kalan tutarı aşıyor.", "Payment exceeds the remaining balance."),
                    PagePos, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var method = Enum.GetValues<PaymentMethod>()[methodCombo.SelectedIndex];
            _posPayments.Add(new PaymentLineCommand(method, amount));
            await RefreshPreviewAsync();
        });
        addPayBtn.Height = 32;
        payInputRow.Controls.Add(methodCombo, 0, 0);
        payInputRow.Controls.Add(payAmount, 1, 0);
        payInputRow.Controls.Add(addPayBtn, 2, 0);
        payBox.Controls.Add(payInputRow, 0, 0);

        var payQuickRow = Theme.Flow();
        fullCashBtn = Button(Pick("نقدي كامل", "Tam nakit", "Full cash"), 102, "", async () =>
        {
            if (latestPreview is null) return;
            _posPayments.Clear();
            if (latestPreview.NetTotal > 0) _posPayments.Add(new PaymentLineCommand(PaymentMethod.Cash, latestPreview.NetTotal));
            await RefreshPreviewAsync();
        });
        fullCardBtn = Button(Pick("بطاقة كاملة", "Tam kart", "Full card"), 102, "", async () =>
        {
            if (latestPreview is null) return;
            _posPayments.Clear();
            if (latestPreview.NetTotal > 0) _posPayments.Add(new PaymentLineCommand(PaymentMethod.Card, latestPreview.NetTotal));
            await RefreshPreviewAsync();
        });
        var creditBtn = Button(Pick("آجل (بلا دفع)", "Veresiye", "On credit"), 108, "", async () =>
        {
            _posPayments.Clear();
            await RefreshPreviewAsync();
        });
        fullCashBtn.Height = fullCardBtn.Height = creditBtn.Height = 30;
        payQuickRow.Controls.AddRange([fullCashBtn, fullCardBtn, creditBtn]);
        payBox.Controls.Add(payQuickRow, 0, 1);
        rightLayout.Controls.Add(payBox, 0, 4);

        // Official Totals Box (populated ONLY by PreviewCheckoutAsync!)
        var totalsPanel = new Card { Padding = new Padding(12, 8, 12, 8), BackColor = ThemeTokens.SurfaceSubtle, AccentBorder = true };
        totalsText = Theme.Label(Pick("أضف منتجاً للسلة لعرض الإجمالي الرسمي", "Resmi toplam için ürün ekleyin", "Add products to see official totals"), 9.25f, false, ThemeTokens.TextMuted);
        totalsText.AutoSize = false;
        totalsText.Dock = DockStyle.Fill;
        totalsPanel.Controls.Add(totalsText);
        rightLayout.Controls.Add(totalsPanel, 0, 5);

        completeBtn = Button(Pick("إتمام البيع وطباعة الفاتورة", "Satışı tamamla ve yazdır", "Complete sale && print"), 260, "check", async () =>
        {
            if (busy || _posCart.Count == 0 || latestPreview == null) return;
            busy = true;
            split.Enabled = false;
            completeBtn.Enabled = false;
            try
            {
                var cmd = BuildCheckoutCommand();
                var receipt = await _services.Pos.CompleteSaleAsync(cmd);
                if (cmd.RequestId != _posRequestId) return;
                if (IsDisposed || split.IsDisposed)
                {
                    _posCart.Clear();
                    _posPayments.Clear();
                    _posRequestId = Guid.NewGuid();
                    _posDiscount = 0;
                    _posCustomerId = null;
                    return;
                }
                ClearSale();
                status.Text = Pick($"تم إصدار الفاتورة {receipt.InvoiceNumber}", $"{receipt.InvoiceNumber} kaydedildi", $"Invoice {receipt.InvoiceNumber} completed");
                await LoadCatalogAsync(catalogPages.Current);
                if (IsDisposed || split.IsDisposed) return;
                RenderCart();
                await RefreshPreviewAsync();
                try { await PrintInvoiceAsync(receipt); }
                catch (Exception printError)
                {
                    Diagnostics.Write("sale-print", printError);
                    DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("تم حفظ البيع. أعد الطباعة من سجل الفواتير.", "Satış kaydedildi. Fatura geçmişinden tekrar yazdırın.",
                        "Sale saved. Reprint from invoice history."), receipt.InvoiceNumber, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (RuleException ex) { DevExpress.XtraEditors.XtraMessageBox.Show(this, ex.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (UnauthorizedAccessException) { DevExpress.XtraEditors.XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (Exception ex)
            {
                Diagnostics.Write("pos-complete", ex);
                DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                busy = false;
                if (!split.IsDisposed)
                {
                    split.Enabled = true;
                    if (_posCart.Count > 0) await RefreshPreviewAsync();
                }
            }
        }, "receive");
        completeBtn.Dock = DockStyle.Fill;
        completeBtn.Enabled = false;
        rightLayout.Controls.Add(completeBtn, 0, 6);

        rightCard.Controls.Add(rightLayout);
        split.Controls.Add(rightCard, 2, 0);

        CheckoutCommand BuildCheckoutCommand() => new(
            _posCart.ToArray(),
            canDiscount ? decimal.Round(_posDiscount, 2, MidpointRounding.AwayFromZero) : 0m,
            _posPayments.ToArray(),
            _posCustomerId,
            _posRequestId);

        void RenderCart()
        {
            cartList.SuspendLayout();
            ClearControls(cartList);
            var rowW = Math.Max(220, cartList.ClientSize.Width - 26);
            if (_posCart.Count == 0)
            {
                cartList.Controls.Add(Theme.Label(Pick("السلة فارغة — انقر على أي منتج لإضافته", "Sepet boş — eklemek için ürüne tıklayın", "Cart is empty — click any product to add"), 9f, false, ThemeTokens.TextMuted));
            }
            foreach (var line in _posCart.ToArray())
            {
                productCache.TryGetValue(line.ProductId, out var p);
                var row = new Panel { Width = rowW, Height = 44, BackColor = ThemeTokens.Surface, Margin = new Padding(0, 0, 0, 4), Padding = new Padding(8, 4, 8, 4) };
                var rl = Theme.Layout(4, 1);
                Theme.Columns(rl, -100, 30, 36, 30);
                var quoted = latestPreview?.Lines.FirstOrDefault(l => l.ProductId == line.ProductId);
                var title = p?.Name ?? (quoted == null ? "…" : SampleName(quoted.ProductName));
                var nm = Theme.Label($"{title}  ({StoreServices.Money(p?.SalePrice ?? quoted?.UnitSalePrice ?? 0m, symbol)})", 8.8f, true);
                nm.AutoSize = false; nm.Dock = DockStyle.Fill; nm.AutoEllipsis = true;
                var minus = Button("−", 28, "", async () =>
                {
                    var idx = _posCart.FindIndex(x => x.ProductId == line.ProductId);
                    if (idx < 0) return;
                    if (_posCart[idx].Quantity <= 1) _posCart.RemoveAt(idx);
                    else _posCart[idx] = _posCart[idx] with { Quantity = _posCart[idx].Quantity - 1 };
                    if (_posCart.Count == 0) ClearSale();
                    RenderCart();
                    await RefreshPreviewAsync();
                });
                minus.Height = 28;
                var qtyLbl = Theme.Label(line.Quantity.ToString(), 9.5f, true);
                qtyLbl.AutoSize = false; qtyLbl.Dock = DockStyle.Fill; qtyLbl.TextAlign = ContentAlignment.MiddleCenter;
                var plus = Button("+", 28, "", async () =>
                {
                    var max = p?.Balance ?? int.MaxValue;
                    if (line.Quantity >= max) return;
                    AddItemToPosCart(line.ProductId, 1);
                    RenderCart();
                    await RefreshPreviewAsync();
                });
                plus.Height = 28;
                rl.Controls.Add(nm, 0, 0);
                rl.Controls.Add(minus, 1, 0);
                rl.Controls.Add(qtyLbl, 2, 0);
                rl.Controls.Add(plus, 3, 0);
                row.Controls.Add(rl);
                cartList.Controls.Add(row);
            }
            cartList.ResumeLayout(true);
        }

        async Task RefreshPreviewAsync()
        {
            if (IsDisposed || split.IsDisposed || _screenGeneration != generation) return;
            var seq = ++previewSeq;
            completeBtn.Enabled = addPayBtn.Enabled = fullCardBtn.Enabled = fullCashBtn.Enabled = false;
            if (_posCart.Count == 0)
            {
                latestPreview = null;
                totalsText.ForeColor = ThemeTokens.TextMuted;
                totalsText.Text = Pick("أضف منتجاً للسلة لعرض الإجمالي الرسمي", "Resmi toplam için ürün ekleyin", "Add products to see official totals");
                completeBtn.Enabled = false;
                return;
            }
            try
            {
                var quote = await _services.Pos.PreviewCheckoutAsync(BuildCheckoutCommand());
                if (seq != previewSeq || _screenGeneration != generation || IsDisposed || totalsText.IsDisposed) return;
                latestPreview = quote;
                // A cart can contain items outside the visible page or restored after changing language.
                if (quote.Lines.Any(l => !productCache.ContainsKey(l.ProductId))) RenderCart();
                payAmount.Value = quote.RemainingCreditBalance > 0 ? quote.RemainingCreditBalance : quote.NetTotal;
                var lines = new List<string>
                {
                    $"{Pick("المجموع الفرعي", "Ara toplam", "Subtotal")}: {StoreServices.Money(quote.GrossSubtotal, symbol)}   |   {Pick("الخصم", "İndirim", "Discount")}: {StoreServices.Money(quote.DiscountAmount, symbol)}",
                    $"{Pick("الضريبة", "KDV", "Tax")}: {StoreServices.Money(quote.TaxAmount, symbol)}   |   {Pick("الإجمالي", "Toplam", "Total")}: {StoreServices.Money(quote.NetTotal, symbol)}",
                    $"{Pick("المدفوع", "Ödenen", "Paid")}: {StoreServices.Money(quote.PaidTotal, symbol)}   |   {Pick("المتبقي (آجل)", "Kalan", "Due")}: {StoreServices.Money(quote.RemainingCreditBalance, symbol)}"
                };
                if (quote.EstimatedGrossProfit.HasValue && quote.TotalCogs.HasValue)
                    lines.Add($"{Pick("مجمل الربح التقديري", "Tahmini brüt kâr", "Est. gross profit")}: {StoreServices.Money(quote.EstimatedGrossProfit.Value, symbol)}");
                if (_posPayments.Count > 0)
                    lines.Add(string.Join(" • ", _posPayments.Select(p => $"{PaymentMethodLabel(p.Method)} {StoreServices.Money(p.Amount, symbol)}")));
                var missingCustomer = quote.RemainingCreditBalance > 0 && !_posCustomerId.HasValue;
                if (missingCustomer)
                    lines.Add(Pick("⚠ اختر عميلاً لتسجيل البيع الآجل", "⚠ Veresiye için müşteri seçin", "⚠ Select a customer for credit balance"));

                totalsText.ForeColor = missingCustomer ? Theme.Amber : Theme.Ink;
                totalsText.Text = string.Join(Environment.NewLine, lines);
                addPayBtn.Enabled = !busy && quote.RemainingCreditBalance > 0;
                fullCashBtn.Enabled = fullCardBtn.Enabled = !busy;
                completeBtn.Enabled = !busy && !missingCustomer;
            }
            catch (RuleException ex)
            {
                if (seq != previewSeq || IsDisposed || totalsText.IsDisposed) return;
                latestPreview = null;
                totalsText.ForeColor = Theme.Red;
                totalsText.Text = ex.Message;
                completeBtn.Enabled = false;
            }
            catch (Exception ex)
            {
                Diagnostics.Write("pos-preview", ex);
                if (seq != previewSeq || IsDisposed || totalsText.IsDisposed) return;
                latestPreview = null;
                totalsText.ForeColor = Theme.Red;
                totalsText.Text = Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin.");
                completeBtn.Enabled = false;
            }
        }

        async Task ScanBarcodeAsync()
        {
            var code = barcodeBox.Text.Trim();
            if (code.Length == 0 || busy) return;
            try
            {
                var found = await _services.Catalog.FindByBarcodeOrSkuAsync(code);
                if (busy || _screenGeneration != generation || barcodeBox.IsDisposed) return;
                if (found is null)
                {
                    DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("لم يُعثر على صنف بهذا الباركود أو SKU.", "Bu barkod veya SKU bulunamadı.", "No product found for that barcode or SKU."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (found.Archived || found.SalePrice <= 0 || found.Balance <= 0)
                {
                    DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("هذا الصنف غير جاهز للبيع (تحقق من السعر والرصيد).", "Bu ürün satışa hazır değil (fiyat ve stoğu kontrol edin).", "This product is not ready for sale (check price and stock)."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                productCache[found.Id] = found with { Name = SampleName(found.Name) };
                AddItemToPosCart(found.Id, 1);
                barcodeBox.Text = "";
                RenderCart();
                await RefreshPreviewAsync();
                barcodeBox.Focus();
            }
            catch (Exception ex)
            {
                Diagnostics.Write("pos-scan", ex);
                if (!IsDisposed)
                    XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        async Task LoadCustomersAsync(int? selectId = null)
        {
            try
            {
                var customers = await PageNavigator.AllAsync(n => _services.Parties.GetCustomersAsync(null, n, 250));
                if (_screenGeneration != generation || IsDisposed || custLookup.IsDisposed) return;
                var retainedId = selectId ?? _posCustomerId;
                custLookup.Properties.DataSource = customers;
                custLookup.EditValue = retainedId;
            }
            catch (Exception ex) { Diagnostics.Write("pos-customers", ex); }
        }

        async Task LoadCatalogAsync(int page = 1, bool typing = false)
        {
            try
            {
                var catId = (catPicker.SelectedItem as CategoryView)?.Id;
                var result = await catalogPages.ReadAsync(page, n => _services.Catalog.QueryAsync(new ProductQuery(
                    Search: string.IsNullOrWhiteSpace(searchBox.Text) ? null : searchBox.Text.Trim(),
                    CategoryId: catId is > 0 ? catId : null,
                    IncludeArchived: false,
                    PageNumber: n, PageSize: 24)), typing);
                if (result == null || _screenGeneration != generation || IsDisposed || catalogFlow.IsDisposed) return;

                catalogFlow.SuspendLayout();
                catalogFlow.AutoScrollPosition = Point.Empty;
                ClearControls(catalogFlow);

                var avail = Math.Max(340, catalogFlow.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 10);
                var cols = Math.Max(2, avail / 176);
                var tileWidth = Math.Clamp((avail / cols) - 10, 148, 178);
                foreach (var raw in result.Items)
                {
                    var p = _isDemo ? raw with { Name = SampleName(raw.Name) } : raw;
                    productCache[p.Id] = p;
                    var ready = p.SalePrice > 0 && p.Balance > 0;
                    var tile = new Card { Width = tileWidth, Height = 162, Dock = DockStyle.None, Margin = new Padding(4), Padding = new Padding(9), Cursor = ready ? Cursors.Hand : Cursors.Default };
                    var tl = Theme.Layout(1, 3);
                    Theme.Rows(tl, 77, 37, -100);
                    var pic = new ProductPhoto();
                    var nameLbl = Theme.Label(p.Name, 8.6f, true, ready ? Theme.Ink : ThemeTokens.TextSoft);
                    nameLbl.AutoSize = false; nameLbl.Dock = DockStyle.Fill; nameLbl.AutoEllipsis = true;
                    var foot = Theme.Layout(2, 1);
                    Theme.Columns(foot, -58, -42);
                    var priceStr = p.SalePrice > 0 ? StoreServices.Money(p.SalePrice, symbol) : Pick("بلا سعر", "Fiyatsız", "No price");
                    foot.Controls.Add(Theme.Label(priceStr, 8.6f, true, p.SalePrice > 0 ? Theme.Teal : Theme.Amber), 0, 0);
                    foot.Controls.Add(new Badge(p.Balance.ToString(), p.Balance == 0 ? Theme.Red : Theme.Primary, p.Balance == 0 ? Theme.RedTint : Theme.VioletTint) { Dock = DockStyle.Fill }, 1, 0);
                    tl.Controls.Add(pic, 0, 0);
                    tl.Controls.Add(nameLbl, 0, 1);
                    tl.Controls.Add(foot, 0, 2);
                    tile.Controls.Add(tl);

                    void ClickProduct()
                    {
                        if (!ready)
                        {
                            DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("هذا الصنف يحتاج سعراً ورصيداً متاحاً قبل البيع.", "Satış için fiyat ve stok gerekir.", "Product needs a price and available stock before selling."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        AddItemToPosCart(p.Id, 1);
                        RenderCart();
                        _ = RefreshPreviewAsync();
                    }

                    tile.Click += (_, _) => ClickProduct();
                    foreach (Control c in new Control[] { tl, pic, nameLbl, foot }) c.Click += (_, _) => ClickProduct();
                    catalogFlow.Controls.Add(tile);

                    if (p.ThumbnailRelativePath is { Length: > 0 } thumb)
                    {
                        _ = pic.LoadThumbnailAsync(_services.Images, thumb);
                    }
                }
                catalogFlow.ResumeLayout(true);
            }
            catch (Exception ex) { Diagnostics.Write("pos-catalog", ex); }
        }

        barcodeBox.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ScanBarcodeAsync(); } };
        catalogPages.Navigate = n => LoadCatalogAsync(n);
        searchBox.TextChanged += async (_, _) => await LoadCatalogAsync(1, true);
        catPicker.SelectedIndexChanged += async (_, _) => await LoadCatalogAsync();
        custLookup.EditValueChanged += async (_, _) => { _posCustomerId = custLookup.EditValue as int?; await RefreshPreviewAsync(); };
        discSpin.EditValueChanged += async (_, _) => { _posDiscount = discSpin.Value; await RefreshPreviewAsync(); };

        BeginInvoke(new Action(async () =>
        {
            if (_screenGeneration != generation || IsDisposed) return;
            await LoadCustomersAsync();
            if (split.IsDisposed || _screenGeneration != generation) return;
            await LoadCatalogAsync();
            if (split.IsDisposed || _screenGeneration != generation) return;
            RenderCart();
            await RefreshPreviewAsync();
        }));
        return split;
    }

    private Control InvoicesHistoryView(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var showProfit = Permissions.CanViewCostAndProfit;
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 48, -100, 44);

        var filters = Theme.Layout(3, 1);
        Theme.Columns(filters, -100, 190, 120);
        var search = new DevExpress.XtraEditors.SearchControl { Height = 34, Dock = DockStyle.Top, Margin = new Padding(0, 2, 8, 0) };
        search.Name = "InvoiceSearch";
        search.Properties.AutoHeight = false;
        search.Properties.NullValuePrompt = Pick("رقم الفاتورة أو اسم العميل...", "Fatura no veya müşteri ara...", "Invoice # or customer...");
        var mode = EditDialog.Choices(new[] { Pick("كل الفواتير", "Tüm faturalar", "All invoices"), Pick("الآجلة / غير المسددة", "Ödenmemiş / veresiye", "Unpaid / credit") });
        mode.Name = "InvoiceMode";
        mode.Dock = DockStyle.Top;
        var countLbl = Theme.Label("", 9, true, Theme.Muted);
        countLbl.Anchor = AnchorStyles.Right;
        filters.Controls.Add(search, 0, 0);
        filters.Controls.Add(mode, 1, 0);
        filters.Controls.Add(countLbl, 2, 0);
        rows.Controls.Add(filters, 0, 0);

        var grid = Table();
        grid.Name = "InvoiceGrid";
        Column(grid, "no", Pick("رقم الفاتورة", "FATURA NO", "INVOICE #"), 21, 177);
        grid.AddColumn("date", Words.Get("TARİH"), 17, 144, typeof(DateTime), "dd.MM.yyyy HH:mm");
        grid.View.Columns["no"].AppearanceCell.Font = Theme.Font(9);
        grid.View.Columns["date"].AppearanceCell.Font = Theme.Font(9);
        Column(grid, "customer", Pick("العميل", "MÜŞTERİ", "CUSTOMER"), 18, 96);
        Column(grid, "total", Pick("الإجمالي", "TOPLAM", "TOTAL"), 13, 82);
        Column(grid, "paid", Pick("المدفوع", "ÖDENEN", "PAID"), 13, 80);
        Column(grid, "debt", Pick("المتبقي", "KALAN", "DUE"), 13, 80);
        if (showProfit) Column(grid, "profit", Pick("مجمل الربح", "BRÜT KÂR", "GROSS PROFIT"), 14, 88);
        var wrap = WithEmpty(grid, 0, Pick("لا توجد فواتير مسجلة بعد.", "Henüz kayıtlı fatura yok.", "No invoices recorded yet."));
        var invoicePages = new PageNavigator("Invoice", wrap);
        rows.Controls.Add(invoicePages.View, 0, 1);

        var actions = Theme.Flow();
        StoreCommand printBtn = null!;
        printBtn = Button(Pick("معاينة وطباعة الفاتورة", "Faturayı görüntüle / yazdır", "View && print invoice"), 200, "file", async () =>
        {
            if (!printBtn.Enabled || grid.Selected<RecentInvoiceRowDto>() is not { } row) return;
            printBtn.Enabled = false;
            try
            {
                var receipt = await _services.Pos.GetInvoiceAsync(row.InvoiceId);
                if (receipt is not null) await PrintInvoiceAsync(receipt);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("invoice-print", ex);
                if (!IsDisposed)
                    XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_screenGeneration == generation && !IsDisposed && !printBtn.IsDisposed)
                    printBtn.Enabled = grid.RowCount > 0;
            }
        }, "primary");
        printBtn.Enabled = false;
        actions.Controls.Add(printBtn);
        rows.Controls.Add(actions, 0, 2);

        async Task ReloadAsync(int page = 1, bool typing = false)
        {
            try
            {
                printBtn.Enabled = false;
                var res = await invoicePages.ReadAsync(page, n => _services.Pos.QueryInvoicesAsync(new InvoiceQuery(
                    Search: string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim(),
                    UnpaidOnly: mode.SelectedIndex == 1,
                    PageNumber: n, PageSize: 30)), typing);
                if (res == null || _screenGeneration != generation || IsDisposed || grid.IsDisposed) return;
                grid.LoadRows(res.Items, i => showProfit
                    ? [i.InvoiceNumber, i.CreatedAt, i.CustomerName ?? "—",
                       StoreServices.Money(i.NetTotal, symbol), StoreServices.Money(i.PaidAmount, symbol),
                       StoreServices.Money(i.RemainingDebt, symbol), i.GrossProfit is decimal gp ? StoreServices.Money(gp, symbol) : "—"]
                    : [i.InvoiceNumber, i.CreatedAt, i.CustomerName ?? "—",
                       StoreServices.Money(i.NetTotal, symbol), StoreServices.Money(i.PaidAmount, symbol),
                       StoreServices.Money(i.RemainingDebt, symbol)]);
                var start = res.TotalCount == 0 ? 0 : (res.PageNumber - 1) * res.PageSize + 1;
                countLbl.Text = res.TotalCount == 0 ? "0" : $"\u200E{start}–{start + res.Items.Count - 1} / {res.TotalCount}";
                UpdateEmpty(wrap, grid);
                printBtn.Enabled = res.Items.Count > 0;
            }
            catch (Exception ex) { Diagnostics.Write("invoices-query", ex); }
        }

        invoicePages.Navigate = n => ReloadAsync(n);
        search.TextChanged += async (_, _) => await ReloadAsync(1, true);
        mode.SelectedIndexChanged += async (_, _) => await ReloadAsync();
        grid.RowActivated += (_, _) => printBtn.PerformClick();
        card.Controls.Add(rows);
        BeginInvoke(new Action(async () => { if (_screenGeneration == generation && !IsDisposed) await ReloadAsync(); }));
        return card;
    }
}
