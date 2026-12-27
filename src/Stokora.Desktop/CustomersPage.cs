using DevExpress.XtraEditors;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control CustomersPage(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canPay = Permissions.CanManagePayments;
        var canLedger = canPay || Permissions.CanViewFinancialReports;
        var canAdd = canPay || Permissions.CanSellPos;

        var topActions = new List<Control>();
        if (canAdd)
            topActions.Add(Button(Pick("عميل جديد", "Yeni müşteri", "New customer"), 148, "plus", () => { }, "primary"));
        var root = PageLayout(88, -100);

        var split = Theme.Layout(3, 1);
        Theme.Columns(split, -40, 14, -60);

        // LEFT: Customers list
        var leftCard = new Card();
        var leftRows = Theme.Layout(1, 3);
        Theme.Rows(leftRows, 48, -100, 44);
        var search = new DevExpress.XtraEditors.SearchControl { Height = 34, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 0) };
        search.Properties.AutoHeight = false;
        search.Properties.NullValuePrompt = Pick("بحث باسم العميل أو الهاتف...", "İsim veya telefon ara...", "Search name or phone...");
        search.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        search.Properties.Appearance.ForeColor = Theme.Ink;
        leftRows.Controls.Add(search, 0, 0);

        var custGrid = Table(compact: false);
        Column(custGrid, "name", Pick("العميل", "MÜŞTERİ", "CUSTOMER"), 42, 110);
        Column(custGrid, "phone", Pick("الهاتف", "TELEFON", "PHONE"), 28, 86);
        Column(custGrid, "debt", Pick("الرصيد المستحق", "BORÇ", "BALANCE"), 30, 88);
        var custWrap = WithEmpty(custGrid, 0, Pick("لا يوجد عملاء بعد.", "Henüz müşteri kaydı yok.", "No customers yet."));
        var pages = new PageNavigator("Customer", custWrap);
        leftRows.Controls.Add(pages.View, 0, 1);

        var leftFooter = Theme.Flow();
        var editBtn = Button(Words.Get("Düzenle"), 98, "edit", () => { });
        var payBtn = Button(Pick("تحصيل دفعة", "Ödeme al", "Record payment"), 142, "wallet", () => { }, "receive");
        if (canPay) { leftFooter.Controls.Add(editBtn); leftFooter.Controls.Add(payBtn); }
        leftRows.Controls.Add(leftFooter, 0, 2);
        leftCard.Controls.Add(leftRows);
        split.Controls.Add(leftCard, 0, 0);

        // RIGHT: Account statement ledger
        var rightCard = new Card();
        var rightRows = Theme.Layout(1, 2);
        Theme.Rows(rightRows, 38, -100);
        var ledgerTitle = Theme.Label(Pick("كشف حساب العميل", "Müşteri hesap ekstresi", "Customer statement"), 12f, true);
        rightRows.Controls.Add(ledgerTitle, 0, 0);
        if (canLedger)
        {
            var ledgerGrid = Table(compact: true);
            Column(ledgerGrid, "date", Words.Get("TARİH"), 21, 128);
            Column(ledgerGrid, "doc", Pick("المستند", "BELGE", "DOCUMENT"), 27, 152);
            Column(ledgerGrid, "type", Pick("النوع", "TÜR", "TYPE"), 14, 82);
            Column(ledgerGrid, "debit", Pick("مدين", "BORÇ", "DEBIT"), 12, 70);
            Column(ledgerGrid, "credit", Pick("دائن", "ALACAK", "CREDIT"), 12, 70);
            Column(ledgerGrid, "bal", Pick("الرصيد", "BAKİYE", "BALANCE"), 14, 76);
            ledgerGrid.View.Columns["date"].AppearanceCell.Font = Theme.Font(8.5f);
            ledgerGrid.View.Columns["doc"].AppearanceCell.Font = Theme.Font(8.5f);
            var ledgerWrap = WithEmpty(ledgerGrid, 0, Pick("اختر عميلاً لعرض كشف حسابه.", "Ekstre için bir müşteri seçin.", "Select a customer to view statement."));
            rightRows.Controls.Add(ledgerWrap, 0, 1);

            async Task LoadLedgerAsync(CustomerSummaryDto? customer)
            {
                if (customer is null)
                {
                    ledgerTitle.Text = Pick("كشف حساب العميل", "Müşteri hesap ekstresi", "Customer statement");
                    ledgerGrid.ClearRows();
                    UpdateEmpty(ledgerWrap, ledgerGrid);
                    return;
                }
                ledgerTitle.Text = $"{customer.Name}  •  {Pick("الرصيد:", "Bakiye:", "Balance:")} {StoreServices.Money(customer.DerivedReceivableBalance, symbol)}";
                try
                {
                    var entries = await _services.Parties.GetLedgerAsync(PartyType.Customer, customer.Id);
                    if (_screenGeneration != generation || IsDisposed || ledgerGrid.IsDisposed ||
                        custGrid.Selected<CustomerSummaryDto>()?.Id != customer.Id) return;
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
                catch (Exception ex) { Diagnostics.Write("customer-ledger", ex); }
            }

            custGrid.SelectionChanged += async (_, _) =>
            {
                var sel = custGrid.Selected<CustomerSummaryDto>();
                editBtn.Enabled = canPay && sel is not null;
                payBtn.Enabled = canPay && sel is { DerivedReceivableBalance: > 0 };
                await LoadLedgerAsync(sel);
            };
        }
        else
        {
            var restricted = new Badge(RestrictedSectionNotice, Theme.Amber, Theme.AmberTint)
            {
                Dock = DockStyle.Top, Height = 44, Margin = new Padding(0, 16, 0, 0)
            };
            rightRows.Controls.Add(restricted, 0, 1);
            custGrid.SelectionChanged += (_, _) =>
            {
                var sel = custGrid.Selected<CustomerSummaryDto>();
                editBtn.Enabled = payBtn.Enabled = false;
            };
        }
        rightCard.Controls.Add(rightRows);
        split.Controls.Add(rightCard, 2, 0);

        async Task ReloadAsync(int? selectId = null, int page = 1, bool typing = false)
        {
            try
            {
                var res = await pages.ReadAsync(page, n => _services.Parties.GetCustomersAsync(string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim(), n, 30), typing);
                if (res == null || _screenGeneration != generation || IsDisposed || custGrid.IsDisposed) return;
                custGrid.LoadRows(res.Items, c => [
                    c.Name,
                    c.Phone ?? "—",
                    StoreServices.Money(c.DerivedReceivableBalance, symbol)
                ]);
                UpdateEmpty(custWrap, custGrid);
                if (selectId.HasValue)
                {
                    var idx = res.Items.ToList().FindIndex(x => x.Id == selectId.Value);
                    if (idx >= 0) custGrid.View.FocusedRowHandle = idx;
                }
                var cur = custGrid.Selected<CustomerSummaryDto>();
                editBtn.Enabled = canPay && cur is not null;
                payBtn.Enabled = canPay && cur is { DerivedReceivableBalance: > 0 };
            }
            catch (Exception ex) { Diagnostics.Write("customers-load", ex); }
        }

        if (canAdd)
        {
            var addBtn = (StoreCommand)topActions[0];
            addBtn.Click += async (_, _) =>
            {
                using var dlg = new CustomerDialog(_services, null);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                await ReloadAsync(dlg.SavedCustomerId);
            };
        }
        editBtn.Click += async (_, _) =>
        {
            if (!canPay || custGrid.Selected<CustomerSummaryDto>() is not { } cur) return;
            using var dlg = new CustomerDialog(_services, cur);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await ReloadAsync(cur.Id, pages.Current);
        };
        payBtn.Click += async (_, _) =>
        {
            if (!canPay || custGrid.Selected<CustomerSummaryDto>() is not { DerivedReceivableBalance: > 0 } cur) return;
            using var dlg = new PaymentDialog(_services, cur, symbol);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await ReloadAsync(cur.Id, pages.Current);
            status.Text = Pick("تم تسجيل الدفعة وتحديث الرصيد.", "Ödeme kaydedildi ve bakiye güncellendi.", "Payment recorded and balance updated.");
        };

        root.Controls.Add(new WorkspaceBanner(PageCustomers, Pick(
            "ملفات العملاء، الديون والبيع الآجل، وتحصيل الدفعات الجزئية",
            "Müşteri kartları, veresiye bakiyeleri ve tahsilatlar",
            "Customer accounts, credit balances, and payment collection"), false, [.. topActions]), 0, 0);
        root.Controls.Add(split, 0, 1);

        pages.Navigate = n => ReloadAsync(page: n);
        search.TextChanged += async (_, _) => await ReloadAsync(typing: true);
        BeginInvoke(new Action(async () => { if (_screenGeneration == generation && !IsDisposed) await ReloadAsync(); }));
        return root;
    }
}

internal sealed class CustomerDialog : XtraForm
{
    private readonly Guid _requestId = Guid.NewGuid();
    public int? SavedCustomerId { get; private set; }

    internal CustomerDialog(StoreServices services, CustomerSummaryDto? existing)
    {
        var title = existing is null
            ? Pick("عميل جديد", "Yeni müşteri", "New customer")
            : Pick("تعديل بيانات العميل", "Müşteriyi düzenle", "Edit customer");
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
        ClientSize = new Size(470, 390);

        var root = Theme.Layout(1, 6);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Rows(root, 74, 58, 58, 58, -100, 44);
        root.Controls.Add(new WorkspaceBanner(title, Pick("بيانات التواصل والملاحظات", "İletişim bilgileri ve not", "Contact details and note")), 0, 0);

        var name = EditDialog.Editor(existing?.Name ?? "", 120);
        var phone = EditDialog.Editor(existing?.Phone ?? "", 40);
        var note = EditDialog.Editor(existing?.Note ?? "", 240);
        root.Controls.Add(Row(Pick("اسم العميل", "Müşteri adı", "Customer name"), name), 0, 1);
        root.Controls.Add(Row(Pick("الهاتف (اختياري)", "Telefon (isteğe bağlı)", "Phone (optional)"), phone), 0, 2);
        root.Controls.Add(Row(Pick("ملاحظة", "Not", "Note"), note), 0, 3);

        var err = Theme.Label("", 9.25f, true, Theme.Red);
        err.AutoSize = false; err.Dock = DockStyle.Fill;
        root.Controls.Add(err, 0, 4);

        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.AddRange([save, cancel]);
        root.Controls.Add(btns, 0, 5);
        Controls.Add(root);
        AcceptButton = save; CancelButton = cancel;

        save.Click += async (_, _) =>
        {
            save.Enabled = false; err.Text = "";
            try
            {
                SavedCustomerId = await services.Parties.SaveCustomerAsync(new SaveCustomerCommand(
                    existing?.Id, name.Text, string.IsNullOrWhiteSpace(phone.Text) ? null : phone.Text.Trim(),
                    string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim(), _requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) err.Text = RestrictedSectionNotice; }
            catch (Exception ex) { Diagnostics.Write("customer-save", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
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

internal sealed class PaymentDialog : XtraForm
{
    private readonly Guid _requestId = Guid.NewGuid();

    internal PaymentDialog(StoreServices services, CustomerSummaryDto customer, string symbol)
    {
        var title = Pick("تسجيل دفعة من عميل", "Tahsilat kaydet", "Record customer payment");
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
        ClientSize = new Size(470, 390);

        var root = Theme.Layout(1, 6);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Rows(root, 76, 58, 58, 58, -100, 44);
        root.Controls.Add(new WorkspaceBanner(title, $"{customer.Name}  •  {Pick("المستحق:", "Kalan:", "Due:")} {StoreServices.Money(customer.DerivedReceivableBalance, symbol)}"), 0, 0);

        var method = EditDialog.Choices(Enum.GetValues<PaymentMethod>().Select(PaymentMethodLabel).ToArray());
        var amount = new SpinEdit { Height = 34, Value = customer.DerivedReceivableBalance };
        amount.Properties.AutoHeight = false;
        amount.Properties.IsFloatValue = true;
        amount.Properties.MinValue = 0.01m;
        amount.Properties.MaxValue = customer.DerivedReceivableBalance;
        amount.Properties.EditMask = "N2";
        amount.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        amount.Properties.Appearance.ForeColor = Theme.Ink;
        amount.Properties.Appearance.Options.UseBackColor = true;
        amount.Properties.Appearance.Options.UseForeColor = true;
        var note = EditDialog.Editor("", 240);

        root.Controls.Add(Row(Pick("طريقة الدفع", "Ödeme yöntemi", "Method"), method), 0, 1);
        root.Controls.Add(Row(Pick($"المبلغ ({symbol})", $"Tutar ({symbol})", $"Amount ({symbol})"), amount), 0, 2);
        root.Controls.Add(Row(Pick("ملاحظة", "Not", "Note"), note), 0, 3);

        var err = Theme.Label("", 9.25f, true, Theme.Red);
        err.AutoSize = false; err.Dock = DockStyle.Fill;
        root.Controls.Add(err, 0, 4);

        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "receive");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.AddRange([save, cancel]);
        root.Controls.Add(btns, 0, 5);
        Controls.Add(root);
        AcceptButton = save; CancelButton = cancel;

        save.Click += async (_, _) =>
        {
            save.Enabled = false; err.Text = "";
            try
            {
                var chosen = Enum.GetValues<PaymentMethod>()[method.SelectedIndex];
                await services.Parties.RecordPaymentAsync(new RecordPaymentCommand(
                    PartyType.Customer, customer.Id, null, null, chosen,
                    decimal.Round(amount.Value, 2, MidpointRounding.AwayFromZero),
                    string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim(), _requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) err.Text = RestrictedSectionNotice; }
            catch (Exception ex) { Diagnostics.Write("record-payment", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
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
