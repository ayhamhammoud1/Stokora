using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Adapters;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control PurchasesPage(int generation)
    {
        var root = PageLayout(88, 46, -100);
        root.Controls.Add(new WorkspaceBanner(PagePurchases, Pick(
            "إدارة الموردين والمديونية، أوامر الشراء، الاستلام الكلي والجزئي وتحديث متوسط التكلفة",
            "Tedarikçiler, borç takibi, satın alma siparişleri ve tam/kısmi mal kabul",
            "Manage suppliers, payables, purchase orders, and full/partial stock receiving")), 0, 0);

        var tabs = Theme.Flow();
        tabs.Controls.Add(Button(Pick("أوامر الشراء والاستلام", "Satın alma siparişleri", "Purchase orders"), 184, "truck",
            () => { _purchasesOrdersTab = true; Display(Page.Purchases); }, _purchasesOrdersTab ? "primary" : "secondary"));
        tabs.Controls.Add(Button(Pick("الموردون والمديونية", "Tedarikçiler ve borç", "Suppliers && payables"), 184, "users",
            () => { _purchasesOrdersTab = false; Display(Page.Purchases); }, _purchasesOrdersTab ? "secondary" : "primary"));
        root.Controls.Add(tabs, 0, 1);

        root.Controls.Add(_purchasesOrdersTab ? PurchaseOrdersTabView(generation) : SuppliersPayablesTabView(generation), 0, 2);
        return root;
    }

    private Control PurchaseOrdersTabView(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canReceive = Permissions.CanManageInventory;
        var canPay = Permissions.CanManagePayments;

        var card = new Card();
        var outer = Theme.Layout(1, 3);
        Theme.Rows(outer, 48, -52, -48);

        var bar = Theme.Layout(2, 1);
        Theme.Columns(bar, 270, -100);
        var supplierFilter = new ComboBoxEdit { Name = "PoSupplierFilter", Dock = DockStyle.Top, Height = 34 };
        supplierFilter.Properties.AutoHeight = false;
        supplierFilter.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        supplierFilter.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        supplierFilter.Properties.Appearance.ForeColor = Theme.Ink;
        supplierFilter.Properties.Appearance.Options.UseBackColor = true;
        supplierFilter.Properties.Appearance.Options.UseForeColor = true;
        bar.Controls.Add(supplierFilter, 0, 0);

        var actions = Theme.Flow(reverse: true);
        var newPoBtn = Button(Pick("أمر شراء جديد", "Yeni sipariş", "New PO"), 138, "plus", () => { }, "primary");
        newPoBtn.Name = "NewPurchaseOrderButton";
        var receiveBtn = Button(Pick("استلام بضاعة", "Mal kabul", "Receive stock"), 144, "truck", () => { }, "receive");
        receiveBtn.Name = "ReceiveOrderButton";
        var payPoBtn = Button(Pick("تسديد للمورد", "Tedarikçiye öde", "Pay supplier"), 144, "wallet", () => { }, "secondary");
        payPoBtn.Name = "PayOrderSupplierButton";
        receiveBtn.Enabled = false;
        payPoBtn.Enabled = false;
        receiveBtn.Visible = canReceive;
        payPoBtn.Visible = canPay;
        actions.Controls.AddRange([payPoBtn, receiveBtn, newPoBtn]);
        bar.Controls.Add(actions, 1, 0);
        outer.Controls.Add(bar, 0, 0);

        // Orders grid
        var ordersGrid = Table(compact: false);
        ordersGrid.Name = "PurchaseOrdersGrid";
        Column(ordersGrid, "number", Pick("رقم الأمر", "SİPARİŞ NO", "ORDER #"), 20, 170);
        ordersGrid.View.Columns["number"].AppearanceCell.Font = Theme.Font(9);
        Column(ordersGrid, "supplier", Pick("المورد", "TEDARİKÇİ", "SUPPLIER"), 18, 120);
        Column(ordersGrid, "status", Pick("الحالة", "DURUM", "STATUS"), 14, 104);
        Column(ordersGrid, "total", Pick("الإجمالي", "TOPLAM", "TOTAL"), 13, 88);
        Column(ordersGrid, "paid", Pick("المدفوع", "ÖDENEN", "PAID"), 13, 86);
        Column(ordersGrid, "debt", Pick("المتبقي", "KALAN", "REMAINING"), 13, 88);
        Column(ordersGrid, "ordered", Pick("تاريخ الطلب", "SİPARİŞ TARİHİ", "ORDERED"), 14, 100);
        ordersGrid.Tint("status", val =>
        {
            if (val == PurchaseOrderStatusLabel(PurchaseOrderStatus.Received)) return (Theme.Teal, Theme.TealTint);
            if (val == PurchaseOrderStatusLabel(PurchaseOrderStatus.PartiallyReceived)) return (Theme.Amber, Theme.AmberTint);
            if (val == PurchaseOrderStatusLabel(PurchaseOrderStatus.Cancelled)) return (Theme.Red, Theme.RedTint);
            return (Theme.Primary, Theme.VioletTint);
        });
        var ordersWrap = WithEmpty(ordersGrid, 0, Pick("لا توجد أوامر شراء بعد.", "Henüz satın alma siparişi yok.", "No purchase orders yet."));
        var pages = new PageNavigator("Order", ordersWrap);
        outer.Controls.Add(pages.View, 0, 1);

        // Selected Order Lines grid (via IPurchaseOrderDetailsService.GetOrderLinesAsync)
        var detailsWrap = Theme.Layout(1, 2);
        Theme.Rows(detailsWrap, 34, -100);
        var detailsHeader = Theme.Label(Pick("بنود أمر الشراء", "Sipariş kalemleri", "Order lines"), 10.5f, true, ThemeTokens.TextPrimary);
        detailsHeader.Dock = DockStyle.Fill;
        detailsHeader.TextAlign = ContentAlignment.MiddleLeft;
        detailsWrap.Controls.Add(detailsHeader, 0, 0);

        var linesGrid = Table(compact: true);
        linesGrid.Name = "PurchaseOrderLinesGrid";
        Column(linesGrid, "name", Pick("الصنف", "ÜRÜN", "PRODUCT"), 28, 130);
        Column(linesGrid, "sku", "SKU", 14, 88);
        Column(linesGrid, "orderedQty", Pick("المطلوب", "SİPARİŞ", "ORDERED"), 14, 72, number: true);
        Column(linesGrid, "receivedQty", Pick("المستلم", "TESLİM", "RECEIVED"), 14, 72, number: true);
        Column(linesGrid, "remainingQty", Pick("المتبقي", "KALAN", "REMAINING"), 14, 72, number: true);
        Column(linesGrid, "unitCost", Pick("سعر التكلفة", "BİRİM MALİYET", "UNIT COST"), 16, 94);
        var linesPanel = WithEmpty(linesGrid, 0, Pick("اختر أمر شراء لعرض بنوده والكميات المتبقية.", "Kalemleri görmek için bir sipariş seçin.", "Select a purchase order to inspect its lines."));
        detailsWrap.Controls.Add(linesPanel, 0, 1);
        outer.Controls.Add(detailsWrap, 0, 2);
        card.Controls.Add(outer);

        var suppressFilter = false;
        IReadOnlyList<SupplierSummaryDto> cachedSuppliers = [];

        async Task LoadOrderLinesAsync(PurchaseOrderDto? order)
        {
            if (order is null)
            {
                detailsHeader.Text = Pick("بنود أمر الشراء", "Sipariş kalemleri", "Order lines");
                linesGrid.ClearRows();
                UpdateEmpty(linesPanel, linesGrid);
                return;
            }
            detailsHeader.Text = $"{order.OrderNumber}  •  {order.SupplierName}  •  {PurchaseOrderStatusLabel(order.Status)}";
            try
            {
                var lines = await _services.Purchases.GetOrderLinesAsync(order.Id);
                if (_screenGeneration != generation || IsDisposed || linesGrid.IsDisposed || ordersGrid.Selected<PurchaseOrderDto>()?.Id != order.Id) return;
                linesGrid.LoadRows(lines, l => [
                    SampleName(l.Name),
                    l.Sku,
                    (long)l.OrderedQuantity,
                    (long)l.ReceivedQuantity,
                    (long)l.RemainingQuantity,
                    StoreServices.Money(l.UnitCost, symbol)
                ]);
                UpdateEmpty(linesPanel, linesGrid);
            }
            catch (Exception ex) { Diagnostics.Write("po-lines", ex); }
        }

        async Task LoadOrdersAsync(int page = 1)
        {
            var supId = (supplierFilter.SelectedItem as SupplierChoice)?.Supplier?.Id;
            try
            {
                var result = await pages.ReadAsync(page, n => _services.Purchases.GetOrdersAsync(supId, n, 30));
                if (result == null || _screenGeneration != generation || IsDisposed || ordersGrid.IsDisposed) return;
                ordersGrid.LoadRows(result.Items, o => [
                    o.OrderNumber,
                    o.SupplierName,
                    PurchaseOrderStatusLabel(o.Status),
                    StoreServices.Money(o.TotalCost, symbol),
                    StoreServices.Money(o.PaidAmount, symbol),
                    StoreServices.Money(o.DerivedRemainingDebt, symbol),
                    o.OrderedAt.ToString("dd.MM.yyyy")
                ]);
                UpdateEmpty(ordersWrap, ordersGrid);
                var sel = ordersGrid.Selected<PurchaseOrderDto>();
                receiveBtn.Enabled = canReceive && sel is { Status: PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived };
                payPoBtn.Enabled = canPay && sel is { DerivedRemainingDebt: > 0 };
                await LoadOrderLinesAsync(sel);
            }
            catch (Exception ex) { Diagnostics.Write("po-list", ex); }
        }

        async Task LoadSuppliersFilterAsync()
        {
            try
            {
                var list = await PageNavigator.AllAsync(n => _services.Purchases.GetSuppliersAsync(null, n, 250));
                if (_screenGeneration != generation || IsDisposed || supplierFilter.IsDisposed) return;
                cachedSuppliers = list;
                suppressFilter = true;
                supplierFilter.Properties.Items.Clear();
                supplierFilter.Properties.Items.Add(new SupplierChoice(null, Pick("كل الموردين", "Tüm tedarikçiler", "All suppliers")));
                foreach (var s in cachedSuppliers)
                    supplierFilter.Properties.Items.Add(new SupplierChoice(s, s.Name));
                supplierFilter.SelectedIndex = 0;
                suppressFilter = false;
            }
            catch (Exception ex) { Diagnostics.Write("po-suppliers-filter", ex); }
        }

        pages.Navigate = LoadOrdersAsync;
        supplierFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (suppressFilter) return;
            await LoadOrdersAsync();
        };
        ordersGrid.SelectionChanged += async (_, _) =>
        {
            var sel = ordersGrid.Selected<PurchaseOrderDto>();
            receiveBtn.Enabled = canReceive && sel is { Status: PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived };
            payPoBtn.Enabled = canPay && sel is { DerivedRemainingDebt: > 0 };
            await LoadOrderLinesAsync(sel);
        };
        newPoBtn.Click += async (_, _) =>
        {
            if (cachedSuppliers.Count == 0)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("أضف مورداً واحداً على الأقل من تبويب الموردين أولاً.", "Önce Tedarikçiler sekmesinden bir tedarikçi ekleyin.", "Add at least one supplier first from the Suppliers tab."), PagePurchases, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dlg = new CreatePurchaseOrderDialog(_services, cachedSuppliers, symbol, _isDemo);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await LoadOrdersAsync();
        };
        receiveBtn.Click += async (_, _) =>
        {
            var sel = ordersGrid.Selected<PurchaseOrderDto>();
            if (sel is null) return;
            using var dlg = new ReceiveOrderDialog(_services, sel, symbol, _isDemo);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            status.Text = Pick("تم تسجيل الاستلام وتحديث المخزون ومتوسط التكلفة.", "Mal kabul kaydedildi, stok ve maliyet güncellendi.", "Stock received; inventory and weighted cost updated.");
            await LoadOrdersAsync(pages.Current);
        };
        payPoBtn.Click += async (_, _) =>
        {
            var sel = ordersGrid.Selected<PurchaseOrderDto>();
            if (sel is null || sel.DerivedRemainingDebt <= 0) return;
            using var dlg = new SupplierPaymentDialog(_services.Parties, sel.SupplierId, sel.SupplierName, sel.DerivedRemainingDebt, symbol, "PurchaseOrder", sel.Id);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            status.Text = Pick("تم تسجيل دفعة المورد وتحديث المديونية.", "Tedarikçi ödemesi kaydedildi.", "Supplier payment recorded.");
            await LoadOrdersAsync(pages.Current);
        };

        BeginInvoke(new Action(async () =>
        {
            if (_screenGeneration != generation || IsDisposed) return;
            await LoadSuppliersFilterAsync();
            await LoadOrdersAsync();
        }));
        return card;
    }

    private Control SuppliersPayablesTabView(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canPay = Permissions.CanManagePayments;

        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -46, 14, -54);

        var leftCard = new Card();
        var leftRows = Theme.Layout(1, 3);
        Theme.Rows(leftRows, 48, -100, 44);

        var search = new SearchControl { Height = 34, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 0) };
        search.Properties.AutoHeight = false;
        search.Properties.NullValuePrompt = Pick("بحث باسم المورد أو الهاتف...", "Tedarikçi adı veya telefon ara...", "Search supplier name or phone...");
        search.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        search.Properties.Appearance.ForeColor = Theme.Ink;
        leftRows.Controls.Add(search, 0, 0);

        var supGrid = Table(compact: false);
        supGrid.Name = "SuppliersGrid";
        Column(supGrid, "name", Pick("المورد", "TEDARİKÇİ", "SUPPLIER"), 36, 108);
        Column(supGrid, "phone", Pick("الهاتف", "TELEFON", "PHONE"), 24, 86);
        Column(supGrid, "lead", Pick("التوريد (يوم)", "TERMİN", "LEAD (D)"), 14, 62, number: true);
        Column(supGrid, "debt", Pick("المديونية", "BORÇ", "PAYABLE"), 26, 88);
        var supWrap = WithEmpty(supGrid, 0, Pick("لا يوجد موردون بعد.", "Henüz tedarikçi yok.", "No suppliers yet."));
        var pages = new PageNavigator("Supplier", supWrap);
        leftRows.Controls.Add(pages.View, 0, 1);

        var foot = Theme.Flow();
        var newSupBtn = Button(Pick("مورد جديد", "Yeni tedarikçi", "New supplier"), 128, "plus", () => { }, "primary");
        newSupBtn.Name = "NewSupplierButton";
        var editSupBtn = Button(Words.Get("Düzenle"), 94, "edit", () => { });
        editSupBtn.Name = "EditSupplierButton";
        var paySupBtn = Button(Pick("تسديد دفعة", "Ödeme yap", "Pay supplier"), 132, "wallet", () => { }, "receive");
        paySupBtn.Name = "PaySupplierButton";
        editSupBtn.Enabled = false;
        paySupBtn.Enabled = false;
        paySupBtn.Visible = canPay;
        foot.Controls.AddRange([newSupBtn, editSupBtn, paySupBtn]);
        leftRows.Controls.Add(foot, 0, 2);
        leftCard.Controls.Add(leftRows);
        split.Controls.Add(leftCard, 0, 0);

        // RIGHT: Supplier Ledger
        var rightCard = new Card();
        var rightRows = Theme.Layout(1, 2);
        Theme.Rows(rightRows, 38, -100);
        var ledgerTitle = Theme.Label(Pick("كشف حساب المورد", "Tedarikçi hesap ekstresi", "Supplier statement"), 12f, true);
        rightRows.Controls.Add(ledgerTitle, 0, 0);
        var ledgerGrid = Table(compact: true);
        ledgerGrid.Name = "SupplierLedgerGrid";
        Column(ledgerGrid, "date", Words.Get("TARİH"), 18, 96);
        Column(ledgerGrid, "doc", Pick("المستند", "BELGE", "DOCUMENT"), 22, 108);
        Column(ledgerGrid, "type", Pick("النوع", "TÜR", "TYPE"), 18, 88);
        Column(ledgerGrid, "debit", Pick("مدين", "BORÇ", "DEBIT"), 14, 72);
        Column(ledgerGrid, "credit", Pick("دائن", "ALACAK", "CREDIT"), 14, 72);
        Column(ledgerGrid, "bal", Pick("الرصيد", "BAKİYE", "BALANCE"), 16, 76);
        var ledgerWrap = WithEmpty(ledgerGrid, 0, Pick("اختر مورداً لعرض كشف حسابه.", "Ekstre için bir tedarikçi seçin.", "Select a supplier to view statement."));
        rightRows.Controls.Add(ledgerWrap, 0, 1);
        rightCard.Controls.Add(rightRows);
        split.Controls.Add(rightCard, 2, 0);

        async Task LoadLedgerAsync(SupplierSummaryDto? supplier)
        {
            if (supplier is null)
            {
                ledgerTitle.Text = Pick("كشف حساب المورد", "Tedarikçi hesap ekstresi", "Supplier statement");
                ledgerGrid.ClearRows();
                UpdateEmpty(ledgerWrap, ledgerGrid);
                return;
            }
            ledgerTitle.Text = $"{supplier.Name}  •  {Pick("الرصيد:", "Bakiye:", "Payable:")} {StoreServices.Money(supplier.DerivedPayableBalance, symbol)}";
            try
            {
                var entries = await _services.Parties.GetLedgerAsync(PartyType.Supplier, supplier.Id);
                if (_screenGeneration != generation || IsDisposed || ledgerGrid.IsDisposed ||
                    supGrid.Selected<SupplierSummaryDto>()?.Id != supplier.Id) return;
                ledgerGrid.LoadRows(entries, e => [
                    e.Date.ToString("dd.MM.yyyy HH:mm"),
                    e.DocumentNumber,
                    LedgerTypeLabel(e.Type),
                    e.Debit > 0 ? StoreServices.Money(e.Debit, symbol) : "—",
                    e.Credit > 0 ? StoreServices.Money(e.Credit, symbol) : "—",
                    StoreServices.Money(e.RunningBalance, symbol)
                ]);
                UpdateEmpty(ledgerWrap, ledgerGrid);
            }
            catch (Exception ex) { Diagnostics.Write("supplier-ledger", ex); }
        }

        async Task LoadSuppliersAsync(int page = 1, bool typing = false)
        {
            try
            {
                var res = await pages.ReadAsync(page, n => _services.Purchases.GetSuppliersAsync(search.Text.Trim(), n, 30), typing);
                if (res == null || _screenGeneration != generation || IsDisposed || supGrid.IsDisposed) return;
                supGrid.LoadRows(res.Items, s => [
                    s.Name,
                    s.Phone ?? "—",
                    (long)s.LeadTimeDays,
                    StoreServices.Money(s.DerivedPayableBalance, symbol)
                ]);
                UpdateEmpty(supWrap, supGrid);
                var sel = supGrid.Selected<SupplierSummaryDto>();
                editSupBtn.Enabled = sel is not null;
                paySupBtn.Enabled = canPay && sel is { DerivedPayableBalance: > 0 };
                await LoadLedgerAsync(sel);
            }
            catch (Exception ex) { Diagnostics.Write("supplier-list", ex); }
        }

        pages.Navigate = n => LoadSuppliersAsync(n);
        search.EditValueChanged += async (_, _) => await LoadSuppliersAsync(1, true);
        supGrid.SelectionChanged += async (_, _) =>
        {
            var sel = supGrid.Selected<SupplierSummaryDto>();
            editSupBtn.Enabled = sel is not null;
            paySupBtn.Enabled = canPay && sel is { DerivedPayableBalance: > 0 };
            await LoadLedgerAsync(sel);
        };
        newSupBtn.Click += async (_, _) =>
        {
            using var dlg = new SupplierDialog(_services.Purchases, null);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await LoadSuppliersAsync();
        };
        editSupBtn.Click += async (_, _) =>
        {
            var sel = supGrid.Selected<SupplierSummaryDto>();
            if (sel is null) return;
            using var dlg = new SupplierDialog(_services.Purchases, sel);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await LoadSuppliersAsync(pages.Current);
        };
        paySupBtn.Click += async (_, _) =>
        {
            var sel = supGrid.Selected<SupplierSummaryDto>();
            if (sel is null || sel.DerivedPayableBalance <= 0) return;
            using var dlg = new SupplierPaymentDialog(_services.Parties, sel.Id, sel.Name, sel.DerivedPayableBalance, symbol);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await LoadSuppliersAsync(pages.Current);
        };

        BeginInvoke(new Action(async () =>
        {
            if (_screenGeneration != generation || IsDisposed) return;
            await LoadSuppliersAsync();
        }));
        return split;
    }

    private sealed record SupplierChoice(SupplierSummaryDto? Supplier, string Label)
    {
        public override string ToString() => Label;
    }
}

internal sealed class SupplierDialog : XtraForm
{
    public SupplierDialog(IPurchaseOrderDetailsService purchases, SupplierSummaryDto? existing)
    {
        var heading = existing is null
            ? Pick("إضافة مورد جديد", "Yeni tedarikçi", "New supplier")
            : Pick("تعديل بيانات المورد", "Tedarikçiyi düzenle", "Edit supplier");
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
        ClientSize = new Size(490, 412);

        var root = Theme.Layout(1, 7);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 62, 62, 62, 62, -100, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Pick("بيانات الاتصال ومدة التوريد الافتراضية", "İletişim bilgileri ve termin süresi", "Contact details and default lead time")), 0, 0);

        var nameBox = EditDialog.Editor(existing?.Name ?? "", 120);
        var phoneBox = EditDialog.Editor(existing?.Phone ?? "", 40);
        var emailBox = EditDialog.Editor(existing?.Email ?? "", 254);
        var leadSpin = new SpinEdit { Dock = DockStyle.Fill };
        leadSpin.Properties.AutoHeight = false;
        leadSpin.Properties.IsFloatValue = false;
        leadSpin.Properties.MinValue = 0;
        leadSpin.Properties.MaxValue = 365;
        leadSpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        leadSpin.Properties.Appearance.ForeColor = Theme.Ink;
        leadSpin.Properties.Appearance.Options.UseBackColor = true;
        leadSpin.Properties.Appearance.Options.UseForeColor = true;
        leadSpin.Value = existing?.LeadTimeDays ?? 3;

        Control Field(string caption, Control input)
        {
            var g = Theme.Layout(1, 2);
            Theme.Rows(g, 22, -100);
            g.Controls.Add(Theme.Label(caption, 9.25f, true), 0, 0);
            input.Dock = DockStyle.Fill;
            g.Controls.Add(input, 0, 1);
            return g;
        }
        root.Controls.Add(Field(Pick("اسم المورد", "Tedarikçi adı", "Supplier name"), nameBox), 0, 1);
        root.Controls.Add(Field(Pick("الهاتف", "Telefon", "Phone"), phoneBox), 0, 2);
        root.Controls.Add(Field(Pick("البريد الإلكتروني", "E-posta", "Email"), emailBox), 0, 3);
        root.Controls.Add(Field(Pick("مدة التوريد (أيام)", "Termin süresi (gün)", "Lead time (days)"), leadSpin), 0, 4);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 5);

        var requestId = Guid.NewGuid();
        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(save);
        btns.Controls.Add(cancel);
        root.Controls.Add(btns, 0, 6);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(root);

        save.Click += async (_, _) =>
        {
            save.Enabled = false;
            err.Text = "";
            try
            {
                await purchases.SaveSupplierAsync(new SaveSupplierCommand(
                    existing?.Id, nameBox.Text.Trim(),
                    string.IsNullOrWhiteSpace(phoneBox.Text) ? null : phoneBox.Text.Trim(),
                    string.IsNullOrWhiteSpace(emailBox.Text) ? null : emailBox.Text.Trim(),
                    (int)Math.Round(leadSpin.Value),
                    requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("supplier-save", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };
    }
}

internal sealed class CreatePurchaseOrderDialog : XtraForm
{
    private sealed record DraftLine(int ProductId, string Name, string Sku, int Quantity, decimal UnitCost);
    private sealed record ProductChoice(ProductCardDto Product, string DisplayName)
    {
        public override string ToString() => $"{DisplayName} ({Product.Sku})";
    }
    private sealed record SupplierItem(SupplierSummaryDto Supplier)
    {
        public override string ToString() => Supplier.Name;
    }

    public CreatePurchaseOrderDialog(StoreServices services, IReadOnlyList<SupplierSummaryDto> suppliers, string symbol, bool isDemo = false)
    {
        var heading = Pick("إنشاء أمر شراء جديد", "Yeni satın alma siparişi", "New purchase order");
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
        ClientSize = new Size(760, 560);

        var root = Theme.Layout(1, 6);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 62, 66, -100, 34, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Pick("اختر المورد والأصناف وأسعار التكلفة التقديرية", "Tedarikçi, ürünler ve birim maliyetleri seçin", "Select supplier, items, and unit costs")), 0, 0);

        var supBox = new ComboBoxEdit { Dock = DockStyle.Top, Height = 34 };
        supBox.Properties.AutoHeight = false;
        supBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        supBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        supBox.Properties.Appearance.ForeColor = Theme.Ink;
        supBox.Properties.Appearance.Options.UseBackColor = true;
        supBox.Properties.Appearance.Options.UseForeColor = true;
        foreach (var s in suppliers) supBox.Properties.Items.Add(new SupplierItem(s));
        if (supBox.Properties.Items.Count > 0) supBox.SelectedIndex = 0;

        var supGroup = Theme.Layout(1, 2);
        Theme.Rows(supGroup, 22, -100);
        supGroup.Controls.Add(Theme.Label(Pick("المورد", "Tedarikçi", "Supplier"), 9.25f, true), 0, 0);
        supGroup.Controls.Add(supBox, 0, 1);
        root.Controls.Add(supGroup, 0, 1);

        // Add line bar
        var addRow = Theme.Layout(4, 2);
        Theme.Columns(addRow, -100, 108, 134, 114);
        Theme.Rows(addRow, 22, -100);
        var prodBox = new ComboBoxEdit { Dock = DockStyle.Top, Height = 34 };
        prodBox.Properties.AutoHeight = false;
        prodBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        prodBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        prodBox.Properties.Appearance.ForeColor = Theme.Ink;
        prodBox.Properties.Appearance.Options.UseBackColor = true;
        prodBox.Properties.Appearance.Options.UseForeColor = true;

        var qtySpin = new SpinEdit { Dock = DockStyle.Top, Height = 34, Value = 10 };
        qtySpin.Properties.AutoHeight = false;
        qtySpin.Properties.IsFloatValue = false;
        qtySpin.Properties.MinValue = 1;
        qtySpin.Properties.MaxValue = 1_000_000;
        qtySpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        qtySpin.Properties.Appearance.ForeColor = Theme.Ink;
        qtySpin.Properties.Appearance.Options.UseBackColor = true;
        qtySpin.Properties.Appearance.Options.UseForeColor = true;

        var costSpin = new SpinEdit { Dock = DockStyle.Top, Height = 34, Value = 10 };
        costSpin.Properties.AutoHeight = false;
        costSpin.Properties.MinValue = 0;
        costSpin.Properties.MaxValue = 999_999_999m;
        costSpin.Properties.EditMask = "n4";
        costSpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        costSpin.Properties.Appearance.ForeColor = Theme.Ink;
        costSpin.Properties.Appearance.Options.UseBackColor = true;
        costSpin.Properties.Appearance.Options.UseForeColor = true;

        var addBtn = new StoreCommand(Pick("إضافة بند", "Satır ekle", "Add line"), 106, "plus", "secondary") { Dock = DockStyle.Top, Height = 34 };
        addRow.Controls.Add(Theme.Label(Words.Get("Ürün"), 9f, true), 0, 0);
        addRow.Controls.Add(Theme.Label(Pick("الكمية", "Adet", "Qty"), 9f, true), 1, 0);
        addRow.Controls.Add(Theme.Label(Pick("سعر التكلفة", "Birim maliyet", "Unit cost"), 9f, true), 2, 0);
        addRow.Controls.Add(prodBox, 0, 1);
        addRow.Controls.Add(qtySpin, 1, 1);
        addRow.Controls.Add(costSpin, 2, 1);
        addRow.Controls.Add(addBtn, 3, 1);
        root.Controls.Add(addRow, 0, 2);

        // Added lines grid
        var grid = new StoreGrid(compact: true);
        grid.AddColumn("name", Pick("الصنف", "ÜRÜN", "PRODUCT"), 32, 130, typeof(string), null);
        grid.AddColumn("sku", "SKU", 16, 86, typeof(string), null);
        grid.AddColumn("qty", Pick("الكمية", "ADET", "QTY"), 14, 70, typeof(long), "N0");
        grid.AddColumn("cost", Pick("التكلفة", "MALİYET", "UNIT COST"), 18, 92, typeof(string), null);
        grid.AddColumn("total", Pick("المجموع", "TUTAR", "TOTAL"), 20, 96, typeof(string), null);
        root.Controls.Add(grid, 0, 3);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 4);

        var foot = Theme.Layout(2, 1);
        Theme.Columns(foot, -50, -50);
        var removeBtn = new StoreCommand(Pick("حذف البند المحدد", "Seçili satırı sil", "Remove selected"), 154, "close", "secondary");
        var rightBtns = Theme.Flow(reverse: true);
        var saveBtn = new StoreCommand(Pick("إنشاء أمر الشراء", "Sipariş oluştur", "Create order"), 160, "check", "primary");
        var cancelBtn = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        rightBtns.Controls.Add(saveBtn);
        rightBtns.Controls.Add(cancelBtn);
        foot.Controls.Add(removeBtn, 0, 0);
        foot.Controls.Add(rightBtns, 1, 0);
        root.Controls.Add(foot, 0, 5);
        Controls.Add(root);

        var draft = new List<DraftLine>();
        var requestId = Guid.NewGuid();
        void RefreshGrid()
        {
            grid.LoadRows(draft, l => [l.Name, l.Sku, (long)l.Quantity, StoreServices.Money(l.UnitCost, symbol), StoreServices.Money(l.Quantity * l.UnitCost, symbol)]);
        }

        prodBox.SelectedIndexChanged += (_, _) =>
        {
            if (prodBox.SelectedItem is ProductChoice choice)
                costSpin.Value = choice.Product.LastPurchaseCost ?? choice.Product.WeightedCost ?? choice.Product.SalePrice;
        };
        addBtn.Click += (_, _) =>
        {
            err.Text = "";
            if (prodBox.SelectedItem is not ProductChoice choice) return;
            var p = choice.Product;
            var qty = (int)Math.Round(qtySpin.Value);
            var cost = decimal.Round(costSpin.Value, 6);
            var idx = draft.FindIndex(d => d.ProductId == p.Id);
            if (idx >= 0) draft[idx] = draft[idx] with { Quantity = qty, UnitCost = cost };
            else draft.Add(new DraftLine(p.Id, choice.DisplayName, p.Sku, qty, cost));
            RefreshGrid();
        };
        removeBtn.Click += (_, _) =>
        {
            if (grid.Selected<DraftLine>() is { } sel)
            {
                draft.RemoveAll(d => d.ProductId == sel.ProductId);
                RefreshGrid();
            }
        };
        saveBtn.Click += async (_, _) =>
        {
            err.Text = "";
            if (supBox.SelectedItem is not SupplierItem sup) { err.Text = Pick("اختر مورداً.", "Bir tedarikçi seçin.", "Select a supplier."); return; }
            if (draft.Count == 0) { err.Text = Pick("أضف صنفاً واحداً على الأقل.", "En az bir ürün ekleyin.", "Add at least one line."); return; }
            saveBtn.Enabled = false;
            try
            {
                await services.Purchases.CreateOrderAsync(new CreatePurchaseOrderCommand(
                    sup.Supplier.Id,
                    draft.Select(l => new PurchaseOrderLineCommand(l.ProductId, l.Quantity, l.UnitCost)).ToArray(),
                    requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("po-create", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) saveBtn.Enabled = true; }
        };

        Load += async (_, _) =>
        {
            try
            {
                var prods = await PageNavigator.AllAsync(n => services.Catalog.QueryAsync(new ProductQuery(PageNumber: n, PageSize: 250)));
                if (IsDisposed) return;
                prodBox.Properties.Items.Clear();
                foreach (var p in prods) prodBox.Properties.Items.Add(new ProductChoice(p, isDemo ? Words.Sample(p.Name) : p.Name));
                if (prodBox.Properties.Items.Count > 0) prodBox.SelectedIndex = 0;
            }
            catch (Exception ex) { Diagnostics.Write("po-load-products", ex); }
        };
    }
}

internal sealed class ReceiveOrderDialog : XtraForm
{
    public ReceiveOrderDialog(StoreServices services, PurchaseOrderDto order, string symbol, bool isDemo = false)
    {
        var heading = Pick($"استلام بضاعة — {order.OrderNumber}", $"Mal kabul — {order.OrderNumber}", $"Receive stock — {order.OrderNumber}");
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
        ClientSize = new Size(760, 520);

        var root = Theme.Layout(1, 5);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 48, -100, 32, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Pick(
            "أدخل الكميات المستلمة فعلياً (كلي أو جزئي). يمكن تعديل سعر التكلفة الفعلي.",
            "Fiili teslim alınan adetleri girin (tam veya kısmi). Gerçek birim maliyet güncellenebilir.",
            "Enter received quantities (full or partial). Actual unit cost may be adjusted.")), 0, 0);

        var topBar = Theme.Layout(3, 1);
        Theme.Columns(topBar, 128, 170, -100);
        var minDate = (order.ReceivedAt ?? order.OrderedAt).Date;
        var dateEdit = new DateEdit { DateTime = DateTime.Today >= minDate ? DateTime.Today : minDate, Dock = DockStyle.Top, Height = 34 };
        dateEdit.Properties.AutoHeight = false;
        dateEdit.Properties.MinValue = minDate;
        dateEdit.Properties.MaxValue = DateTime.Today;
        dateEdit.Properties.ShowClear = false;
        dateEdit.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        dateEdit.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        dateEdit.Properties.Appearance.ForeColor = Theme.Ink;
        dateEdit.Properties.Appearance.Options.UseBackColor = true;
        dateEdit.Properties.Appearance.Options.UseForeColor = true;
        var receiveAllBtn = new StoreCommand(Pick("تعبئة الاستلام الكامل", "Tümünü doldur", "Fill all remaining"), 186, "check", "secondary") { Height = 34 };
        topBar.Controls.Add(Theme.Label(Pick("تاريخ الاستلام", "Teslim tarihi", "Received date"), 9.25f, true), 0, 0);
        topBar.Controls.Add(dateEdit, 1, 0);
        var rightFlow = Theme.Flow(reverse: true);
        rightFlow.Controls.Add(receiveAllBtn);
        topBar.Controls.Add(rightFlow, 2, 0);
        root.Controls.Add(topBar, 0, 1);

        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeTokens.Surface };
        root.Controls.Add(host, 0, 2);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 3);

        var btns = Theme.Flow(reverse: true);
        var confirmBtn = new StoreCommand(Pick("تأكيد الاستلام", "Teslimi onayla", "Confirm receive"), 154, "truck", "primary");
        var cancelBtn = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(confirmBtn);
        btns.Controls.Add(cancelBtn);
        root.Controls.Add(btns, 0, 4);
        Controls.Add(root);

        var lineEditors = new List<(PurchaseLineDto Line, SpinEdit Qty, SpinEdit Cost)>();
        var requestId = Guid.NewGuid();

        receiveAllBtn.Click += (_, _) =>
        {
            foreach (var item in lineEditors)
                item.Qty.Value = item.Line.RemainingQuantity;
        };

        confirmBtn.Click += async (_, _) =>
        {
            err.Text = "";
            var payload = lineEditors
                .Select(item => new ReceivePurchaseLineCommand(item.Line.PurchaseOrderItemId, (int)Math.Round(item.Qty.Value), decimal.Round(item.Cost.Value, 6)))
                .Where(x => x.ReceivedQuantity > 0)
                .ToArray();
            if (payload.Length == 0)
            {
                err.Text = Pick("أدخل كمية واحدة على الأقل للاستلام.", "En az bir adet girin.", "Enter at least one quantity to receive.");
                return;
            }
            confirmBtn.Enabled = false;
            try
            {
                await services.Purchases.ReceiveOrderAsync(new ReceivePurchaseOrderCommand(order.Id, payload, dateEdit.DateTime.Date, requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("po-receive", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) confirmBtn.Enabled = true; }
        };

        Load += async (_, _) =>
        {
            try
            {
                var lines = (await services.Purchases.GetOrderLinesAsync(order.Id)).Where(l => l.RemainingQuantity > 0).ToArray();
                if (IsDisposed) return;
                var stack = new TableLayoutPanel { ColumnCount = 1, RowCount = lines.Length + 1, Dock = DockStyle.Top, Height = lines.Length * 76 + 8, BackColor = ThemeTokens.Surface };
                stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (var r = 0; r < lines.Length; r++)
                    stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
                stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                for (var i = 0; i < lines.Length; i++)
                {
                    var l = lines[i];
                    var row = new Card { Dock = DockStyle.Top, Height = 68, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 0, 8), BackColor = ThemeTokens.SurfaceElevated };
                    var cols = Theme.Layout(3, 1);
                    Theme.Columns(cols, -100, 122, 148);
                    var info = Theme.Layout(1, 2);
                    Theme.Rows(info, 26, -100);
                    var lineName = isDemo ? Words.Sample(l.Name) : l.Name;
                    info.Controls.Add(Theme.Label($"{lineName} ({l.Sku})", 9.5f, true), 0, 0);
                    info.Controls.Add(Theme.Label(Pick($"مطلوب: {l.OrderedQuantity}  •  مستلم: {l.ReceivedQuantity}  •  متبقي: {l.RemainingQuantity}",
                        $"Sipariş: {l.OrderedQuantity}  •  Teslim: {l.ReceivedQuantity}  •  Kalan: {l.RemainingQuantity}",
                        $"Ordered: {l.OrderedQuantity}  •  Received: {l.ReceivedQuantity}  •  Remaining: {l.RemainingQuantity}"), 8.5f, false, ThemeTokens.TextMuted), 0, 1);
                    cols.Controls.Add(info, 0, 0);

                    var qty = new SpinEdit { Dock = DockStyle.Fill, Margin = new Padding(6, 10, 4, 10), Value = l.RemainingQuantity };
                    qty.Properties.AutoHeight = false;
                    qty.Properties.IsFloatValue = false;
                    qty.Properties.MinValue = 0;
                    qty.Properties.MaxValue = l.RemainingQuantity;
                    qty.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
                    qty.Properties.Appearance.ForeColor = Theme.Ink;
                    qty.Properties.Appearance.Options.UseBackColor = true;
                    qty.Properties.Appearance.Options.UseForeColor = true;
                    cols.Controls.Add(qty, 1, 0);

                    var cost = new SpinEdit { Dock = DockStyle.Fill, Margin = new Padding(6, 10, 0, 10), Value = l.UnitCost };
                    cost.Properties.AutoHeight = false;
                    cost.Properties.MinValue = 0;
                    cost.Properties.MaxValue = 999_999_999m;
                    cost.Properties.EditMask = "n4";
                    cost.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
                    cost.Properties.Appearance.ForeColor = Theme.Ink;
                    cost.Properties.Appearance.Options.UseBackColor = true;
                    cost.Properties.Appearance.Options.UseForeColor = true;
                    cost.ToolTip = Pick("سعر التكلفة الفعلي للوحدة", "Gerçek birim maliyet", "Actual unit cost") + $" ({symbol})";
                    cols.Controls.Add(cost, 2, 0);

                    row.Controls.Add(cols);
                    stack.Controls.Add(row, 0, i);
                    lineEditors.Add((l, qty, cost));
                }
                host.Controls.Add(stack);
            }
            catch (Exception ex) { Diagnostics.Write("po-receive-load", ex); }
        };
    }
}

internal sealed class SupplierPaymentDialog : XtraForm
{
    private sealed record MethodItem(PaymentMethod Method)
    {
        public override string ToString() => PaymentMethodLabel(Method);
    }

    public SupplierPaymentDialog(IPartyLedgerService parties, int supplierId, string supplierName, decimal maxAmount, string symbol, string? documentType = null, int? documentId = null)
    {
        var heading = Pick("تسديد دفعة للمورد", "Tedarikçiye ödeme yap", "Pay supplier");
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
        ClientSize = new Size(460, 360);

        var root = Theme.Layout(1, 6);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 62, 62, 62, -100, 46);
        root.Controls.Add(new WorkspaceBanner(heading, $"{supplierName}  •  {Pick("الحد الأقصى:", "Maks:", "Max:")} {StoreServices.Money(maxAmount, symbol)}"), 0, 0);

        var methodBox = new ComboBoxEdit { Dock = DockStyle.Top, Height = 34 };
        methodBox.Properties.AutoHeight = false;
        methodBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        methodBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        methodBox.Properties.Appearance.ForeColor = Theme.Ink;
        methodBox.Properties.Appearance.Options.UseBackColor = true;
        methodBox.Properties.Appearance.Options.UseForeColor = true;
        foreach (var m in new[] { PaymentMethod.Cash, PaymentMethod.BankTransfer, PaymentMethod.Card })
            methodBox.Properties.Items.Add(new MethodItem(m));
        methodBox.SelectedIndex = 0;

        var amountSpin = new SpinEdit { Dock = DockStyle.Top, Height = 34, Value = maxAmount };
        amountSpin.Properties.AutoHeight = false;
        amountSpin.Properties.MinValue = 0.01m;
        amountSpin.Properties.MaxValue = Math.Max(0.01m, maxAmount);
        amountSpin.Properties.EditMask = "n2";
        amountSpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        amountSpin.Properties.Appearance.ForeColor = Theme.Ink;
        amountSpin.Properties.Appearance.Options.UseBackColor = true;
        amountSpin.Properties.Appearance.Options.UseForeColor = true;

        var noteBox = EditDialog.Editor("", 200);

        Control Field(string caption, Control input)
        {
            var g = Theme.Layout(1, 2);
            Theme.Rows(g, 22, -100);
            g.Controls.Add(Theme.Label(caption, 9.25f, true), 0, 0);
            input.Dock = DockStyle.Fill;
            g.Controls.Add(input, 0, 1);
            return g;
        }
        root.Controls.Add(Field(Pick("طريقة الدفع", "Ödeme yöntemi", "Payment method"), methodBox), 0, 1);
        root.Controls.Add(Field(Pick("المبلغ", "Tutar", "Amount") + $" ({symbol})", amountSpin), 0, 2);
        root.Controls.Add(Field(Pick("ملاحظة (اختياري)", "Not (opsiyonel)", "Note (optional)"), noteBox), 0, 3);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 4);

        var requestId = Guid.NewGuid();
        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Pick("تسجيل الدفعة", "Ödemeyi kaydet", "Record payment"), 142, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(save);
        btns.Controls.Add(cancel);
        root.Controls.Add(btns, 0, 5);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(root);

        save.Click += async (_, _) =>
        {
            err.Text = "";
            if (methodBox.SelectedItem is not MethodItem m) return;
            save.Enabled = false;
            try
            {
                await parties.RecordPaymentAsync(new RecordPaymentCommand(
                    PartyType.Supplier, supplierId, documentType, documentId, m.Method,
                    decimal.Round(amountSpin.Value, 2),
                    string.IsNullOrWhiteSpace(noteBox.Text) ? null : noteBox.Text.Trim(),
                    requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("supplier-pay", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };
    }
}
