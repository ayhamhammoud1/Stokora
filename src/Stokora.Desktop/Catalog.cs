using Stokora.Core;
using DevExpress.XtraReports.UI;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private void ShowStockReport(IReadOnlyList<ProductView> items)
    {
        if (!Permissions.CanExportReports) throw new UnauthorizedAccessException();
        if (items.Count == 0) throw new RuleException(Words.Get("Bu filtrelerle eşleşen ürün yok."));
        using var document = new InventoryReport(Session.Store.StoreName, items, _store.Today, _isDemo);
        using var preview = new ReportPrintTool(document);
        preview.ShowPreviewDialog();
    }

    private Control Catalog()
    {
        var canManage = Permissions.CanManageCatalogAndPrices;
        var root = PageLayout(87, 49, -100);
        var topAction = canManage
            ? (_categoriesTab
                ? Button(Words.Get("Kategori ekle"), 142, "plus", () => OpenEditor(EditDialog.Category(_store, null), Words.Get("Kategori kaydedildi.")), "primary")
                : Button(Words.Get("Yeni ürün"), 135, "plus", NewProduct, "primary"))
            : null;
        root.Controls.Add(topAction is null
            ? Heading(Words.Get("Ürünler ve Kategoriler"), Words.Get("Kataloğu, stok eşiklerini ve ürün durumlarını yönetin."))
            : Heading(Words.Get("Ürünler ve Kategoriler"), Words.Get("Kataloğu, stok eşiklerini ve ürün durumlarını yönetin."), 270, topAction), 0, 0);
        var tabs = Theme.Flow();
        tabs.Controls.Add(Button(Words.Get("Ürünler"), 109, "box", () => { _categoriesTab = false; Display(Page.Products); },
            _categoriesTab ? "secondary" : "primary"));
        tabs.Controls.Add(Button(Words.Get("Kategoriler"), 125, "stack", () => { _categoriesTab = true; Display(Page.Products); },
            _categoriesTab ? "primary" : "secondary"));
        var tabRow = Theme.Layout(2, 1);
        Theme.Columns(tabRow, -100, 242);
        tabRow.Controls.Add(tabs, 0, 0);
        if (!_categoriesTab && canManage)
        {
            var imports = Theme.Flow(reverse: true);
            imports.Controls.Add(Button(Words.Get("CSV içe aktar"), 134, "file", ImportProducts));
            imports.Controls.Add(Button(Words.Get("Şablon"), 82, "", SaveCatalogTemplate));
            tabRow.Controls.Add(imports, 1, 0);
        }
        root.Controls.Add(tabRow, 0, 1);
        root.Controls.Add(_categoriesTab ? CategoryList() : ProductList(), 0, 2);
        return root;
    }

    private Control ProductList()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 53, -100, 46);
        var filters = Theme.Layout(4, 1);
        Theme.Columns(filters, -100, 170, 165, 106);
        var query = new DevExpress.XtraEditors.SearchControl { Height = 34, Margin = new Padding(0,4,8,0) };
        query.Properties.AutoHeight = false;
        query.Height = 34;
        query.Properties.Appearance.Font = Theme.Font();
        query.Properties.Appearance.BackColor = ThemeTokens.SurfaceSubtle;
        query.Properties.Appearance.ForeColor = Theme.Ink;
        query.Properties.NullValuePrompt = Words.Get("Ürün adı veya SKU ara");
        query.AccessibleName = Words.Get("Ürün adı veya SKU ara");
        query.Dock = DockStyle.Top;
        var all = new CategoryView(0, Words.Get("Tüm kategoriler"), 0);
        var category = EditDialog.Choices(new[] { all }.Concat(_categories));
        category.AccessibleName = Words.Get("Kategori filtresi");
        category.Dock = DockStyle.Top;
        var stock = EditDialog.Choices(new[] { Words.Get("Aktif ürünler"), Words.Get("Düşük stok"), Words.Get("Arşiv"), Words.Get("Tüm durumlar") });
        stock.AccessibleName = Words.Get("Stok durumu filtresi");
        stock.Dock = DockStyle.Top;
        stock.SelectedIndex = _lowOnly ? 1 : 0;
        var count = Theme.Label("", 9, true, Theme.Muted);
        count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        count.Margin = new Padding(0, 8, 0, 0);
        filters.Controls.Add(query, 0, 0);
        filters.Controls.Add(category, 1, 0);
        filters.Controls.Add(stock, 2, 0);
        filters.Controls.Add(count, 3, 0);
        rows.Controls.Add(filters, 0, 0);

        var grid = Table();
        grid.AccessibleName = Words.Get("Ürünler tablosu");
        Column(grid, "name", Words.Get("ÜRÜN ADI"), 27, 115);
        Column(grid, "sku", Words.Get("SKU"), 13, 70);
        Column(grid, "category", Words.Get("KATEGORİ"), 17, 94);
        Column(grid, "balance", Words.Get("STOK"), 10, 58, number: true);
        Column(grid, "limit", Words.Get("ALT SINIR"), 10, 70, number: true);
        Column(grid, "safety", Words.Get("GÜVENLİK"), 10, 75, number: true);
        Column(grid, "status", Words.Get("DURUM"), 14, 86);
        grid.Tint("status", value => value switch
        {
            var status when status == Words.Get("Tükendi") => (Theme.Red, Theme.RedTint),
            var status when status == Words.Get("Düşük stok") => (Theme.Amber, Theme.AmberTint),
            var status when status == Words.Get("Arşiv") => (Theme.Muted, Theme.Canvas),
            _ => (Theme.Teal, Theme.TealTint)
        });
        var table = WithEmpty(grid, 0, Words.Get("Bu filtrelerle eşleşen ürün yok."));
        rows.Controls.Add(table, 0, 1);

        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);
        ProductView? Selected() => grid.Selected<ProductView>();
        var canManageCatalog = Permissions.CanManageCatalogAndPrices;
        var canRecordMoves = Permissions.CanManageInventory || Permissions.CanSellPos || Permissions.CanProcessReturns;
        var canViewMoves = IsPageAllowed(Page.Movements, Permissions);

        void Edit()
        {
            if (canManageCatalog && Selected() is { } item) OpenEditor(EditDialog.Product(_store, _categories, item, _isDemo ? _store.Products().Single(row => row.Id == item.Id).Name : item.Name), Words.Get("Ürün güncellendi."));
        }

        var edit = Button(Words.Get("Düzenle"), 97, "edit", Edit);
        var movement = Button(Words.Get("Hareket ekle"), 129, "plus", () => { if (canRecordMoves && Selected() is { } item) NewMovement(item.Id); });
        var history = Button(Words.Get("Hareketleri gör"), 161, "swap", () =>
        {
            if (!canViewMoves || Selected() is not { } item) return;
            _movementProduct = item.Id;
            Display(Page.Movements);
        });
        var archive = Button(Words.Get("Arşivle / sil"), 136, "", () => Run(() =>
        {
            if (!canManageCatalog || Selected() is not { } item) return;
            if (item.Archived)
            {
                _store.Reactivate(item.Id);
                stock.SelectedIndex = 0;
                _lowOnly = false;
                Display(Page.Products);
                status.Text = Words.Get("Ürün yeniden etkinleştirildi.");
                return;
            }
            var hasMoves = _store.HasMovements(item.Id);
            if (!Confirm(this, hasMoves ? Words.Get("Ürünü arşivle") : Words.Get("Ürünü sil"), hasMoves
                ? Words.Format("{0} arşivlensin mi? Hareket geçmişi korunur.", item.Name)
                : Words.Format("{0} kalıcı olarak silinsin mi?", item.Name))) return;
            var archived = _store.RemoveOrArchive(item.Id);
            Display(Page.Products);
            status.Text = archived ? Words.Get("Ürün arşivlendi.") : Words.Get("Ürün silindi.");
        }));
        if (canManageCatalog) actions.Controls.Add(edit);
        if (canRecordMoves) actions.Controls.Add(movement);
        if (canViewMoves) actions.Controls.Add(history);
        if (canManageCatalog) actions.Controls.Add(archive);
        if (Permissions.CanExportReports)
        {
            var report = Button(UiCopy.Pick("تقرير المخزون", "Stok raporu", "Stock report"), 145, "file", () => Run(() =>
            {
                ShowStockReport(grid.VisibleItems<ProductView>());
            }));
            report.Name = "InventoryReport";
            actions.Controls.Add(report);
        }
        rows.Controls.Add(actions, 0, 2);
        grid.RowActivated += (_, _) => { if (canManageCatalog) Edit(); };
        grid.SelectionChanged += (_, _) => SetActions();
        grid.View.ColumnFilterChanged += (_, _) => count.Text = Words.Format("{0:N0} ürün", grid.View.DataRowCount);
        query.TextChanged += (_, _) => Filter();
        category.SelectedIndexChanged += (_, _) => Filter();
        stock.SelectedIndexChanged += (_, _) => { _lowOnly = stock.SelectedIndex == 1; Filter(); };
        Filter();
        card.Controls.Add(rows);
        return card;

        void Filter()
        {
            var text = query.Text.Trim();
            var categoryId = (category.SelectedItem as CategoryView)?.Id ?? 0;
            var visible = _products.Where(item =>
                (categoryId == 0 || item.CategoryId == categoryId) &&
                (text.Length == 0 || Match(item.Name, text) || Match(item.Sku, text)) &&
                (stock.SelectedIndex switch
                {
                    0 => !item.Archived, 1 => !item.Archived && item.IsLow, 2 => item.Archived, _ => true
                })).ToArray();
            grid.LoadRows(visible, item => [item.Name, item.Sku, item.Category, item.Balance, (long)item.LowLimit,
                    (long)item.SafetyStock, item.Archived ? Words.Get("Arşiv") : item.Balance == 0 ? Words.Get("Tükendi") : item.IsLow ? Words.Get("Düşük stok") : Words.Get("Yeterli")]);
            count.Text = Words.Format("{0:N0} ürün", string.IsNullOrEmpty(grid.View.ActiveFilterString) ? visible.Length : grid.View.DataRowCount);
            UpdateEmpty(table, grid);
            SetActions();
        }

        void SetActions()
        {
            var current = Selected();
            edit.Enabled = archive.Enabled = canManageCatalog && current is not null;
            history.Enabled = canViewMoves && current is not null;
            movement.Enabled = canRecordMoves && current is { Archived: false };
            archive.Text = current is { Archived: true } ? Words.Get("Etkinleştir") : Words.Get("Arşivle / sil");
            archive.AccessibleName = archive.Text;
            archive.Invalidate();
        }
    }

    private Control CategoryList()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 42, -100, 46);
        rows.Controls.Add(SectionTitle(Words.Format("Kategoriler ({0})", _categories.Count)), 0, 0);
        var grid = Table();
        grid.AccessibleName = Words.Get("Kategoriler tablosu");
        Column(grid, "name", Words.Get("KATEGORİ ADI"), 65);
        Column(grid, "products", Words.Get("BAĞLI ÜRÜNLER"), 35, number: true);
        grid.LoadRows(_categories, category => [category.Name, (long)category.ProductCount]);
        rows.Controls.Add(WithEmpty(grid, _categories.Count, Words.Get("Henüz kategori oluşturulmadı.")), 0, 1);
        CategoryView? Selected() => grid.Selected<CategoryView>();
        var canManage = Permissions.CanManageCatalogAndPrices;
        void Edit()
        {
            if (canManage && Selected() is { } current)
                OpenEditor(EditDialog.Category(_store, current, _isDemo ? _store.Categories().Single(row => row.Id == current.Id).Name : current.Name), Words.Get("Kategori güncellendi."));
        }
        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);
        var edit = Button(Words.Get("Düzenle"), 100, "edit", Edit);
        var delete = Button(Words.Get("Kategoriyi sil"), 122, "", () => Run(() =>
        {
            if (!canManage || Selected() is not { } current) return;
            if (current.ProductCount > 0) throw new RuleException(Words.Get("Önce kategoriye bağlı ürünlerin kategorisini değiştirin."));
            if (!Confirm(this, Words.Get("Kategoriyi sil"), Words.Format("{0} silinsin mi?", current.Name))) return;
            _store.DeleteCategory(current.Id);
            Display(Page.Products);
            status.Text = Words.Get("Kategori silindi.");
        }));
        if (canManage) actions.Controls.AddRange([edit, delete]);
        rows.Controls.Add(actions, 0, 2);
        grid.RowActivated += (_, _) => { if (canManage) Edit(); };
        grid.SelectionChanged += (_, _) => edit.Enabled = delete.Enabled = canManage && Selected() is not null;
        edit.Enabled = delete.Enabled = canManage && Selected() is not null;
        card.Controls.Add(rows);
        return card;
    }
}
