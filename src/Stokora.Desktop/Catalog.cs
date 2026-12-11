using Stokora.Core;

namespace Stokora.Desktop;

internal sealed partial class MainForm
{
    private Control Catalog()
    {
        var root = PageLayout(77, 46, -100);
        root.Controls.Add(Heading("Ürünler ve Kategoriler", "Kataloğu, stok eşiklerini ve ürün durumlarını yönetin.",
            270, _categoriesTab
                ? Button("Kategori ekle", 142, "plus", () => OpenEditor(EditDialog.Category(_store, null), "Kategori kaydedildi."), "primary")
                : Button("Yeni ürün", 135, "plus", NewProduct, "primary")), 0, 0);
        var tabs = Theme.Flow();
        tabs.Controls.Add(Button("Ürünler", 109, "box", () => { _categoriesTab = false; Display(Page.Products); },
            _categoriesTab ? "secondary" : "primary"));
        tabs.Controls.Add(Button("Kategoriler", 125, "stack", () => { _categoriesTab = true; Display(Page.Products); },
            _categoriesTab ? "primary" : "secondary"));
        var tabRow = Theme.Layout(2, 1);
        Theme.Columns(tabRow, -100, 242);
        tabRow.Controls.Add(tabs, 0, 0);
        if (!_categoriesTab)
        {
            var imports = Theme.Flow(reverse: true);
            imports.Controls.Add(Button("CSV içe aktar", 134, "file", ImportProducts));
            imports.Controls.Add(Button("Şablon", 82, "", SaveCatalogTemplate));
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
        Theme.Columns(filters, -100, 158, 137, 100);
        var query = EditDialog.TextInput("", 100);
        query.PlaceholderText = "Ürün adı veya SKU ara";
        query.AccessibleName = "Ürün adı veya SKU ara";
        query.Dock = DockStyle.Top;
        var all = new CategoryView(0, "Tüm kategoriler", 0);
        var category = EditDialog.Select(new[] { all }.Concat(_categories));
        category.AccessibleName = "Kategori filtresi";
        category.Dock = DockStyle.Top;
        var stock = EditDialog.Select(new[] { "Aktif ürünler", "Düşük stok", "Arşiv", "Tüm durumlar" });
        stock.AccessibleName = "Stok durumu filtresi";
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
        grid.AccessibleName = "Ürünler tablosu";
        Column(grid, "name", "ÜRÜN ADI", 27, 115);
        Column(grid, "sku", "SKU", 13, 70);
        Column(grid, "category", "KATEGORİ", 17, 94);
        Column(grid, "balance", "STOK", 10, 58, number: true);
        Column(grid, "limit", "ALT SINIR", 10, 70, number: true);
        Column(grid, "safety", "GÜVENLİK", 10, 75, number: true);
        Column(grid, "status", "DURUM", 14, 86);
        Pill(grid, "status", value => value switch
        {
            "Tükendi" => (Theme.Red, Theme.RedTint),
            "Düşük stok" => (Theme.Amber, Theme.AmberTint),
            "Arşiv" => (Theme.Muted, Theme.Canvas),
            _ => (Theme.Teal, Theme.TealTint)
        });
        var table = WithEmpty(grid, 0, "Bu filtrelerle eşleşen ürün yok.");
        rows.Controls.Add(table, 0, 1);

        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);
        ProductView? Selected() => grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as ProductView : null;
        void Edit()
        {
            if (Selected() is { } item) OpenEditor(EditDialog.Product(_store, _categories, item), "Ürün güncellendi.");
        }

        var edit = Button("Düzenle", 97, "edit", Edit);
        var movement = Button("Hareket ekle", 129, "plus", () => { if (Selected() is { } item) NewMovement(item.Id); });
        var history = Button("Hareketleri gör", 135, "swap", () =>
        {
            if (Selected() is not { } item) return;
            _movementProduct = item.Id;
            Display(Page.Movements);
        });
        var archive = Button("Arşivle / sil", 114, "", () => Run(() =>
        {
            if (Selected() is not { } item) return;
            if (item.Archived)
            {
                _store.Reactivate(item.Id);
                stock.SelectedIndex = 0;
                _lowOnly = false;
                Display(Page.Products);
                status.Text = "Ürün yeniden etkinleştirildi.";
                return;
            }
            var hasMoves = _store.HasMovements(item.Id);
            if (!Confirm(this, hasMoves ? "Ürünü arşivle" : "Ürünü sil", hasMoves
                ? $"{item.Name} arşivlensin mi? Hareket geçmişi korunur."
                : $"{item.Name} kalıcı olarak silinsin mi?")) return;
            var archived = _store.RemoveOrArchive(item.Id);
            Display(Page.Products);
            status.Text = archived ? "Ürün arşivlendi." : "Ürün silindi.";
        }));
        actions.Controls.AddRange([edit, movement, history, archive]);
        rows.Controls.Add(actions, 0, 2);
        grid.CellDoubleClick += (_, args) => { if (args.RowIndex >= 0) Edit(); };
        grid.SelectionChanged += (_, _) => SetActions();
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
            grid.Rows.Clear();
            foreach (var item in visible)
                grid.Rows[grid.Rows.Add(item.Name, item.Sku, item.Category, item.Balance, (long)item.LowLimit,
                    (long)item.SafetyStock, item.Archived ? "Arşiv" : item.Balance == 0 ? "Tükendi" : item.IsLow ? "Düşük stok" : "Yeterli")].Tag = item;
            count.Text = $"{visible.Length:N0} ürün";
            UpdateEmpty(table, grid);
            if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
            SetActions();
        }

        void SetActions()
        {
            var current = Selected();
            edit.Enabled = history.Enabled = archive.Enabled = current is not null;
            movement.Enabled = current is { Archived: false };
            archive.Text = current is { Archived: true } ? "Etkinleştir" : "Arşivle / sil";
            archive.AccessibleName = archive.Text;
            archive.Invalidate();
        }
    }

    private Control CategoryList()
    {
        var card = new Card();
        var rows = Theme.Layout(1, 3);
        Theme.Rows(rows, 42, -100, 46);
        rows.Controls.Add(SectionTitle($"Kategoriler ({_categories.Count})"), 0, 0);
        var grid = Table();
        grid.AccessibleName = "Kategoriler tablosu";
        Column(grid, "name", "KATEGORİ ADI", 65);
        Column(grid, "products", "BAĞLI ÜRÜNLER", 35, number: true);
        foreach (var category in _categories)
            grid.Rows[grid.Rows.Add(category.Name, (long)category.ProductCount)].Tag = category;
        rows.Controls.Add(WithEmpty(grid, _categories.Count, "Henüz kategori oluşturulmadı."), 0, 1);
        CategoryView? Selected() => grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as CategoryView : null;
        void Edit()
        {
            if (Selected() is { } current)
                OpenEditor(EditDialog.Category(_store, current), "Kategori güncellendi.");
        }
        var actions = Theme.Flow();
        actions.Padding = new Padding(0, 8, 0, 0);
        var edit = Button("Düzenle", 100, "edit", Edit);
        var delete = Button("Kategoriyi sil", 122, "", () => Run(() =>
        {
            if (Selected() is not { } current) return;
            if (current.ProductCount > 0) throw new RuleException("Önce kategoriye bağlı ürünlerin kategorisini değiştirin.");
            if (!Confirm(this, "Kategoriyi sil", $"{current.Name} silinsin mi?")) return;
            _store.DeleteCategory(current.Id);
            Display(Page.Products);
            status.Text = "Kategori silindi.";
        }));
        actions.Controls.AddRange([edit, delete]);
        rows.Controls.Add(actions, 0, 2);
        grid.CellDoubleClick += (_, args) => { if (args.RowIndex >= 0) Edit(); };
        grid.SelectionChanged += (_, _) => edit.Enabled = delete.Enabled = Selected() is not null;
        if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
        edit.Enabled = delete.Enabled = Selected() is not null;
        card.Controls.Add(rows);
        return card;
    }
}
