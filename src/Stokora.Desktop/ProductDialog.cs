using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Adapters;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

/// <summary>DevExpress product editor supporting pricing, barcode, photo upload, and idempotent saves.</summary>
internal sealed class ProductDialog : XtraForm
{
    private readonly StoreServices _services;
    private readonly ProductCardDto? _existing;
    private readonly bool _canViewCost;
    private readonly bool _costEditable;
    private readonly Guid _requestId = Guid.NewGuid();
    private readonly List<string> _uploadedThisDialog = [];
    private string? _imageRelativePath;
    private bool _saved;
    private bool _busy;
    private Bitmap? _previewBitmap;

    internal ProductDialog(
        StoreServices services,
        IReadOnlyList<CategoryView> categories,
        ProductCardDto? existing,
        bool canViewCost,
        string currencySymbol,
        string? originalName = null)
    {
        _services = services;
        _existing = existing;
        _canViewCost = canViewCost;
        _costEditable = canViewCost && (existing is null || (existing.WeightedCost.GetValueOrDefault() == 0 && existing.LastPurchaseCost.GetValueOrDefault() == 0));
        _imageRelativePath = existing?.FullImageRelativePath;

        var title = existing is null ? Words.Get("Yeni ürün") : Words.Get("Ürünü düzenle");
        Text = title + " | " + Words.Get("Stokora");
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        RightToLeft = Stokora.Desktop.Appearance.Direction;
        RightToLeftLayout = Stokora.Desktop.Appearance.Arabic;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface;
        ClientSize = new Size(760, 560);

        var root = Theme.Layout(1, 4);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Rows(root, 78, -100, 30, 44);
        root.Controls.Add(new WorkspaceBanner(title, Pick(
            "بيانات الصنف، السعر، الباركود، الصورة، وحدود التنبيه",
            "Ürün bilgileri, fiyat, barkod, görsel ve stok eşikleri",
            "Product details, pricing, barcode, photo, and stock limits")), 0, 0);

        var body = Theme.Layout(3, 1);
        Theme.Columns(body, -64, 18, -36);

        // Left: Fields grid
        var fields = Theme.Layout(2, 5);
        Theme.Columns(fields, -50, -50);
        Theme.Rows(fields, 58, 58, 58, 58, 58);

        var name = EditDialog.Editor(existing?.Name ?? "", 100);
        var sku = EditDialog.Editor(existing?.Sku ?? "", 32);
        var barcode = EditDialog.Editor(existing?.Barcode ?? "", 64);
        var category = CreateCategoryLookup(categories, existing?.CategoryId);
        var salePrice = MoneySpin(existing?.SalePrice ?? 0m, currencySymbol, enabled: true);
        var costPrice = MoneySpin(existing?.WeightedCost ?? 0m, currencySymbol, enabled: _costEditable);
        var lowLimit = IntSpin(existing?.LowLimit ?? 5);
        var safety = IntSpin(existing?.SafetyStock ?? 0);
        var reason = EditDialog.Editor("", 240);
        reason.Properties.NullValuePrompt = Pick("اختياري عند تغيير السعر", "Fiyat değişikliğinde isteğe bağlı", "Optional price change note");

        fields.Controls.Add(WrapField(Words.Get("Ürün adı"), name), 0, 0);
        fields.Controls.Add(WrapField(Words.Get("Kategori"), category), 1, 0);
        fields.Controls.Add(WrapField(Words.Get("SKU"), sku), 0, 1);
        fields.Controls.Add(WrapField(Pick("الباركود (اختياري)", "Barkod (isteğe bağlı)", "Barcode (optional)"), barcode), 1, 1);
        fields.Controls.Add(WrapField(Pick($"سعر البيع ({currencySymbol})", $"Satış fiyatı ({currencySymbol})", $"Sale price ({currencySymbol})"), salePrice), 0, 2);
        if (_canViewCost)
        {
            var costLabel = _costEditable
                ? Pick($"التكلفة المبدئية ({currencySymbol})", $"Başlangıç maliyeti ({currencySymbol})", $"Initial cost ({currencySymbol})")
                : Pick($"متوسط التكلفة ({currencySymbol})", $"Ortalama maliyet ({currencySymbol})", $"Weighted cost ({currencySymbol})");
            fields.Controls.Add(WrapField(costLabel, costPrice), 1, 2);
        }
        fields.Controls.Add(WrapField(Words.Get("Alt sınır"), lowLimit), 0, 3);
        fields.Controls.Add(WrapField(Words.Get("Güvenlik stoku"), safety), 1, 3);
        var reasonCell = WrapField(Pick("سبب تعديل السعر", "Fiyat değişiklik notu", "Price change reason"), reason);
        fields.Controls.Add(reasonCell, 0, 4);
        fields.SetColumnSpan(reasonCell, 2);
        body.Controls.Add(fields, 0, 0);

        // Right: Product photo preview & upload
        var photoCard = new Card { Padding = new Padding(14, 12, 14, 12) };
        var photoLayout = Theme.Layout(1, 4);
        Theme.Rows(photoLayout, 24, -100, 38, 36);
        photoLayout.Controls.Add(Theme.Label(Pick("صورة المنتج", "Ürün görseli", "Product photo"), 9.5f, true), 0, 0);
        var previewBox = new PictureBox
        {
            Dock = DockStyle.Fill,
            BackColor = ThemeTokens.SurfaceSubtle,
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(0, 6, 0, 8)
        };
        previewBox.Paint += (_, e) =>
        {
            if (previewBox.Image is not null) return;
            var size = Math.Min(48, Math.Min(previewBox.Width, previewBox.Height) / 2);
            Theme.Glyph(e.Graphics, "box", (previewBox.Width - size) / 2f, (previewBox.Height - size) / 2f, size, ThemeTokens.TextSoft);
        };
        photoLayout.Controls.Add(previewBox, 0, 1);

        var choosePhoto = new StoreCommand(Pick("اختيار صورة", "Görsel seç", "Choose photo"), 180, "plus", "secondary")
        { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var removePhoto = new StoreCommand(Pick("إزالة الصورة", "Görseli kaldır", "Remove photo"), 180, "", "link")
        { Dock = DockStyle.Fill, Enabled = _imageRelativePath is not null };
        photoLayout.Controls.Add(choosePhoto, 0, 2);
        photoLayout.Controls.Add(removePhoto, 0, 3);
        photoCard.Controls.Add(photoLayout);
        body.Controls.Add(photoCard, 2, 0);
        root.Controls.Add(body, 0, 1);

        var warning = Theme.Label("", 9.5f, true, Theme.Red);
        warning.AutoSize = false;
        warning.Dock = DockStyle.Fill;
        warning.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(warning, 0, 2);

        var actions = Theme.Flow(reverse: true);
        var saveBtn = new StoreCommand(Words.Get("Kaydet"), 126, "check", "primary");
        var cancelBtn = new StoreCommand(Words.Get("Vazgeç"), 102) { DialogResult = DialogResult.Cancel };
        actions.Controls.Add(saveBtn);
        actions.Controls.Add(cancelBtn);
        root.Controls.Add(actions, 0, 3);
        Controls.Add(root);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;

        Shown += async (_, _) => await LoadPreviewAsync(existing?.ThumbnailRelativePath ?? existing?.FullImageRelativePath, previewBox);

        choosePhoto.Click += async (_, _) =>
        {
            if (_busy) return;
            using var picker = new OpenFileDialog
            {
                Filter = Pick("صور (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
                    "Görseller (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
                    "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"),
                CheckFileExists = true
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            _busy = true;
            choosePhoto.Enabled = saveBtn.Enabled = false;
            warning.Text = "";
            try
            {
                var stored = await _services.Images.SaveImageAsync(new StoreImageUploadCommand(picker.FileName, IsLogo: false));
                _uploadedThisDialog.Add(stored.RelativePath);
                _imageRelativePath = stored.RelativePath;
                removePhoto.Enabled = true;
                await LoadPreviewAsync(stored.ThumbnailRelativePath ?? stored.RelativePath, previewBox);
            }
            catch (RuleException ex) { if (!IsDisposed) warning.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) warning.Text = RestrictedSectionNotice; }
            catch (Exception ex)
            {
                Diagnostics.Write("product-image-upload", ex);
                if (!IsDisposed) warning.Text = Pick("تعذّر حفظ الصورة. جرّب ملف PNG أو JPG صالح.", "Görsel kaydedilemedi. Geçerli bir PNG veya JPG seçin.", "Could not save image. Choose a valid PNG or JPG.");
            }
            finally { _busy = false; if (!IsDisposed) choosePhoto.Enabled = saveBtn.Enabled = true; }
        };

        removePhoto.Click += (_, _) =>
        {
            _imageRelativePath = null;
            ReplacePreview(previewBox, null);
            removePhoto.Enabled = false;
        };

        saveBtn.Click += async (_, _) =>
        {
            if (_busy) return;
            _busy = true;
            saveBtn.Enabled = false;
            warning.Text = "";
            try
            {
                var chosenName = existing is not null && name.Text == existing.Name ? originalName ?? name.Text : name.Text;
                decimal? initialCost = _costEditable ? costPrice.Value : null;
                var cmd = new SaveProductCommand(
                    existing?.Id,
                    chosenName,
                    sku.Text,
                    string.IsNullOrWhiteSpace(barcode.Text) ? null : barcode.Text.Trim(),
                    category.EditValue as int? ?? 0,
                    existing?.DefaultSupplierId,
                    decimal.Round(salePrice.Value, 2, MidpointRounding.AwayFromZero),
                    initialCost,
                    (int)lowLimit.Value,
                    (int)safety.Value,
                    _imageRelativePath,
                    string.IsNullOrWhiteSpace(reason.Text) ? null : reason.Text.Trim(),
                    _requestId);

                await _services.Catalog.SaveAsync(cmd);
                _saved = true;
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) warning.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) warning.Text = RestrictedSectionNotice; }
            catch (Exception ex)
            {
                Diagnostics.Write("product-save", ex);
                if (!IsDisposed) warning.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin.");
            }
            finally { _busy = false; if (!IsDisposed) saveBtn.Enabled = true; }
        };

        FormClosed += async (_, _) =>
        {
            ReplacePreview(previewBox, null);
            foreach (var rel in _uploadedThisDialog)
            {
                if (_saved && rel == _imageRelativePath) continue;
                try { await _services.Images.DeleteUnusedImageAsync(rel); }
                catch { /* Best-effort cleanup of abandoned uploads. */ }
            }
        };
    }

    private async Task LoadPreviewAsync(string? relativePath, PictureBox target)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || IsDisposed) return;
        try
        {
            var abs = await _services.Images.ResolveAbsolutePathAsync(relativePath);
            if (IsDisposed || abs is null) return;
            ReplacePreview(target, StoreServices.LoadBitmapNoLock(abs));
        }
        catch (Exception ex) { Diagnostics.Write("product-image-preview", ex); }
    }

    private void ReplacePreview(PictureBox box, Bitmap? next)
    {
        box.Image = next;
        _previewBitmap?.Dispose();
        _previewBitmap = next;
        box.Invalidate();
    }

    private static Control WrapField(string label, Control editor)
    {
        var g = Theme.Layout(1, 2);
        g.Margin = new Padding(0, 0, 10, 4);
        Theme.Rows(g, 20, -100);
        g.Controls.Add(Theme.Label(label, 9f, true, ThemeTokens.TextMuted), 0, 0);
        editor.Dock = DockStyle.Top;
        editor.Margin = Padding.Empty;
        editor.AccessibleName = label;
        g.Controls.Add(editor, 0, 1);
        return g;
    }

    private static LookUpEdit CreateCategoryLookup(IReadOnlyList<CategoryView> categories, int? selectedId)
    {
        var lookup = new LookUpEdit { Height = 34 };
        lookup.Properties.AutoHeight = false;
        lookup.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        lookup.Properties.Appearance.ForeColor = Theme.Ink;
        lookup.Properties.Appearance.Options.UseBackColor = true;
        lookup.Properties.Appearance.Options.UseForeColor = true;
        lookup.Properties.AppearanceDropDown.BackColor = Theme.Surface;
        lookup.Properties.AppearanceDropDown.ForeColor = Theme.Ink;
        lookup.Properties.AppearanceDropDown.Options.UseBackColor = true;
        lookup.Properties.AppearanceDropDown.Options.UseForeColor = true;
        lookup.Properties.DataSource = categories.ToArray();
        lookup.Properties.DisplayMember = nameof(CategoryView.Name);
        lookup.Properties.ValueMember = nameof(CategoryView.Id);
        lookup.Properties.Columns.Add(new LookUpColumnInfo(nameof(CategoryView.Name), Words.Get("Kategori")));
        lookup.Properties.ShowHeader = false;
        lookup.Properties.ShowFooter = false;
        lookup.Properties.NullText = Words.Get("Kategori");
        lookup.EditValue = selectedId ?? categories.FirstOrDefault()?.Id;
        return lookup;
    }

    private static SpinEdit MoneySpin(decimal value, string symbol, bool enabled)
    {
        var spin = new SpinEdit { Height = 34, Enabled = enabled };
        spin.Properties.AutoHeight = false;
        spin.Properties.IsFloatValue = true;
        spin.Properties.MinValue = 0;
        spin.Properties.MaxValue = 99_999_999m;
        spin.Properties.Increment = 1m;
        spin.Properties.EditMask = "N2";
        spin.Properties.DisplayFormat.FormatString = "N2";
        spin.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        spin.Properties.Appearance.BackColor = enabled ? ThemeTokens.SurfaceSubtle : ThemeTokens.Canvas;
        spin.Properties.Appearance.ForeColor = enabled ? Theme.Ink : ThemeTokens.TextMuted;
        spin.Properties.Appearance.Options.UseBackColor = true;
        spin.Properties.Appearance.Options.UseForeColor = true;
        spin.Properties.Appearance.Font = Theme.Font(10);
        spin.Value = value;
        spin.AccessibleName = symbol;
        return spin;
    }

    private static SpinEdit IntSpin(int value)
    {
        var spin = new SpinEdit { Height = 34 };
        spin.Properties.AutoHeight = false;
        spin.Properties.IsFloatValue = false;
        spin.Properties.MinValue = 0;
        spin.Properties.MaxValue = InventoryRules.MaxQuantity;
        spin.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.False;
        spin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        spin.Properties.Appearance.ForeColor = Theme.Ink;
        spin.Properties.Appearance.Options.UseBackColor = true;
        spin.Properties.Appearance.Options.UseForeColor = true;
        spin.Properties.Appearance.Font = Theme.Font(10);
        spin.Value = value;
        return spin;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _previewBitmap?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Price change audit dialog restricted to roles with CanViewCostAndProfit.</summary>
internal sealed class PriceHistoryDialog : XtraForm
{
    internal PriceHistoryDialog(StoreServices services, ProductCardDto product, string currencySymbol)
    {
        var title = Pick("سجل الأسعار", "Fiyat geçmişi", "Price history");
        Text = $"{title} — {product.Name} | {Words.Get("Stokora")}";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font();
        RightToLeft = Stokora.Desktop.Appearance.Direction;
        RightToLeftLayout = Stokora.Desktop.Appearance.Arabic;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Theme.Surface;
        ClientSize = new Size(760, 440);
        MinimumSize = new Size(600, 340);

        var root = Theme.Layout(1, 3);
        root.Padding = new Padding(20);
        Theme.Rows(root, 74, -100, 46);
        root.Controls.Add(new WorkspaceBanner(title, $"{product.Name}  •  {product.Sku}"), 0, 0);

        var grid = new StoreGrid(compact: true);
        grid.AddColumn("date", Words.Get("TARİH"), 18, 110, typeof(DateTime), "dd.MM.yyyy HH:mm");
        grid.AddColumn("by", Pick("الموظف", "Personel", "Employee"), 16, 86, typeof(string), null);
        grid.AddColumn("cost", Pick("التكلفة", "Maliyet", "Cost"), 20, 96, typeof(string), null);
        grid.AddColumn("price", Pick("سعر البيع", "Satış fiyatı", "Sale price"), 20, 96, typeof(string), null);
        grid.AddColumn("reason", Pick("السبب", "Neden", "Reason"), 26, 98, typeof(string), null);
        root.Controls.Add(grid, 0, 1);

        var footer = Theme.Flow(reverse: true);
        var close = new StoreCommand(Pick("إغلاق", "Kapat", "Close"), 100) { DialogResult = DialogResult.Cancel };
        footer.Controls.Add(close);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);
        CancelButton = close;

        Shown += async (_, _) =>
        {
            try
            {
                var rows = await services.Catalog.GetPriceHistoryAsync(product.Id);
                if (IsDisposed) return;
                grid.LoadRows(rows, h => [
                    h.ChangedAt.ToLocalTime(),
                    h.EmployeeName,
                    $"{StoreServices.Money(h.OldCost, currencySymbol)} → {StoreServices.Money(h.NewCost, currencySymbol)}",
                    $"{StoreServices.Money(h.OldSalePrice, currencySymbol)} → {StoreServices.Money(h.NewSalePrice, currencySymbol)}",
                    h.Reason ?? "—"
                ]);
            }
            catch (Exception ex)
            {
                Diagnostics.Write("price-history", ex);
                DevExpress.XtraEditors.XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
        };
    }
}
