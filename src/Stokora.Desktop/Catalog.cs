using DevExpress.XtraReports.UI;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Desktop.Design;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private void ShowStockReport(IReadOnlyList<ProductView> items)
    {
        if (!Permissions.CanExportReports) throw new UnauthorizedAccessException();
        if (items.Count == 0) throw new RuleException(Words.Get("Bu filtrelerle eşleşen ürün yok."));
        using var document = new InventoryReport(CurrentStore.StoreName, items, _store.Today, _isDemo);
        using var preview = new ReportPrintTool(document);
        preview.ShowPreviewDialog();
    }

    private Control Catalog(int generation)
    {
        var canManage = Permissions.CanManageCatalogAndPrices;
        var root = PageLayout(87, 49, -100);
        var topAction = canManage
            ? (_categoriesTab
                ? Button(Words.Get("Kategori ekle"), 142, "plus", () =>
                {
                    using var dlg = new CategoryDialog(_services.Categories, null);
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    Display(Page.Products);
                    status.Text = Words.Get("Kategori kaydedildi.");
                }, "primary")
                : Button(Words.Get("Yeni ürün"), 135, "plus", NewProduct, "primary"))
            : null;
        root.Controls.Add(topAction is null
            ? Heading(Words.Get("Ürünler ve Kategoriler"), Pick("إدارة المنتجات، الصور، الباركود، والأسعار", "Ürünler, görseller, barkodlar ve fiyatlar", "Manage products, photos, barcodes, and pricing"))
            : Heading(Words.Get("Ürünler ve Kategoriler"), Pick("إدارة المنتجات، الصور، الباركود، والأسعار", "Ürünler, görseller, barkodlar ve fiyatlar", "Manage products, photos, barcodes, and pricing"), 270, topAction), 0, 0);

        var tabs = Theme.Flow();
        tabs.Controls.Add(Button(Words.Get("Ürünler"), 112, "box", () => { _categoriesTab = false; Display(Page.Products); },
            _categoriesTab ? "secondary" : "primary"));
        tabs.Controls.Add(Button(Words.Get("Kategoriler"), 128, "stack", () => { _categoriesTab = true; Display(Page.Products); },
            _categoriesTab ? "primary" : "secondary"));

        var rightBar = Theme.Flow(reverse: true);
        if (!_categoriesTab)
        {
            if (canManage)
            {
                rightBar.Controls.Add(Button(Words.Get("CSV içe aktar"), 132, "file", ImportProducts));
                rightBar.Controls.Add(Button(Words.Get("Şablon"), 84, "", SaveCatalogTemplate));
            }
            rightBar.Controls.Add(Button(Pick("جدول", "Tablo", "Table"), 86, "stack",
                () => { _catalogCardsView = false; Display(Page.Products); }, _catalogCardsView ? "secondary" : "primary"));
            rightBar.Controls.Add(Button(Pick("بطاقات", "Kartlar", "Cards"), 92, "home",
                () => { _catalogCardsView = true; Display(Page.Products); }, _catalogCardsView ? "primary" : "secondary"));
        }

        var tabRow = Theme.Layout(2, 1);
        Theme.Columns(tabRow, 260, -100);
        tabRow.Controls.Add(tabs, 0, 0);
        tabRow.Controls.Add(rightBar, 1, 0);
        root.Controls.Add(tabRow, 0, 1);
        root.Controls.Add(_categoriesTab ? CategoryList(generation) : ProductCatalogView(generation), 0, 2);
        return root;
    }

    private Control ProductCatalogView(int generation)
    {
        var symbol = CurrentStore.CurrencySymbol;
        var canManageCatalog = Permissions.CanManageCatalogAndPrices;
        var canViewCost = Permissions.CanViewCostAndProfit;
        var canSell = Permissions.CanSellPos;
        var canRecordMoves = Permissions.CanManageInventory || canSell || Permissions.CanProcessReturns;
        var canViewMoves = IsPageAllowed(Page.Movements, Permissions);

        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 52, -100, 46);

        var filters = Theme.Layout(5, 1);
        Theme.Columns(filters, -100, 158, 181, 134, 96);
        var query = new DevExpress.XtraEditors.SearchControl { Height = 34, Margin = new Padding(0, 4, 8, 0) };
        query.Properties.AutoHeight = false;
        query.Properties.Appearance.Font = Theme.Font();
        query.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        query.Properties.Appearance.ForeColor = Theme.Ink;
        query.Properties.NullValuePrompt = Pick("ابحث بالاسم أو SKU أو الباركود", "İsim, SKU veya barkod ara", "Search name, SKU, or barcode");
        query.AccessibleName = query.Properties.NullValuePrompt;
        query.Dock = DockStyle.Top;

        var all = new CategoryView(0, Words.Get("Tüm kategoriler"), 0);
        var category = EditDialog.Choices(new[] { all }.Concat(_categories));
        category.Dock = DockStyle.Top;

        var stock = EditDialog.Choices(new[]
        {
            Words.Get("Aktif ürünler"),
            Words.Get("Düşük stok"),
            Pick("راكد (30+ يوم)", "Durgun (30+ gün)", "Dead stock (30+d)"),
            Words.Get("Arşiv"),
            Words.Get("Tüm durumlar")
        });
        stock.Dock = DockStyle.Top;
        stock.SelectedIndex = _lowOnly ? 1 : 0;

        var sort = EditDialog.Choices(new[]
        {
            Pick("الاسم", "İsim", "Name"),
            Pick("السعر (الأعلى)", "Fiyat (yüksek)", "Price (high)"),
            Pick("المخزون (الأقل)", "Stok (düşük)", "Stock (low)"),
            "SKU"
        });
        sort.Dock = DockStyle.Top;

        var count = Theme.Label("", 9, true, Theme.Muted);
        count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        count.Margin = new Padding(0, 9, 0, 0);

        filters.Controls.Add(query, 0, 0);
        filters.Controls.Add(category, 1, 0);
        filters.Controls.Add(stock, 2, 0);
        filters.Controls.Add(sort, 3, 0);
        filters.Controls.Add(count, 4, 0);
        rows.Controls.Add(filters, 0, 0);

        // Dual view container (Cards Flow vs DevExpress StoreGrid)
        ProductQuery? activeQuery = null;
        ProductCardDto? selectedCard = null;

        var cardsHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            BackColor = Theme.Surface,
            Padding = new Padding(4),
            Visible = _catalogCardsView
        };

        var grid = Table();
        grid.AccessibleName = Words.Get("Ürünler tablosu");
        Column(grid, "name", Words.Get("ÜRÜN ADI"), 24, 115);
        Column(grid, "sku", Words.Get("SKU"), 11, 70);
        Column(grid, "barcode", Pick("الباركود", "BARKOD", "BARCODE"), 12, 74);
        Column(grid, "category", Words.Get("KATEGORİ"), 13, 82);
        Column(grid, "price", Pick("سعر البيع", "SATIŞ", "PRICE"), 11, 78);
        if (canViewCost)
        {
            Column(grid, "cost", Pick("التكلفة", "MALİYET", "COST"), 11, 76);
            Column(grid, "margin", Pick("الهامش", "MARJ", "MARGIN"), 9, 62);
        }
        Column(grid, "balance", Words.Get("STOK"), 9, 56, number: true);
        Column(grid, "status", Words.Get("DURUM"), 12, 84);
        grid.Tint("status", value => value switch
        {
            var s when s == Words.Get("Tükendi") => (Theme.Red, Theme.RedTint),
            var s when s == Words.Get("Düşük stok") => (Theme.Amber, Theme.AmberTint),
            var s when s == Pick("راكد", "Durgun", "Dead stock") => (Theme.Primary, Theme.VioletTint),
            var s when s == Words.Get("Arşiv") => (Theme.Muted, Theme.Canvas),
            _ => (Theme.Teal, Theme.TealTint)
        });
        var tableWrap = WithEmpty(grid, 0, Words.Get("Bu filtrelerle eşleşen ürün yok."));
        tableWrap.Visible = !_catalogCardsView;

        var contentHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        contentHost.Controls.Add(cardsHost);
        contentHost.Controls.Add(tableWrap);
        var pages = new PageNavigator("Catalog", contentHost);
        rows.Controls.Add(pages.View, 0, 1);

        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);

        ProductCardDto? CurrentSelection() => _catalogCardsView ? selectedCard : grid.Selected<ProductCardDto>();

        StoreCommand editBtn = null!, priceHistoryBtn = null!, moveBtn = null!, histBtn = null!, archiveBtn = null!;

        async void EditSelected()
        {
            if (!canManageCatalog || CurrentSelection() is not { } item) return;
            try
            {
                var orig = _isDemo ? (_store.Products().FirstOrDefault(r => r.Id == item.Id)?.Name ?? item.Name) : item.Name;
                using var dlg = new ProductDialog(_services, _categories, item, canViewCost, symbol, orig);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                await ReloadAsync(pages.Current);
                if (_screenGeneration == generation && !IsDisposed) status.Text = Words.Get("Ürün güncellendi.");
            }
            catch (Exception ex)
            {
                Diagnostics.Write("edit-product", ex);
                if (!IsDisposed) ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
            }
        }

        editBtn = Button(Words.Get("Düzenle"), 97, "edit", EditSelected);
        priceHistoryBtn = Button(Pick("سجل الأسعار", "Fiyat geçmişi", "Price history"), 126, "calendar", () =>
        {
            if (!canViewCost || CurrentSelection() is not { } item) return;
            using var hist = new PriceHistoryDialog(_services, item, symbol);
            hist.ShowDialog(this);
        });
        moveBtn = Button(Words.Get("Hareket ekle"), 126, "plus", () => { if (canRecordMoves && CurrentSelection() is { } item) NewMovement(item.Id); });
        histBtn = Button(Words.Get("Hareketleri gör"), 148, "swap", () =>
        {
            if (!canViewMoves || CurrentSelection() is not { } item) return;
            _movementProduct = item.Id;
            Display(Page.Movements);
        });
        var archiveBusy = false;
        archiveBtn = Button(Words.Get("Arşivle / sil"), 128, "", async () =>
        {
            if (archiveBusy || !canManageCatalog || CurrentSelection() is not { } item) return;
            archiveBusy = true;
            archiveBtn.Enabled = false;
            try
            {
                if (item.Archived)
                {
                    await _services.Catalog.ArchiveAsync(item.Id, archived: false);
                    if (_screenGeneration != generation || IsDisposed) return;
                    stock.SelectedIndex = 0;
                    _lowOnly = false;
                    await ReloadAsync(pages.Current);
                    status.Text = Words.Get("Ürün yeniden etkinleştirildi.");
                    return;
                }
                if (!Confirm(this, Words.Get("Ürünü arşivle"), Words.Format("{0} arşivlensin mi? Hareket geçmişi korunur.", item.Name))) return;
                await _services.Catalog.ArchiveAsync(item.Id, archived: true);
                if (_screenGeneration != generation || IsDisposed) return;
                await ReloadAsync(pages.Current);
                status.Text = Words.Get("Ürün arşivlendi.");
            }
            catch (RuleException ex) { if (!IsDisposed) DevExpress.XtraEditors.XtraMessageBox.Show(this, ex.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (UnauthorizedAccessException) { if (!IsDisposed) DevExpress.XtraEditors.XtraMessageBox.Show(this, RestrictedSectionNotice, UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (Exception ex)
            {
                Diagnostics.Write("archive-product", ex);
                if (!IsDisposed) ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
            }
            finally
            {
                archiveBusy = false;
                if (_screenGeneration == generation && !IsDisposed && !archiveBtn.IsDisposed)
                    archiveBtn.Enabled = CurrentSelection() is not null;
            }
        });

        if (canManageCatalog) actions.Controls.Add(editBtn);
        if (canViewCost) actions.Controls.Add(priceHistoryBtn);
        if (canRecordMoves) actions.Controls.Add(moveBtn);
        if (canViewMoves) actions.Controls.Add(histBtn);
        if (canManageCatalog) actions.Controls.Add(archiveBtn);
        if (Permissions.CanExportReports)
        {
            var reportBusy = false;
            StoreCommand reportBtn = null!;
            reportBtn = Button(Pick("تقرير المخزون", "Stok raporu", "Stock report"), 138, "file", async () =>
            {
                if (reportBusy || activeQuery is not { } filter) return;
                reportBusy = true;
                reportBtn.Enabled = false;
                try
                {
                    var catalog = _services.Catalog;
                    var matches = await PageNavigator.AllAsync(n => catalog.QueryAsync(filter with { PageNumber = n, PageSize = 250 }));
                    if (_screenGeneration != generation || IsDisposed) return;
                    var inventory = _store.Products().ToDictionary(x => x.Id);
                    Run(() => ShowStockReport(matches.Where(p => inventory.ContainsKey(p.Id)).Select(p =>
                        inventory[p.Id] with { Name = SampleName(p.Name), Category = SampleName(p.CategoryName), Balance = p.Balance }).ToArray()));
                }
                catch (Exception ex)
                {
                    Diagnostics.Write("catalog-report", ex);
                    if (_screenGeneration == generation && !IsDisposed)
                        ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
                }
                finally
                {
                    reportBusy = false;
                    if (_screenGeneration == generation && !IsDisposed && !reportBtn.IsDisposed)
                        reportBtn.Enabled = true;
                }
            });
            reportBtn.Name = "InventoryReport";
            actions.Controls.Add(reportBtn);
        }
        rows.Controls.Add(actions, 0, 2);

        void SyncButtons()
        {
            var cur = CurrentSelection();
            editBtn.Enabled = archiveBtn.Enabled = canManageCatalog && cur is not null;
            priceHistoryBtn.Enabled = canViewCost && cur is not null;
            histBtn.Enabled = canViewMoves && cur is not null;
            moveBtn.Enabled = canRecordMoves && cur is { Archived: false };
            archiveBtn.Text = cur is { Archived: true } ? Words.Get("Etkinleştir") : Words.Get("Arşivle / sil");
        }

        string StatusText(ProductCardDto p) =>
            p.Archived ? Words.Get("Arşiv")
            : p.Balance == 0 ? Words.Get("Tükendi")
            : p.IsLow ? Words.Get("Düşük stok")
            : p.IsDeadStock ? Pick("راكد", "Durgun", "Dead stock")
            : Words.Get("Yeterli");

        async Task ReloadAsync(int page = 1, bool typing = false)
        {
            var catId = (category.SelectedItem as CategoryView)?.Id;
            var (sortBy, desc) = sort.SelectedIndex switch
            {
                1 => ("SalePrice", true),
                2 => ("Balance", false),
                3 => ("Sku", false),
                _ => ("Name", false)
            };
            var productQuery = new ProductQuery(
                Search: string.IsNullOrWhiteSpace(query.Text) ? null : query.Text.Trim(),
                CategoryId: catId is > 0 ? catId : null,
                LowOnly: stock.SelectedIndex == 1 ? true : null,
                DeadStockOnly: stock.SelectedIndex == 2 ? true : null,
                IncludeArchived: stock.SelectedIndex is 3 or 4,
                SortBy: sortBy,
                Descending: desc,
                PageNumber: page, PageSize: 24, ArchivedOnly: stock.SelectedIndex == 3);

            try
            {
                var result = await pages.ReadAsync(page, n => _services.Catalog.QueryAsync(productQuery with { PageNumber = n }), typing);
                if (result == null || _screenGeneration != generation || IsDisposed || cardsHost.IsDisposed) return;

                var list = result.Items
                    .Select(p => _isDemo ? p with { Name = SampleName(p.Name), CategoryName = SampleName(p.CategoryName) } : p)
                    .ToArray();
                activeQuery = productQuery;
                count.Text = Words.Format("{0:N0} ürün", result.TotalCount);

                if (_catalogCardsView)
                {
                    RenderCards(list);
                }
                else
                {
                    grid.LoadRows(list, p => canViewCost
                        ? [p.Name, p.Sku, p.Barcode ?? "—", p.CategoryName,
                           p.SalePrice > 0 ? StoreServices.Money(p.SalePrice, symbol) : "—",
                           p.WeightedCost is decimal c ? StoreServices.Money(c, symbol) : "—",
                           p.MarginPercent is decimal m ? $"{m:N1}%" : "—",
                           (long)p.Balance, StatusText(p)]
                        : [p.Name, p.Sku, p.Barcode ?? "—", p.CategoryName,
                           p.SalePrice > 0 ? StoreServices.Money(p.SalePrice, symbol) : "—",
                           (long)p.Balance, StatusText(p)]);
                    UpdateEmpty(tableWrap, grid);
                }
                SyncButtons();
            }
            catch (Exception ex)
            {
                Diagnostics.Write("catalog-query", ex);
            }
        }

        void RenderCards(ProductCardDto[] list)
        {
            cardsHost.SuspendLayout();
            cardsHost.AutoScrollPosition = Point.Empty;
            ClearControls(cardsHost);
            selectedCard = list.FirstOrDefault();

            if (list.Length == 0)
            {
                var empty = Theme.Label(Words.Get("Bu filtrelerle eşleşen ürün yok."), 11, color: Theme.Muted);
                empty.Padding = new Padding(24);
                cardsHost.Controls.Add(empty);
                cardsHost.ResumeLayout(true);
                return;
            }

            foreach (var p in list)
            {
                var tile = new Card { Width = 296, Height = canViewCost ? 194 : 172, Dock = DockStyle.None, Margin = new Padding(6), Padding = new Padding(12), AccentBorder = p == selectedCard, Cursor = Cursors.Hand };
                var layout = Theme.Layout(1, 3);
                Theme.Rows(layout, 82, canViewCost ? 49 : 27, -100);

                var top = Theme.Layout(2, 1);
                Theme.Columns(top, 76, -100);
                top.Margin = new Padding(0, 0, 0, 6);
                var pic = new ProductPhoto();
                top.Controls.Add(pic, 0, 0);

                var info = Theme.Layout(1, 2);
                Theme.Rows(info, 36, -100);
                info.Margin = new Padding(6, 0, 6, 0);
                var nm = Theme.Label(p.Name, 9.8f, true);
                nm.AutoSize = false; nm.Dock = DockStyle.Fill; nm.AutoEllipsis = true;
                var code = Theme.Label($"{p.Sku}" + (p.Barcode is not null ? $" • {p.Barcode}" : ""), 8f, color: ThemeTokens.TextSoft);
                code.AutoSize = false; code.Dock = DockStyle.Fill; code.AutoEllipsis = true;
                info.Controls.Add(nm, 0, 0);
                info.Controls.Add(code, 0, 1);
                top.Controls.Add(info, 1, 0);
                layout.Controls.Add(top, 0, 0);

                var priceRow = Theme.Layout(2, canViewCost ? 2 : 1);
                Theme.Columns(priceRow, -48, -52);
                if (canViewCost) Theme.Rows(priceRow, 25, 22);
                var priceTxt = p.SalePrice > 0 ? StoreServices.Money(p.SalePrice, symbol) : Pick("بلا سعر", "Fiyatsız", "No price");
                priceRow.Controls.Add(Theme.Label(priceTxt, 10.5f, true, p.SalePrice > 0 ? Theme.Teal : Theme.Amber), 0, 0);
                var stText = p.IsLow && p.Balance > 0 && !p.Archived
                    ? Pick("منخفض", "Az stok", "Low stock") : StatusText(p);
                var stTone = p.Balance == 0 ? (Theme.Red, Theme.RedTint)
                    : p.IsLow ? (Theme.Amber, Theme.AmberTint)
                    : p.IsDeadStock ? (Theme.Primary, Theme.VioletTint)
                    : p.Archived ? (Theme.Muted, Theme.Canvas)
                    : (Theme.Teal, Theme.TealTint);
                var stBadge = new Badge($"{p.Balance} • {stText}", stTone.Item1, stTone.Item2) { Dock = DockStyle.Fill, Margin = new Padding(2, 1, 0, 1) };
                priceRow.Controls.Add(stBadge, 1, 0);
                if (canViewCost)
                {
                    var costTxt = p.WeightedCost is decimal c ? $"{Pick("تكلفة", "Maliyet", "Cost")}: {StoreServices.Money(c, symbol)}" : "";
                    priceRow.Controls.Add(Theme.Label(costTxt, 8f, color: ThemeTokens.TextMuted), 0, 1);
                    var marginTxt = p.MarginPercent is decimal m ? $"{Pick("هامش", "Marj", "Margin")}: {m:N1}%" : "";
                    priceRow.Controls.Add(Theme.Label(marginTxt, 8f, true, Theme.Primary), 1, 1);
                }
                layout.Controls.Add(priceRow, 0, 1);

                var footer = Theme.Flow(reverse: true);
                if (canSell && !p.Archived && p.SalePrice > 0 && p.Balance > 0)
                {
                    var addPos = Button(Pick("أضف للسلة", "Sepete ekle", "Add to cart"), 120, "plus", () =>
                    {
                        _posHistoryTab = false;
                        AddItemToPosCart(p.Id, 1);
                        Display(Page.Pos);
                    }, "primary");
                    addPos.Height = 28;
                    footer.Controls.Add(addPos);
                }
                if (canManageCatalog)
                {
                    var quickEdit = Button(Words.Get("Düzenle"), 76, "", () => { selectedCard = p; EditSelected(); });
                    quickEdit.Height = 28;
                    footer.Controls.Add(quickEdit);
                }
                layout.Controls.Add(footer, 0, 2);
                tile.Controls.Add(layout);

                void SelectThis()
                {
                    selectedCard = p;
                    foreach (var other in cardsHost.Controls.OfType<Card>())
                    {
                        other.AccentBorder = other == tile;
                        other.Invalidate();
                    }
                    SyncButtons();
                }

                tile.Click += (_, _) => SelectThis();
                foreach (Control child in new Control[] { layout, top, pic, info, nm, code, priceRow })
                {
                    child.Click += (_, _) => SelectThis();
                    child.DoubleClick += (_, _) => { SelectThis(); if (canManageCatalog) EditSelected(); };
                }

                cardsHost.Controls.Add(tile);

                if (p.ThumbnailRelativePath is { Length: > 0 } thumb)
                {
                    _ = pic.LoadThumbnailAsync(_services.Images, thumb);
                }
            }

            cardsHost.ResumeLayout(true);
        }

        grid.RowActivated += (_, _) => { if (canManageCatalog) EditSelected(); };
        grid.SelectionChanged += (_, _) => SyncButtons();
        pages.Navigate = n => ReloadAsync(n);
        query.TextChanged += async (_, _) => await ReloadAsync(1, true);
        category.SelectedIndexChanged += async (_, _) => await ReloadAsync();
        stock.SelectedIndexChanged += async (_, _) => { _lowOnly = stock.SelectedIndex == 1; await ReloadAsync(); };
        sort.SelectedIndexChanged += async (_, _) => await ReloadAsync();

        card.Controls.Add(rows);
        BeginInvoke(new Action(async () => { if (_screenGeneration == generation && !IsDisposed) await ReloadAsync(); }));
        return card;
    }

    private Control CategoryList(int generation)
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 42, -100, 46);
        var headingLbl = Theme.Label(Words.Format("Kategoriler ({0})", _categories.Count), 13.5f, true);
        rows.Controls.Add(headingLbl, 0, 0);
        var grid = Table();
        grid.Name = "CategoriesGrid";
        grid.AccessibleName = Words.Get("Kategoriler tablosu");
        Column(grid, "name", Words.Get("KATEGORİ ADI"), 65);
        Column(grid, "products", Words.Get("BAĞLI ÜRÜNLER"), 35, number: true);
        var wrap = WithEmpty(grid, 0, Words.Get("Henüz kategori oluşturulmadı."));
        rows.Controls.Add(wrap, 0, 1);

        var canManage = Permissions.CanManageCatalogAndPrices;
        CategoryDto? Selected() => grid.Selected<CategoryDto>();

        async Task ReloadAsync()
        {
            try
            {
                var list = await _services.Categories.GetAllAsync();
                if (_screenGeneration != generation || IsDisposed || grid.IsDisposed) return;
                headingLbl.Text = Words.Format("Kategoriler ({0})", list.Count);
                grid.LoadRows(list, c => [SampleName(c.Name), (long)c.ProductCount]);
                UpdateEmpty(wrap, grid);
                _categories = list.Select(c => new CategoryView(c.Id, SampleName(c.Name), c.ProductCount)).ToArray();
            }
            catch (Exception ex) { Diagnostics.Write("categories-load", ex); }
        }

        async Task EditAsync()
        {
            if (!canManage || Selected() is not { } current) return;
            using var dlg = new CategoryDialog(_services.Categories, current);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            status.Text = Words.Get("Kategori güncellendi.");
            await ReloadAsync();
        }

        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);
        var edit = Button(Words.Get("Düzenle"), 100, "edit", async () => await EditAsync());
        var delete = Button(Words.Get("Kategoriyi sil"), 122, "", async () =>
        {
            if (!canManage || Selected() is not { } current) return;
            if (current.ProductCount > 0)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("Önce kategoriye bağlı ürünlerin kategorisini değiştirin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!Confirm(this, Words.Get("Kategoriyi sil"), Words.Format("{0} silinsin mi?", current.Name))) return;
            try
            {
                await _services.Categories.DeleteAsync(current.Id);
                status.Text = Words.Get("Kategori silindi.");
                await ReloadAsync();
            }
            catch (RuleException ex) { DevExpress.XtraEditors.XtraMessageBox.Show(this, ex.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception ex) { Diagnostics.Write("category-delete", ex); DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        });
        if (canManage) actions.Controls.AddRange([edit, delete]);
        rows.Controls.Add(actions, 0, 2);
        grid.RowActivated += async (_, _) => { if (canManage) await EditAsync(); };
        grid.SelectionChanged += (_, _) => edit.Enabled = delete.Enabled = canManage && Selected() is not null;
        edit.Enabled = delete.Enabled = false;
        card.Controls.Add(rows);
        BeginInvoke(new Action(async () => await ReloadAsync()));
        return card;
    }
}

internal sealed class CategoryDialog : DevExpress.XtraEditors.XtraForm
{
    public CategoryDialog(ICategoryService categories, CategoryDto? existing)
    {
        var heading = existing is null ? Words.Get("Yeni kategori") : Words.Get("Kategoriyi düzenle");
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
        ClientSize = new Size(460, 248);

        var root = Theme.Layout(1, 4);
        root.Padding = new Padding(22, 18, 22, 16);
        Theme.Columns(root, -100);
        Theme.Rows(root, 72, 64, -100, 46);
        root.Controls.Add(new WorkspaceBanner(heading, Words.Get("Ürünleri aynı stok grubu altında toplayın.")), 0, 0);

        var nameBox = EditDialog.Editor(existing?.Name ?? "", 60);
        nameBox.Name = "CategoryNameInput";
        var field = Theme.Layout(1, 2);
        Theme.Rows(field, 22, -100);
        field.Controls.Add(Theme.Label(Words.Get("Kategori adı"), 9.5f, true), 0, 0);
        nameBox.Dock = DockStyle.Top;
        field.Controls.Add(nameBox, 0, 1);
        root.Controls.Add(field, 0, 1);

        var err = Theme.Label("", 9f, true, Theme.Red);
        err.Dock = DockStyle.Fill;
        err.AutoSize = false;
        root.Controls.Add(err, 0, 2);

        var requestId = Guid.NewGuid();
        var btns = Theme.Flow(reverse: true);
        var save = new StoreCommand(Words.Get("Kaydet"), 120, "check", "primary");
        var cancel = new StoreCommand(Words.Get("Vazgeç"), 96) { DialogResult = DialogResult.Cancel };
        btns.Controls.Add(save);
        btns.Controls.Add(cancel);
        root.Controls.Add(btns, 0, 3);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(root);

        save.Click += async (_, _) =>
        {
            save.Enabled = false;
            err.Text = "";
            try
            {
                await categories.SaveAsync(new SaveCategoryCommand(existing?.Id, nameBox.Text.Trim(), requestId));
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (RuleException ex) { if (!IsDisposed) err.Text = ex.Message; }
            catch (Exception ex) { Diagnostics.Write("category-save", ex); if (!IsDisposed) err.Text = Words.Get("İşlem kaydedilemedi. Biraz sonra tekrar deneyin."); }
            finally { if (!IsDisposed) save.Enabled = true; }
        };
    }
}
