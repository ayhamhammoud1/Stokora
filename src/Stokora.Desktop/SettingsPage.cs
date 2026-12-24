using DevExpress.XtraEditors;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control SettingsPage(int generation)
    {
        var canStore = Permissions.CanManageStoreSettings;
        var canBackup = Permissions.CanBackupAndRestore;

        var outer = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = ThemeTokens.Canvas,
            Padding = new Padding(27, 17, 26, 20)
        };

        var stack = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 6,
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = ThemeTokens.Canvas,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        stack.Controls.Add(new WorkspaceBanner(PageTitle(Page.Settings), _isDemo
            ? Pick("المتجر التجريبي", "Demo mağaza", "Demo store") : CurrentStore.StoreName)
        {
            Dock = DockStyle.Top,
            Height = 76,
            Margin = new Padding(0, 0, 0, 14)
        }, 0, 0);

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
            stack.Controls.Add(identityCard, 0, 1);
        }
        else
        {
            var body = Theme.Layout(3, 1);
            Theme.Columns(body, -100, 20, 220);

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

            // Logo Box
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
            Theme.Columns(logoBtns, -60, -40);
            var uploadLogoBtn = Button(Pick("رفع شعار", "Logo yükle", "Upload logo"), 120, "plus", () => { }, "secondary");
            uploadLogoBtn.Name = "UploadLogoButton";
            uploadLogoBtn.Dock = DockStyle.Fill;
            uploadLogoBtn.Margin = new Padding(0, 0, 4, 0);
            var removeLogoBtn = Button(Pick("إزالة", "Kaldır", "Remove"), 78, "close", () => { }, "secondary");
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
            stack.Controls.Add(identityCard, 0, 1);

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
                await ShowLogoAsync(null);
                settingsMsg.ForeColor = ThemeTokens.TextMuted;
                settingsMsg.Text = Pick("ستتم إزالة الشعار عند الحفظ.", "Logo kaydettiğinizde kaldırılacak.", "Logo will be removed when saved.");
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
            stack.Controls.Add(backupCard, 0, 2);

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
                    MessageBox.Show(this, Pick("تمت استعادة بيانات المتجر وصوره وشعاره بنجاح.", "Mağaza verileri, görseller ve logo geri yüklendi.", "Store data, images, and logo were restored successfully."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (RuleException ex) { manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = ex.Message; }
                catch (Exception ex) { Diagnostics.Write("zip-restore", ex); manifestLbl.ForeColor = ThemeTokens.Rose; manifestLbl.Text = Pick("تعذرت الاستعادة. لم تتغير بيانات المتجر.", "Geri yükleme başarısız. Mevcut veriler korundu.", "Restore failed. Existing store data was preserved."); }
                finally { if (!IsDisposed && !restoreZipBtn.IsDisposed) restoreZipBtn.Enabled = true; }
            };
        }

        // CARD 3: Language & Appearance (preserves ThemeWave!)
        stack.Controls.Add(SimpleSettingCard(
            Pick("اللغة والمظهر", "Dil ve görünüm", "Language and appearance"),
            Pick("تُحفظ اختياراتك على هذا الجهاز.", "Seçimleriniz bu bilgisayara kaydedilir.", "Your preferences are saved on this computer."),
            Appearance.Picker(_folder, RefreshAppearance)), 0, 3);

        // CARD 4: Current Account
        stack.Controls.Add(SimpleSettingCard(
            Pick("الحساب الحالي", "Geçerli hesap", "Current account"),
            (_isDemo ? Pick("جلسة تجريبية", "Demo oturumu", "Demo session") : Session.FullName) + "   •   " + RoleLabel(Session.Role),
            Button(Words.Get(_isDemo ? "Giriş yap" : "Oturumu kapat"), 170, "logout", async () => await SignOutAndReturnAsync())), 0, 4);

        outer.Controls.Add(stack);
        return outer;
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
