using System.Globalization;
using System.Text;
using Stokora.Core;
using Stokora.Data;

namespace Stokora.Desktop;

internal sealed partial class MainForm : Form
{
    private enum Page { Overview, Products, Movements, Forecast }
    private readonly string _folder;
    private readonly Dictionary<Page, ActionButton> _navigation = [];
    private InventoryStore _store = null!;
    private bool _isDemo;
    private Page _page;
    private Label _breadcrumb = null!;
    private Panel _modeHolder = null!;
    private ActionButton _switchMode = null!;
    private int _screenGeneration;
    private bool _lowOnly;
    private int? _movementProduct;
    private int? _lastForecastProduct;
    private bool _askAssistant;
    private bool _categoriesTab;
    private int _activityDays = 7;
    private IReadOnlyList<ProductView> _products = [];
    private IReadOnlyList<CategoryView> _categories = [];
    private UserControl? _currentScreen;
    private static CultureInfo Locale => CultureInfo.CurrentCulture;
    private readonly StoreAccount? _account;
    internal bool ReturnToLogin { get; private set; }

    public MainForm() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Stokora"), true, initializeStore: false) { }

    internal MainForm(string folder, bool demo, bool initializeStore = true, StoreAccount? account = null)
    {
        _folder = folder;
        _account = account;
        RightToLeft = Appearance.Direction;
        RightToLeftLayout = Appearance.Arabic;
        InitializeComponent();
        if (initializeStore) Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BuildShell();
        if (initializeStore)
        {
            OpenWorkspace(demo);
            Display(Page.Overview);
        }
    }

    private void BuildShell()
    {
        var nav = Theme.Layout(1, 10);
        nav.Padding = new Padding(16, 8, 16, 14);
        Theme.Rows(nav, 94, 25, 47, 47, 47, 47, -100, 43, 43, 43);
        nav.Controls.Add(BuildBrand(), 0, 0);
        var section = Theme.Label(Words.Get("ÇALIŞMA ALANI"), 8.5f, true, Theme.NightMuted);
        section.Margin = new Padding(13, 0, 0, 0);
        nav.Controls.Add(section, 0, 1);
        (Page Page, string Icon)[] menu =
        [
            (Page.Overview, "home"), (Page.Products, "box"), (Page.Movements, "swap"), (Page.Forecast, "spark")
        ];
        for (var index = 0; index < menu.Length; index++)
        {
            var item = menu[index];
            var button = new ActionButton(PageTitle(item.Page), 180, item.Icon, "nav")
            {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 5)
            };
            button.Click += (_, _) =>
            {
                _lowOnly = false;
                _movementProduct = null;
                _categoriesTab = false;
                Display(item.Page);
            };
            _navigation.Add(item.Page, button);
            nav.Controls.Add(button, 0, index + 2);
        }
        var backup = new ActionButton(Words.Get("Verileri yedekle"), 178, "disk", "nav")
        { Dock = DockStyle.Top, Height = 40, Margin = Padding.Empty };
        backup.Click += (_, _) => Backup();
        nav.Controls.Add(Appearance.Picker(_folder, RefreshAppearance), 0, 7);
        nav.Controls.Add(backup, 0, 8);
        var signOut = Button(Words.Get(_account is null ? "Giriş yap" : "Oturumu kapat"), 178, "right", ReturnToWelcome, "nav");
        signOut.Dock = DockStyle.Fill;
        nav.Controls.Add(signOut, 0, 9);
        sidebar.Controls.Add(nav);

        var bar = Theme.Layout(4, 1);
        bar.Padding = new Padding(28, 0, 25, 0);
        Theme.Columns(bar, -100, 126, 174, 40);
        _breadcrumb = Theme.Label("", 10, true, Theme.Muted);
        _breadcrumb.Anchor = AnchorStyles.Left;
        _breadcrumb.Dock = DockStyle.Fill;
        _breadcrumb.TextAlign = ContentAlignment.MiddleLeft;
        bar.Controls.Add(_breadcrumb, 0, 0);
        _modeHolder = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 15, 10, 15), BackColor = Theme.Surface };
        bar.Controls.Add(_modeHolder, 1, 0);
        _switchMode = new ActionButton(Words.Get("Mağazaya geç"), 160, "swap") { Anchor = AnchorStyles.None };
        _switchMode.Click += (_, _) => Run(() =>
        {
            if (_isDemo && _account is null) { ReturnToWelcome(); return; }
            var destination = _isDemo ? Words.Get("Mağaza verileriniz") : Words.Get("Sentetik demo verileri");
            if (MessageBox.Show(Words.Format("{0} açılacak. Veriler ayrı dosyalarda saklanır.", destination), Words.Get("Çalışma alanını değiştir"),
                MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            OpenWorkspace(!_isDemo);
            _lowOnly = false;
            _movementProduct = null;
            _categoriesTab = false;
            _lastForecastProduct = null;
            Display(Page.Overview);
        });
        bar.Controls.Add(_switchMode, 2, 0);
        var refresh = new ActionButton("⟳", 36, kind: "secondary") { Anchor = AnchorStyles.None, AccessibleName = Words.Get("Yenile") };
        refresh.Click += (_, _) => Display(_page);
        bar.Controls.Add(refresh, 3, 0);
        toolbar.Controls.Add(bar);
    }

    private void ReturnToWelcome()
    {
        ReturnToLogin = true;
        Close();
    }

    private void RefreshAppearance()
    {
        SuspendLayout();
        ClearControls(sidebar);
        ClearControls(toolbar);
        _navigation.Clear();
        RightToLeft = Appearance.Direction;
        RightToLeftLayout = Appearance.Arabic;
        Text = Words.Get("Stokora | Envanter Yönetimi");
        BackColor = content.BackColor = Theme.Canvas;
        toolbar.BackColor = Theme.Surface;
        status.ForeColor = Theme.Muted;
        BuildShell();
        SetModeLabel(_isDemo);
        Display(_page);
        ResumeLayout(true);
    }

    private static Control BuildBrand()
    {
        var brand = Theme.Layout(2, 2);
        brand.Padding = new Padding(4, 12, 0, 23);
        Theme.Columns(brand, 52, -100);
        Theme.Rows(brand, 38, 21);
        var mark = new BrandMark { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 10, 6) };
        brand.Controls.Add(mark, 0, 0);
        brand.SetRowSpan(mark, 2);
        brand.Controls.Add(Theme.Label(Words.Get("Stokora"), 21, true, Color.White), 1, 0);
        brand.Controls.Add(Theme.Label(Words.Get("Envanter Yönetimi"), 9, false, Theme.NightMuted), 1, 1);
        return brand;
    }

    private string SampleName(string raw)
    {
        if (!_isDemo) return raw;
        var key = "Sample." + raw;
        var translated = Words.Get(key);
        return translated == key ? raw : translated;
    }

    private string DisplayNote(MovementView entry) =>
        (_isDemo && entry.Note is "Sentetik demo açılışı" or "Demo tedarik girişi" or "Demo günlük satışı" or "Demo mağaza satışı") ||
        (entry.Kind == MovementKind.Opening && entry.Note is "Ürün açılış stoku" or "CSV açılış stoku")
            ? Words.Get(entry.Note) : entry.Note;

    private void OpenWorkspace(bool demo)
    {
        var candidate = new InventoryStore(Path.Combine(_folder, demo ? "demo.db" : _account?.StoreFile ?? throw new InvalidOperationException("A store account is required.")));
        candidate.Initialize(demo);
        _store = candidate;
        _isDemo = demo;
        SetModeLabel(demo);
    }

    private void SetModeLabel(bool demo)
    {
        ClearControls(_modeHolder);
        _modeHolder.Controls.Add(new Badge(demo ? Words.Get("DEMO VERİSİ") : Words.Get("MAĞAZA VERİSİ"),
            demo ? Theme.Primary : Theme.Teal, demo ? Theme.VioletTint : Theme.TealTint) { Dock = DockStyle.Fill });
        _switchMode.Text = demo ? Words.Get("Mağazaya geç") : Words.Get("Demoya geç");
        _switchMode.AccessibleName = _switchMode.Text;
    }

    private void Display(Page page)
    {
        _page = page;
        var generation = ++_screenGeneration;
        foreach (var (key, item) in _navigation)
        {
            item.Selected = key == page;
            item.Invalidate();
        }
        _breadcrumb.Text = Words.Get("Çalışma alanı   /   ") + PageTitle(page);
        status.Text = _isDemo
            ? Words.Get("Sentetik demo verisi   •   Yerel veritabanı")
            : Words.Get("Mağaza çalışma alanı   •   Yerel veritabanı");
        _currentScreen?.Dispose();
        _currentScreen = new UserControl
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Canvas,
            AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi
        };
        try
        {
            _products = _store.Products().Select(item => _isDemo
                ? item with { Name = SampleName(item.Name), Category = SampleName(item.Category) } : item).ToArray();
            _categories = _store.Categories().Select(item => _isDemo ? item with { Name = SampleName(item.Name) } : item).ToArray();
            _currentScreen.Controls.Add(page switch
            {
                Page.Overview => Overview(),
                Page.Products => Catalog(),
                Page.Movements => Movements(),
                Page.Forecast => Forecast(generation),
                _ => throw new ArgumentOutOfRangeException(nameof(page))
            });
        }
        catch (Exception exception)
        {
            Diagnostics.Write("screen", exception);
            var panel = Theme.Layout(1, 2);
            panel.Padding = new Padding(29, 24, 29, 22);
            Theme.Rows(panel, 44, 45);
            panel.Controls.Add(Theme.Label(Words.Get("Veriler yüklenemedi."), 13, true, Theme.Red), 0, 0);
            var retry = new ActionButton(Words.Get("Tekrar dene"), 120, "refresh");
            retry.Click += (_, _) => Display(page);
            panel.Controls.Add(retry, 0, 1);
            _currentScreen.Controls.Add(panel);
        }
        content.Controls.Add(_currentScreen);
    }

    private static string PageTitle(Page page) => page switch
    {
        Page.Overview => Words.Get("Genel Bakış"), Page.Products => Words.Get("Ürünler ve Kategoriler"),
        Page.Movements => Words.Get("Stok Hareketleri"), Page.Forecast => Words.Get("Talep Tahmini"),
        _ => throw new ArgumentOutOfRangeException(nameof(page))
    };

    private static TableLayoutPanel PageLayout(params int[] rows)
    {
        var root = Theme.Layout(1, rows.Length);
        root.Padding = new Padding(27, 17, 26, 2);
        Theme.Rows(root, rows);
        Theme.Columns(root, -100);
        return root;
    }

    private static Control Heading(string title, string subtitle, int actionsWidth = 1, params Control[] actions)
    {
        var group = Theme.Layout(2, 1);
        Theme.Columns(group, -100, actionsWidth);
        var text = Theme.Layout(1, 2);
        Theme.Rows(text, 51, -100);
        text.Controls.Add(Theme.Label(title, 24, true), 0, 0);
        text.Controls.Add(Theme.Label(subtitle, 10, false, Theme.Muted), 0, 1);
        group.Controls.Add(text, 0, 0);
        var buttons = Theme.Flow(reverse: true);
        buttons.Padding = new Padding(0, 12, 0, 0);
        foreach (var item in actions) buttons.Controls.Add(item);
        group.Controls.Add(buttons, 1, 0);
        return group;
    }

    private static ActionButton Button(string title, int width, string icon, Action action, string kind = "secondary")
    {
        var button = new ActionButton(title, width, icon, kind);
        button.Click += (_, _) => action();
        return button;
    }

    private void Run(Action action, bool refresh = false, string? success = null)
    {
        try
        {
            action();
            if (refresh) Display(_page);
            if (success is not null) status.Text = success;
        }
        catch (RuleException exception)
        {
            MessageBox.Show(this, exception.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("operation", exception);
            MessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenEditor(EditDialog dialog, string message)
    {
        using (dialog)
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
        }
        Display(_page);
        status.Text = message;
    }

    private void NewProduct() => Run(() =>
    {
        if (_categories.Count == 0)
        {
            using var category = EditDialog.Category(_store, null);
            if (category.ShowDialog(this) != DialogResult.OK) return;
            _categories = _store.Categories().Select(item => _isDemo ? item with { Name = SampleName(item.Name) } : item).ToArray();
        }
        OpenEditor(EditDialog.Product(_store, _categories, null), Words.Get("Yeni ürün kaydedildi."));
    });

    private void NewMovement(int? product = null, MovementKind? preferred = null) => Run(() =>
    {
        if (!_products.Any(item => !item.Archived)) throw new RuleException(Words.Get("Önce etkin bir ürün oluşturun."));
        OpenEditor(EditDialog.Movement(_store, _products, product, preferred), Words.Get("Hareket kaydedildi. Stok güncellendi."));
    });

    private void Backup()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = Words.Get("SQLite veritabanı (*.db)|*.db"), AddExtension = true, OverwritePrompt = false,
            FileName = $"stokora-{(_isDemo ? "demo" : "magaza")}-{DateTime.Now:yyyy-MM-dd-HHmmss}.db"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Run(() => _store.Backup(dialog.FileName), success: Words.Get("Yedek dosyası oluşturuldu ve bütünlüğü doğrulandı."));
    }

    private static bool Confirm(IWin32Window owner, string title, string message) =>
        MessageBox.Show(owner, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            == DialogResult.Yes;

    private static bool Match(string source, string query) => Locale.CompareInfo.IndexOf(source, query,
        CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0 ||
        source.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static void ClearControls(Control parent)
    {
        foreach (var child in parent.Controls.Cast<Control>().ToArray()) child.Dispose();
    }

    private static string Qty(long value) => value.ToString("N0", Locale);

    private sealed class BrandMark : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Night);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var dimension = Math.Min(Width, Height);
            Theme.Fill(g, new Rectangle(0, (Height - dimension) / 2, dimension, dimension), 10 * DeviceDpi / 96f, Theme.Primary);
            Theme.Glyph(g, "box", dimension * .22f, (Height - dimension * .56f) / 2, dimension * .56f, Color.White);
        }
    }
}
