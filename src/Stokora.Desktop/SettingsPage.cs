using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control SettingsPage(int generation)
    {
        var canStaff = Permissions.CanManageEmployees;
        if (!canStaff) _settingsStaffTab = false;

        var root = PageLayout(84, canStaff ? 46 : 0, -100);
        root.Controls.Add(new WorkspaceBanner(PageTitle(Page.Settings), _isDemo
            ? Pick("المتجر التجريبي", "Demo mağaza", "Demo store") : CurrentStore.StoreName), 0, 0);

        if (canStaff)
        {
            var tabs = Theme.Flow();
            tabs.Controls.Add(Button(Pick("إعدادات المتجر والنسخ الاحتياطي", "Mağaza ve yedekleme", "Store && Backup"), 238, "settings",
                () => { _settingsStaffTab = false; Display(Page.Settings); }, _settingsStaffTab ? "secondary" : "primary"));
            tabs.Controls.Add(Button(Pick("الموظفون وسجل النشاط", "Personel ve kayıtlar", "Staff && Audit"), 210, "users",
                () => { _settingsStaffTab = true; Display(Page.Settings); }, _settingsStaffTab ? "primary" : "secondary"));
            root.Controls.Add(tabs, 0, 1);
        }

        root.Controls.Add(_settingsStaffTab ? StaffAndAuditTab(generation) : StoreSettingsTab(generation), 0, 2);
        return root;
    }

    private Control StoreSettingsTab(int generation)
    {
        var canStore = Permissions.CanManageStoreSettings;
        var canBackup = Permissions.CanBackupAndRestore;

        var outer = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = ThemeTokens.Canvas,
            Padding = new Padding(0, 6, 4, 16)
        };

        var stack = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 5,
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = ThemeTokens.Canvas,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // CARD 1: Store Identity, Currency, Tax, Receipt Footer & Logo
        var identityCard = new Card { Dock = DockStyle.Top, Height = canStore ? 348 : 120, Padding = new Padding(22, 16, 22, 16), Margin = new Padding(0, 0, 0, 14) };
        var idRoot = Theme.Layout(1, canStore ? 3 : 2);
        if (canStore) Theme.Rows(idRoot, 34, -100, 52);
        else Theme.Rows(idRoot, 34, -100);
        idRoot.Controls.Add(SectionTitle(Pick("هوية المتجر والفاتورة", "Mağaza kimliği ve fatura", "Store identity & receipt")), 0, 0);

        if (!canStore)
        {
            idRoot.Controls.Add(Theme.Label(Pick("تعديل بيانات المتجر متاح لصاحب الصلاحية فقط.", "Mağaza ayarlarını yalnızca yetkili rol düzenleyebilir.", "Only authorized roles can edit store settings."), 9.5f, false, ThemeTokens.TextMuted), 0, 1);
            identityCard.Controls.Add(idRoot);
            stack.Controls.Add(identityCard, 0, 0);
        }
        else
        {
            var body = Theme.Layout(3, 1);
            Theme.Columns(body, -100, 18, 268);

            var fields = Theme.Layout(2, 3);
            Theme.Columns(fields, -55, -45);
            Theme.Rows(fields, 62, 62, 86);

            Control WrapField(string label, Control edit, Padding? pad = null)
            {
                var g = Theme.Layout(1, 2);
                g.Margin = pad ?? new Padding(0, 0, 12, 6);
                Theme.Rows(g, 20, -100);
                g.Controls.Add(Theme.Label(label, 8.75f, true, ThemeTokens.TextMuted), 0, 0);
                edit.Dock = DockStyle.Top;
                g.Controls.Add(edit, 0, 1);
                return g;
            }

            var nameBox = EditDialog.Editor(CurrentStore.StoreName, 120);
            nameBox.Name = "SettingsStoreName";

            var currCodeBox = EditDialog.Editor(CurrentStore.CurrencyCode, 3);
            currCodeBox.Name = "SettingsCurrencyCode";
            currCodeBox.Properties.CharacterCasing = CharacterCasing.Upper;
            currCodeBox.ToolTip = Pick("يُقفل رمز العملة بعد تسجيل أول عملية أو منتج.", "İlk işlemden sonra para birimi kodu kilitlenir.", "Currency code locks after the first product or transaction.");

            var currSymBox = EditDialog.Editor(CurrentStore.CurrencySymbol, 8);
            currSymBox.Name = "SettingsCurrencySymbol";

            var taxSpin = new SpinEdit { Name = "SettingsTaxRate", Height = 34, Value = CurrentStore.DefaultTaxRate * 100m };
            taxSpin.Properties.AutoHeight = false;
            taxSpin.Properties.MinValue = 0m;
            taxSpin.Properties.MaxValue = 100m;
            taxSpin.Properties.EditMask = "n2";
            taxSpin.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
            taxSpin.Properties.Appearance.ForeColor = Theme.Ink;
            taxSpin.Properties.Appearance.Options.UseBackColor = true;
            taxSpin.Properties.Appearance.Options.UseForeColor = true;

            var footerBox = new MemoEdit { Name = "SettingsReceiptFooter", Height = 58, Text = CurrentStore.ReceiptFooter ?? "" };
            footerBox.Properties.MaxLength = 300;
            footerBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
            footerBox.Properties.Appearance.ForeColor = Theme.Ink;
            footerBox.Properties.Appearance.Options.UseBackColor = true;
            footerBox.Properties.Appearance.Options.UseForeColor = true;

            fields.Controls.Add(WrapField(Pick("اسم المتجر", "Mağaza adı", "Store name"), nameBox), 0, 0);
            fields.Controls.Add(WrapField(Pick("الضريبة الافتراضية (%)", "Varsayılan KDV (%)", "Default tax (%)"), taxSpin, Padding.Empty), 1, 0);

            var currPair = Theme.Layout(2, 1);
            Theme.Columns(currPair, -50, -50);
            currPair.Controls.Add(WrapField(Pick("رمز العملة (3 أحرف)", "Para kodu (3 harf)", "Currency code"), currCodeBox), 0, 0);
            currPair.Controls.Add(WrapField(Pick("علامة العملة", "Sembol", "Symbol"), currSymBox, Padding.Empty), 1, 0);
            fields.Controls.Add(currPair, 0, 1);

            var lockHint = Theme.Label(Pick("ملاحظة: رمز العملة يُقفل تلقائياً بعد وجود حركات أو أصناف لحماية سلامة الحسابات.", "Not: İlk ürün veya işlemden sonra para kodu kilitlenir.", "Note: currency code locks once products or transactions exist."), 8f, false, ThemeTokens.TextSoft);
            lockHint.Dock = DockStyle.Fill;
            lockHint.AutoSize = false;
            lockHint.Padding = new Padding(8, 16, 0, 0);
            fields.Controls.Add(lockHint, 1, 1);

            var footerWrap = WrapField(Pick("تذييل الفاتورة والإيصال", "Fatura alt metni", "Receipt footer"), footerBox, Padding.Empty);
            fields.Controls.Add(footerWrap, 0, 2);
            fields.SetColumnSpan(footerWrap, 2);
            body.Controls.Add(fields, 0, 0);

            var logoPanel = Theme.Layout(1, 3);
            Theme.Rows(logoPanel, 22, -100, 38);
            logoPanel.Margin = new Padding(0, 0, 0, 6);
            logoPanel.Controls.Add(Theme.Label(Pick("شعار المتجر", "Mağaza logosu", "Store logo"), 8.75f, true, ThemeTokens.TextMuted), 0, 0);
            var logoPic = new PictureBox
            {
                Name = "SettingsLogoPreview",
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = ThemeTokens.SurfaceSubtle,
                Margin = new Padding(0, 4, 0, 8)
            };
            logoPanel.Controls.Add(logoPic, 0, 1);
            var logoBtns = Theme.Layout(2, 1);
            Theme.Columns(logoBtns, -54, -46);
            var uploadLogoBtn = Button(Pick("رفع شعار", "Logo yükle", "Upload logo"), 136, "plus", () => { }, "secondary");
            uploadLogoBtn.Name = "UploadLogoButton";
            uploadLogoBtn.Dock = DockStyle.Fill;
            uploadLogoBtn.Margin = new Padding(0, 0, 4, 0);
            var removeLogoBtn = Button(Pick("إزالة", "Kaldır", "Remove"), 112, "close", () => { }, "secondary");
            removeLogoBtn.Name = "RemoveLogoButton";
            removeLogoBtn.Dock = DockStyle.Fill;
            logoBtns.Controls.Add(uploadLogoBtn, 0, 0);
            logoBtns.Controls.Add(removeLogoBtn, 1, 0);
            logoPanel.Controls.Add(logoBtns, 0, 2);
            body.Controls.Add(logoPanel, 2, 0);
            idRoot.Controls.Add(body, 0, 1);

            var saveRow = Theme.Layout(2, 1);
            saveRow.Padding = new Padding(0, 10, 0, 0);
            Theme.Columns(saveRow, -100, 210);
            var settingsMsg = Theme.Label("", 9f, true, ThemeTokens.Emerald);
            settingsMsg.Name = "SettingsStatusMessage";
            settingsMsg.Dock = DockStyle.Fill;
            settingsMsg.AutoSize = false;
            settingsMsg.TextAlign = ContentAlignment.MiddleLeft;
            var saveSettingsBtn = Button(Pick("حفظ إعدادات المتجر", "Ayarları kaydet", "Save store settings"), 198, "check", () => { }, "primary");
            saveSettingsBtn.Name = "SaveSettingsButton";
            saveSettingsBtn.Dock = DockStyle.Fill;
            saveRow.Controls.Add(settingsMsg, 0, 0);
            saveRow.Controls.Add(saveSettingsBtn, 1, 0);
            idRoot.Controls.Add(saveRow, 0, 2);
            identityCard.Controls.Add(idRoot);
            stack.Controls.Add(identityCard, 0, 0);

            string? logoRelativePath = CurrentStore.LogoRelativePath;
            Bitmap? logoBitmap = null;

            async Task ShowLogoAsync(string? rel)
            {
                logoRelativePath = rel;
                logoBitmap?.Dispose();
                logoBitmap = null;
                logoPic.Image = null;
                if (string.IsNullOrWhiteSpace(rel)) return;
                var abs = await _services.Images.ResolveAbsolutePathAsync(rel);
                if (_screenGeneration != generation || IsDisposed || logoPic.IsDisposed) return;
                logoBitmap = StoreServices.LoadBitmapNoLock(abs);
                logoPic.Image = logoBitmap;
            }
            outer.Disposed += (_, _) => logoBitmap?.Dispose();

            uploadLogoBtn.Click += async (_, _) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Filter = Pick("صور (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp", "Görseller (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp", "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp")
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var stored = await _services.Images.SaveImageAsync(new StoreImageUploadCommand(dlg.FileName, IsLogo: true));
                    if (_screenGeneration != generation || IsDisposed) return;
                    await ShowLogoAsync(stored.RelativePath);
                    settingsMsg.ForeColor = ThemeTokens.Accent;
                    settingsMsg.Text = Pick("تم رفع الشعار. اضغط حفظ لتثبيت التغيير.", "Logo yüklendi. Kaydet'e basın.", "Logo uploaded. Press Save to apply.");
                }
                catch (RuleException ex) { settingsMsg.ForeColor = ThemeTokens.Rose; settingsMsg.Text = ex.Message; }
                catch (Exception ex) { Diagnostics.Write("logo-upload", ex); settingsMsg.ForeColor = ThemeTokens.Rose; settingsMsg.Text = Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."); }
            };

            removeLogoBtn.Click += async (_, _) =>
            {
                try
                {
                    await ShowLogoAsync(null);
                    if (_screenGeneration != generation || IsDisposed) return;
                    settingsMsg.ForeColor = ThemeTokens.TextMuted;
                    settingsMsg.Text = Pick("ستتم إزالة الشعار عند الحفظ.", "Logo kaydettiğinizde kaldırılacak.", "Logo will be removed when saved.");
                }
                catch (Exception ex) { Diagnostics.Write("logo-remove", ex); }
            };

            saveSettingsBtn.Click += async (_, _) =>
            {
                saveSettingsBtn.Enabled = false;
                settingsMsg.Text = "";
                try
                {
                    var updated = new StoreSettingsDto(
                        CurrentStore.StoreId,
                        nameBox.Text.Trim(),
                        currCodeBox.Text.Trim().ToUpperInvariant(),
                        currSymBox.Text.Trim(),
                        decimal.Round(taxSpin.Value / 100m, 6),
                        logoRelativePath,
                        string.IsNullOrWhiteSpace(footerBox.Text) ? null : footerBox.Text.Trim());
                    await _services.Settings.SaveSettingsAsync(updated);
                    if (_screenGeneration != generation || IsDisposed) return;
                    var reloaded = await _services.Settings.GetSettingsAsync();
                    RefreshStoreSettings(reloaded);
                    settingsMsg.ForeColor = ThemeTokens.Emerald;
                    settingsMsg.Text = Pick("تم حفظ إعدادات المتجر بنجاح.", "Mağaza ayarları kaydedildi.", "Store settings saved successfully.");
                }
                catch (RuleException ex)
                {
                    settingsMsg.ForeColor = ThemeTokens.Rose;
                    settingsMsg.Text = ex.Message;
                }
                catch (Exception ex)
                {
                    Diagnostics.Write("settings-save", ex);
                    settingsMsg.ForeColor = ThemeTokens.Rose;
                    settingsMsg.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin.");
                }
                finally
                {
                    if (!IsDisposed && !saveSettingsBtn.IsDisposed) saveSettingsBtn.Enabled = true;
                }
            };

            BeginInvoke(new Action(async () =>
            {
                try
                {
                    var fresh = await _services.Settings.GetSettingsAsync();
                    if (_screenGeneration != generation || IsDisposed || nameBox.IsDisposed) return;
                    _storeSettings = fresh;
                    nameBox.Text = fresh.StoreName;
                    currCodeBox.Text = fresh.CurrencyCode;
                    currSymBox.Text = fresh.CurrencySymbol;
                    taxSpin.Value = fresh.DefaultTaxRate * 100m;
                    footerBox.Text = fresh.ReceiptFooter ?? "";
                    await ShowLogoAsync(fresh.LogoRelativePath);
                }
                catch (Exception ex) { Diagnostics.Write("settings-refresh", ex); }
            }));
        }

        // CARD 2: Verified ZIP Backup & Restore
        if (canBackup)
        {
            var backupCard = new Card { Dock = DockStyle.Top, Height = 192, Padding = new Padding(22, 16, 22, 16), Margin = new Padding(0, 0, 0, 14) };
            var bRoot = Theme.Layout(1, 3);
            Theme.Rows(bRoot, 34, 46, -100);
            bRoot.Controls.Add(SectionTitle(Pick("النسخ الاحتياطي والاستعادة (ZIP)", "Yedekleme ve geri yükleme (ZIP)", "Verified ZIP Backup & Restore")), 0, 0);

            var bBtns = Theme.Flow();
            var createZipBtn = Button(Pick("إنشاء نسخة احتياطية (ZIP)", "ZIP yedek oluştur", "Create ZIP backup"), 226, "disk", () => { }, "primary");
            createZipBtn.Name = "BackupZipButton";
            var validateZipBtn = Button(Pick("فحص نسخة احتياطية", "Yedeği doğrula", "Validate backup"), 184, "shield", () => { }, "secondary");
            validateZipBtn.Name = "ValidateZipButton";
            var restoreZipBtn = Button(Pick("استعادة نسخة احتياطية", "Yedeği geri yükle", "Restore backup"), 198, "refresh", () => { }, "danger");
            restoreZipBtn.Name = "RestoreZipButton";
            bBtns.Controls.AddRange([createZipBtn, validateZipBtn, restoreZipBtn]);
            bRoot.Controls.Add(bBtns, 0, 1);

            var manifestBox = new Panel { Dock = DockStyle.Fill, BackColor = ThemeTokens.SurfaceSubtle, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 6, 0, 0) };
            var manifestLbl = Theme.Label(
                Pick("تشمل النسخة الاحتياطية قاعدة بيانات المتجر وجميع صور المنتجات والشعار وملف التحقق.", "Yedek dosyası veritabanını, ürün görsellerini, logoyu ve doğrulama bilgisini içerir.", "ZIP backup includes the store database, product images, logo, and verification manifest."),
                9f, false, ThemeTokens.TextMuted);
            manifestLbl.Name = "BackupManifestLabel";
            manifestLbl.Dock = DockStyle.Fill;
            manifestLbl.AutoSize = false;
            manifestBox.Controls.Add(manifestLbl);
            bRoot.Controls.Add(manifestBox, 0, 2);
            backupCard.Controls.Add(bRoot);
            stack.Controls.Add(backupCard, 0, 1);

            string FormatManifest(BackupManifestDto m, string prefix) =>
                prefix + "\n" + Pick(
                    $"المتجر: {m.StoreName}  •  الإصدار: {m.AppVersion} (المخطط {m.SchemaVersion})  •  الصور المرفقة: {m.IncludedImageCount}  •  التاريخ: {m.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}",
                    $"Mağaza: {m.StoreName}  •  Sürüm: {m.AppVersion} (Şema {m.SchemaVersion})  •  Görsel: {m.IncludedImageCount}  •  Tarih: {m.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}",
                    $"Store: {m.StoreName}  •  Version: {m.AppVersion} (Schema {m.SchemaVersion})  •  Images: {m.IncludedImageCount}  •  Date: {m.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}");

            createZipBtn.Click += async (_, _) =>
            {
                using var dlg = new SaveFileDialog
                {
                    Filter = Pick("نسخة ستوكورا الاحتياطية (*.zip)|*.zip", "Stokora yedeği (*.zip)|*.zip", "Stokora backup (*.zip)|*.zip"),
                    AddExtension = true,
                    FileName = $"stokora-{(_isDemo ? "demo" : "store")}-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip"
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                createZipBtn.Enabled = false;
                try
                {
                    var manifest = await _services.Settings.BackupStoreAsync(dlg.FileName);
                    if (_screenGeneration != generation || IsDisposed) return;
                    manifestLbl.ForeColor = ThemeTokens.Emerald;
                    manifestLbl.Text = FormatManifest(manifest, Pick("✓ تم إنشاء النسخة الاحتياطية بنجاح:", "✓ Yedek oluşturuldu:", "✓ Backup created successfully:"));
                }
                catch (RuleException ex) { manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = ex.Message; }
                catch (Exception ex) { Diagnostics.Write("zip-backup", ex); manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."); }
                finally { if (!IsDisposed && !createZipBtn.IsDisposed) createZipBtn.Enabled = true; }
            };

            validateZipBtn.Click += async (_, _) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Filter = Pick("نسخة ستوكورا الاحتياطية (*.zip)|*.zip", "Stokora yedeği (*.zip)|*.zip", "Stokora backup (*.zip)|*.zip")
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                validateZipBtn.Enabled = false;
                try
                {
                    var manifest = await _services.Settings.ValidateBackupAsync(dlg.FileName);
                    if (_screenGeneration != generation || IsDisposed) return;
                    manifestLbl.ForeColor = ThemeTokens.Emerald;
                    manifestLbl.Text = FormatManifest(manifest, Pick("✓ النسخة الاحتياطية سليمة وصالحة للاستعادة:", "✓ Yedek doğrulandı ve geri yüklemeye uygun:", "✓ Backup is valid and ready to restore:"));
                }
                catch (RuleException ex) { manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = ex.Message; }
                catch (Exception ex) { Diagnostics.Write("zip-validate", ex); manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = Pick("ملف النسخة الاحتياطية غير صالح أو تالف.", "Yedek dosyası geçersiz veya bozuk.", "Backup file is invalid or corrupted."); }
                finally { if (!IsDisposed && !validateZipBtn.IsDisposed) validateZipBtn.Enabled = true; }
            };

            restoreZipBtn.Click += async (_, _) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Filter = Pick("نسخة ستوكورا الاحتياطية (*.zip)|*.zip", "Stokora yedeği (*.zip)|*.zip", "Stokora backup (*.zip)|*.zip")
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                restoreZipBtn.Enabled = false;
                try
                {
                    var manifest = await _services.Settings.ValidateBackupAsync(dlg.FileName);
                    if (_screenGeneration != generation || IsDisposed) return;
                    var confirmMsg = FormatManifest(manifest, Pick(
                        "سيتم استبدال بيانات المتجر الحالية بهذه النسخة (مع حفظ لقطة أمان تلقائية قبل الاستعادة). هل تريد المتابعة؟",
                        "Mevcut mağaza verileri bu yedekle değiştirilecek (öncesinde otomatik güvenlik yedeği alınır). Devam edilsin mi?",
                        "Current store data will be replaced by this backup (an automatic recovery snapshot is taken first). Continue?"));
                    if (!Confirm(this, Pick("تأكيد الاستعادة", "Geri yüklemeyi onayla", "Confirm restore"), confirmMsg)) return;

                    await _services.Settings.RestoreStoreAsync(dlg.FileName);
                    if (IsDisposed) return;
                    ResetSessionWorkspaceState(Session);
                    status.Text = Pick("تمت استعادة النسخة الاحتياطية بنجاح.", "Yedek başarıyla geri yüklendi.", "Backup restored successfully.");
                    DevExpress.XtraEditors.XtraMessageBox.Show(this, Pick("تمت استعادة بيانات المتجر وصوره وشعاره بنجاح.", "Mağaza verileri, görseller ve logo geri yüklendi.", "Store data, images, and logo were restored successfully."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (RuleException ex) { manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = ex.Message; }
                catch (Exception ex) { Diagnostics.Write("zip-restore", ex); manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = Pick("تعذرت الاستعادة. لم تتغير بيانات المتجر.", "Geri yükleme başarısız. Mevcut veriler korundu.", "Restore failed. Existing store data was preserved."); }
                finally { if (!IsDisposed && !restoreZipBtn.IsDisposed) restoreZipBtn.Enabled = true; }
            };
        }

        stack.Controls.Add(SimpleSettingCard(
            Pick("اللغة والمظهر", "Dil ve görünüm", "Language and appearance"),
            Pick("تُحفظ اختياراتك على هذا الجهاز.", "Seçimleriniz bu bilgisayara kaydedilir.", "Your preferences are saved on this computer."),
            Desktop.Appearance.Picker(_folder, RefreshAppearance)), 0, 2);

        stack.Controls.Add(SimpleSettingCard(
            Pick("الحساب الحالي", "Geçerli hesap", "Current account"),
            (_isDemo ? Pick("جلسة تجريبية", "Demo oturumu", "Demo session") : Session.FullName) + "   •   " + RoleLabel(Session.Role),
            Button(Words.Get(_isDemo ? "Giriş yap" : "Oturumu kapat"), 170, "logout", async () => await SignOutAndReturnAsync())), 0, 3);

        outer.Controls.Add(stack);
        return outer;
    }

    private Control StaffAndAuditTab(int generation)
    {
        var isDemo = Session.IsDemo;
        var root = Theme.Layout(1, isDemo ? 3 : 2);
        if (isDemo) Theme.Rows(root, 44, -52, -48);
        else Theme.Rows(root, -52, -48);
        Theme.Columns(root, -100);

        if (isDemo)
        {
            var demoNotice = new Badge(
                Pick("الوضع التجريبي: إنشاء أو تعديل حسابات الموظفين متاح داخل المتاجر الحقيقية فقط.",
                     "Demo modu: Personel oluşturma ve düzenleme yalnızca gerçek mağazalarda kullanılabilir.",
                     "Demo mode: creating or editing staff accounts is available in real stores only."),
                Theme.Amber, Theme.AmberTint)
            {
                Name = "StaffDemoNotice",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10)
            };
            root.Controls.Add(demoNotice, 0, 0);
        }

        // Top Card: Employees & Permissions
        var empCard = new Card { Margin = new Padding(0, 0, 0, 12) };
        var empRows = Theme.Layout(1, 2);
        Theme.Rows(empRows, 40, -100);

        var empBtns = Theme.Layout(2, 1);
        empBtns.Dock = DockStyle.None;
        empBtns.Size = new Size(328, 34);
        Theme.Columns(empBtns, 172, 156);
        var newEmpBtn = Button(Pick("موظف جديد", "Yeni personel", "New employee"), 144, "plus", () => { }, "primary");
        newEmpBtn.Name = "NewEmployeeButton";
        newEmpBtn.Dock = DockStyle.Fill;
        var editEmpBtn = Button(Pick("تعديل الصلاحيات", "Yetkileri düzenle", "Edit permissions"), 164, "edit", () => { }, "secondary");
        editEmpBtn.Name = "EditEmployeeButton";
        editEmpBtn.Dock = DockStyle.Fill;
        editEmpBtn.Margin = new Padding(0, 0, 8, 0);
        newEmpBtn.Enabled = !isDemo;
        editEmpBtn.Enabled = false;
        empBtns.Controls.Add(editEmpBtn, 0, 0);
        empBtns.Controls.Add(newEmpBtn, 1, 0);
        empRows.Controls.Add(SectionTitle(Pick("الموظفون والصلاحيات", "Personel ve yetkiler", "Staff & permissions"), empBtns), 0, 0);

        var empGrid = Table(compact: false);
        empGrid.Name = "EmployeesGrid";
        Column(empGrid, "name", Pick("الاسم الكامل", "AD SOYAD", "FULL NAME"), 28, 120);
        Column(empGrid, "username", Pick("اسم المستخدم", "KULLANICI", "USERNAME"), 24, 110);
        Column(empGrid, "role", Pick("الدور", "ROL", "ROLE"), 24, 110);
        Column(empGrid, "status", Pick("الحالة", "DURUM", "STATUS"), 24, 96);
        empGrid.Tint("status", val => val == Pick("نشط", "Aktif", "Active")
            ? (Theme.Teal, Theme.TealTint) : (Theme.Red, Theme.RedTint));
        var empWrap = WithEmpty(empGrid, 0, Pick("لا يوجد موظفون.", "Personel bulunamadı.", "No staff found."));
        empRows.Controls.Add(empWrap, 0, 1);
        empCard.Controls.Add(empRows);
        root.Controls.Add(empCard, 0, isDemo ? 1 : 0);

        // Bottom Card: Audit Logs
        var auditCard = new Card();
        var auditRows = Theme.Layout(1, 3);
        Theme.Rows(auditRows, 34, -100, 42);
        auditRows.Controls.Add(SectionTitle(Pick("سجل النشاط والعمليات", "İşlem ve denetim kayıtları", "Audit logs")), 0, 0);

        var auditGrid = Table(compact: true);
        auditGrid.Name = "AuditLogsGrid";
        Column(auditGrid, "time", Words.Get("TARİH"), 18, 110);
        Column(auditGrid, "employee", Pick("الموظف", "PERSONEL", "EMPLOYEE"), 18, 100);
        Column(auditGrid, "action", Pick("الإجراء", "İŞLEM", "ACTION"), 20, 106);
        Column(auditGrid, "entity", Pick("القسم", "MODÜL", "ENTITY"), 16, 86);
        Column(auditGrid, "summary", Pick("ملخص", "ÖZET", "SUMMARY"), 28, 120);
        var auditWrap = WithEmpty(auditGrid, 0, Pick("لا توجد سجلات نشاط بعد.", "Henüz denetim kaydı yok.", "No audit records yet."));
        auditRows.Controls.Add(auditWrap, 0, 1);

        var auditPage = 1;
        var auditTotal = 0;
        var auditBusy = false;
        const int auditPageSize = 30;
        var auditPager = Theme.Layout(3, 1);
        Theme.Columns(auditPager, 120, -100, 120);
        StoreCommand auditPrev = null!;
        StoreCommand auditNext = null!;
        Label auditPageLbl = null!;
        auditPrev = Button(Pick("السابق", "Önceki", "Previous"), 110, "", async () => { if (!auditBusy && auditPage > 1) { auditPage--; await LoadAuditAsync(); } });
        auditPrev.Name = "AuditPrevBtn";
        auditNext = Button(Pick("التالي", "Sonraki", "Next"), 110, "", async () => { if (!auditBusy && auditPage * auditPageSize < auditTotal) { auditPage++; await LoadAuditAsync(); } });
        auditNext.Name = "AuditNextBtn";
        auditPageLbl = Theme.Label("", 8.75f, true, ThemeTokens.TextMuted);
        auditPageLbl.Dock = DockStyle.Fill;
        auditPageLbl.AutoSize = false;
        auditPageLbl.TextAlign = ContentAlignment.MiddleCenter;
        auditPager.Controls.Add(auditPrev, 0, 0);
        auditPager.Controls.Add(auditPageLbl, 1, 0);
        auditPager.Controls.Add(auditNext, 2, 0);
        auditRows.Controls.Add(auditPager, 0, 2);
        auditCard.Controls.Add(auditRows);
        root.Controls.Add(auditCard, 0, isDemo ? 2 : 1);

        void SyncEmpButtons()
        {
            var sel = empGrid.Selected<EmployeeDto>();
            editEmpBtn.Enabled = !isDemo && sel is not null && sel.Role != EmployeeRole.Owner && sel.Id != Session.EmployeeId;
        }

        async Task LoadEmployeesAsync()
        {
            try
            {
                var list = await _services.Employees.GetEmployeesAsync();
                if (_screenGeneration != generation || IsDisposed || empGrid.IsDisposed) return;
                empGrid.LoadRows(list, e => [
                    e.FullName,
                    e.Username,
                    RoleLabel(e.Role),
                    e.IsActive ? Pick("نشط", "Aktif", "Active") : Pick("معطّل", "Pasif", "Inactive")
                ]);
                UpdateEmpty(empWrap, empGrid);
                SyncEmpButtons();
            }
            catch (Exception ex) { Diagnostics.Write("employees-load", ex); }
        }

        async Task LoadAuditAsync()
        {
            auditBusy = true;
            auditPrev.Enabled = auditNext.Enabled = false;
            try
            {
                var res = await _services.Employees.GetAuditLogsAsync(auditPage, auditPageSize);
                if (_screenGeneration != generation || IsDisposed || auditGrid.IsDisposed) return;
                auditTotal = res.TotalCount;
                auditGrid.LoadRows(res.Items, a => [
                    a.OccurredAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    a.EmployeeName,
                    a.Action,
                    a.EntityName,
                    a.Summary
                ]);
                UpdateEmpty(auditWrap, auditGrid);
                var pages = Math.Max(1, (int)Math.Ceiling(auditTotal / (double)auditPageSize));
                auditPageLbl.Text = Pick($"صفحة {auditPage} من {pages}", $"Sayfa {auditPage} / {pages}", $"Page {auditPage} of {pages}");
                auditPrev.Enabled = auditPage > 1;
                auditNext.Enabled = auditPage < pages;
            }
            catch (Exception ex) { Diagnostics.Write("audit-load", ex); }
            finally { auditBusy = false; }
        }

        empGrid.SelectionChanged += (_, _) => SyncEmpButtons();
        newEmpBtn.Click += async (_, _) =>
        {
            if (isDemo) return;
            using var dlg = new EmployeeDialog(_services.Employees, Session, null);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            status.Text = Pick("تم إنشاء حساب الموظف بنجاح.", "Personel hesabı oluşturuldu.", "Employee account created.");
            await LoadEmployeesAsync();
            await LoadAuditAsync();
        };
        editEmpBtn.Click += async (_, _) =>
        {
            if (isDemo || empGrid.Selected<EmployeeDto>() is not { } sel) return;
            using var dlg = new EmployeeDialog(_services.Employees, Session, sel);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            status.Text = Pick("تم تحديث صلاحيات الموظف بنجاح.", "Personel yetkileri güncellendi.", "Employee permissions updated.");
            await LoadEmployeesAsync();
            await LoadAuditAsync();
        };

        BeginInvoke(new Action(async () =>
        {
            await LoadEmployeesAsync();
            await LoadAuditAsync();
        }));

        return root;
    }

    private static Control SimpleSettingCard(string title, string note, Control control)
    {
        var card = new Card { Dock = DockStyle.Top, Height = 122, Padding = new Padding(22, 16, 22, 16), Margin = new Padding(0, 0, 0, 14) };
        var row = Theme.Layout(2, 1);
        Theme.Columns(row, -100, 230);
        var info = Theme.Layout(1, 2);
        Theme.Rows(info, 36, -100);
        info.Controls.Add(SectionTitle(title), 0, 0);
        var label = Theme.Label(note, 9.75f, color: Theme.Muted);
        label.AutoSize = false;
        label.Dock = DockStyle.Fill;
        info.Controls.Add(label, 0, 1);
        row.Controls.Add(info, 0, 0);
        control.Dock = DockStyle.None;
        control.Size = new Size(220, 46);
        control.Anchor = AnchorStyles.None;
        row.Controls.Add(control, 1, 0);
        card.Controls.Add(row);
        return card;
    }
}

internal sealed class EmployeeDialog : XtraForm
{
    private sealed record RoleItem(EmployeeRole Role)
    {
        public override string ToString() => RoleLabel(Role);
    }

    public EmployeeDialog(IEmployeeService service, UserSessionDto caller, EmployeeDto? existing)
    {
        var isNew = existing is null;
        var heading = isNew
            ? Pick("إنشاء حساب موظف جديد", "Yeni personel hesabı", "Create employee account")
            : Pick($"تعديل صلاحيات — {existing!.FullName}", $"Yetki düzenle — {existing!.FullName}", $"Edit permissions — {existing!.FullName}");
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
        ClientSize = new Size(640, isNew ? 640 : 538);

        var root = Theme.Layout(1, isNew ? 7 : 5);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        if (isNew) Theme.Rows(root, 72, 62, 62, 58, -100, 34, 46);
        else Theme.Rows(root, 72, 58, -100, 34, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Pick("حدد الدور والصلاحيات المسموح بها لهذا الموظف", "Personelin rolünü ve yetkilerini belirleyin", "Configure role and permitted actions for this employee")), 0, 0);

        Control Field(string caption, Control input)
        {
            var g = Theme.Layout(1, 2);
            Theme.Rows(g, 20, -100);
            g.Controls.Add(Theme.Label(caption, 9f, true), 0, 0);
            input.Dock = DockStyle.Top;
            g.Controls.Add(input, 0, 1);
            return g;
        }

        var fullNameBox = EditDialog.Editor(existing?.FullName ?? "", 100);
        var usernameBox = EditDialog.Editor(existing?.Username ?? "", 60);
        var passwordBox = EditDialog.Editor("", 120);
        passwordBox.Properties.UseSystemPasswordChar = true;

        var roleBox = new ComboBoxEdit { Height = 34 };
        roleBox.Properties.AutoHeight = false;
        roleBox.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        roleBox.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        roleBox.Properties.Appearance.ForeColor = Theme.Ink;
        roleBox.Properties.Appearance.Options.UseBackColor = true;
        roleBox.Properties.Appearance.Options.UseForeColor = true;
        foreach (var r in new[] { EmployeeRole.Manager, EmployeeRole.Cashier, EmployeeRole.InventoryClerk })
            roleBox.Properties.Items.Add(new RoleItem(r));
        roleBox.SelectedIndex = existing?.Role switch
        {
            EmployeeRole.Manager => 0,
            EmployeeRole.InventoryClerk => 2,
            _ => 1
        };

        var activeCheck = new CheckEdit
        {
            Text = Pick("حساب نشط ومسموح له بالدخول", "Hesap aktif (giriş yapabilir)", "Active account (allowed to sign in)"),
            Checked = existing?.IsActive ?? true,
            Dock = DockStyle.Left,
            Width = 300
        };

        var rowIdx = 1;
        if (isNew)
        {
            var idRow = Theme.Layout(2, 1);
            Theme.Columns(idRow, -55, -45);
            idRow.Controls.Add(Field(Pick("الاسم الكامل", "Ad soyad", "Full name"), fullNameBox), 0, 0);
            var userWrap = Field(Pick("اسم المستخدم", "Kullanıcı adı", "Username"), usernameBox);
            userWrap.Margin = new Padding(12, 0, 0, 0);
            idRow.Controls.Add(userWrap, 1, 0);
            root.Controls.Add(idRow, 0, rowIdx++);
            root.Controls.Add(Field(Pick("كلمة المرور", "Şifre", "Password"), passwordBox), 0, rowIdx++);
        }

        var roleRow = Theme.Layout(2, 1);
        Theme.Columns(roleRow, -55, -45);
        roleRow.Controls.Add(Field(Pick("الدور الوظيفي", "Rol", "Role"), roleBox), 0, 0);
        if (!isNew)
        {
            var activeWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 18, 0, 0) };
            activeWrap.Controls.Add(activeCheck);
            roleRow.Controls.Add(activeWrap, 1, 0);
        }
        root.Controls.Add(roleRow, 0, rowIdx++);

        // 14 Permission checkboxes in 2 crisp columns
        var permCard = new Card { Padding = new Padding(14, 10, 14, 10) };
        var permGrid = Theme.Layout(2, 7);
        Theme.Columns(permGrid, -50, -50);
        Theme.Rows(permGrid, -14, -14, -14, -14, -14, -14, -16);
        var callerMask = RolePermissions.ToMask(caller.Permissions);
        var isOwner = caller.Role == EmployeeRole.Owner;

        var keys = new[]
        {
            nameof(PermissionSet.CanViewCostAndProfit),
            nameof(PermissionSet.CanViewFinancialReports),
            nameof(PermissionSet.CanExportReports),
            nameof(PermissionSet.CanManageCatalogAndPrices),
            nameof(PermissionSet.CanManageInventory),
            nameof(PermissionSet.CanSellPos),
            nameof(PermissionSet.CanApplyDiscounts),
            nameof(PermissionSet.CanProcessReturns),
            nameof(PermissionSet.CanManagePurchasesAndSuppliers),
            nameof(PermissionSet.CanManagePayments),
            nameof(PermissionSet.CanManageExpenses),
            nameof(PermissionSet.CanManageEmployees),
            nameof(PermissionSet.CanManageStoreSettings),
            nameof(PermissionSet.CanBackupAndRestore)
        };
        var checks = new CheckEdit[keys.Length];
        for (var i = 0; i < keys.Length; i++)
        {
            var canGrantBit = (callerMask & (1 << i)) != 0 && (isOwner || (i != 11 && i != 13));
            var cb = new CheckEdit
            {
                Text = PermissionLabel(keys[i]),
                Dock = DockStyle.Fill,
                Enabled = canGrantBit,
                Properties =
                {
                    Appearance =
                    {
                        ForeColor = canGrantBit ? Theme.Ink : ThemeTokens.TextSoft,
                        TextOptions = { HotkeyPrefix = DevExpress.Utils.HKeyPrefix.None }
                    }
                }
            };
            checks[i] = cb;
            permGrid.Controls.Add(cb, i % 2, i / 2);
        }

        void ApplyMask(int mask)
        {
            for (var i = 0; i < checks.Length; i++)
                checks[i].Checked = checks[i].Enabled && (mask & (1 << i)) != 0;
        }
        ApplyMask(existing is not null ? RolePermissions.ToMask(existing.Permissions) : RolePermissions.DefaultMask(((RoleItem)roleBox.SelectedItem!).Role));
        roleBox.SelectedIndexChanged += (_, _) =>
        {
            if (roleBox.SelectedItem is RoleItem item)
                ApplyMask(RolePermissions.DefaultMask(item.Role));
        };

        permCard.Controls.Add(permGrid);
        root.Controls.Add(permCard, 0, rowIdx++);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, rowIdx++);

        var requestId = Guid.NewGuid();
        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 124, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(save);
        btns.Controls.Add(cancel);
        root.Controls.Add(btns, 0, rowIdx);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(root);

        save.Click += async (_, _) =>
        {
            err.Text = "";
            if (roleBox.SelectedItem is not RoleItem roleItem) return;
            var mask = 0;
            for (var i = 0; i < checks.Length; i++)
                if (checks[i].Checked && checks[i].Enabled) mask |= 1 << i;
            var perms = RolePermissions.Read(mask);
            save.Enabled = false;
            try
            {
                if (isNew)
                {
                    await service.CreateEmployeeAsync(new CreateEmployeeAccountCommand(
                        usernameBox.Text.Trim(), passwordBox.Text, fullNameBox.Text.Trim(),
                        roleItem.Role, perms, requestId));
                }
                else
                {
                    await service.UpdatePermissionsAsync(new UpdateEmployeePermissionsCommand(
                        existing!.Id, roleItem.Role, perms, activeCheck.Checked, requestId));
                }
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (UnauthorizedAccessException) { if (!IsDisposed) err.Text = RestrictedSectionNotice; }
            catch (Exception ex) { Diagnostics.Write("employee-save", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };
    }
}
