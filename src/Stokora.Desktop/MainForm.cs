using System.Globalization;
using DevExpress.XtraEditors;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal sealed partial class MainForm : XtraForm
{
    private enum Page { Overview, Products, Pos, Returns, Customers, Movements, Forecast, Purchases, Reports, Finance, Settings }

    private readonly string _folder;
    private readonly AuthSessionService _authSession;
    private readonly Func<UserSessionDto, InventoryStore> _openStore;
    private readonly Dictionary<Page, ActionButton> _navigation = [];
    private readonly ToolTip _sidebarTips = new();
    private InventoryStore _store = null!;
    private StoreServices _services = null!;
    private StoreSettingsDto? _storeSettings;
    private Page _page;
    private Label _breadcrumb = null!;
    private bool _sidebarCollapsed;
    private bool _sessionBusy;
    private int _screenGeneration;
    private bool _lowOnly;
    private int? _movementProduct;
    private int? _lastForecastProduct;
    private bool _askAssistant;
    private bool _advisorForecastTab;
    private bool _categoriesTab;
    private bool _catalogCardsView = true;
    private bool _posHistoryTab;
    private bool _purchasesOrdersTab = true;
    private bool _settingsStaffTab;
    private ChartRange _dashboardRange = ChartRange.Daily;
    private IReadOnlyList<ProductView> _products = [];
    private IReadOnlyList<CategoryView> _categories = [];
    private UserControl? _currentScreen;
    private Action? _focusBarcodeAction;

    private static CultureInfo Locale => CultureInfo.CurrentCulture;
    private UserSessionDto Session => _authSession.CurrentSession ?? throw new InvalidOperationException("Session is not initialized.");
    private StoreSettingsDto CurrentStore => _storeSettings ?? Session.Store;
    private PermissionSet Permissions => Session.Permissions;
    private bool _isDemo => _authSession.CurrentSession?.IsDemo ?? false;

    internal bool ReturnToLogin { get; private set; }

    // Keep the welcome window active while the first dashboard frame is prepared.
    protected override bool ShowWithoutActivation => Opacity == 0;

    public MainForm() : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stokora"),
        new AuthSessionService(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stokora")),
        _ => throw new InvalidOperationException(),
        initializeStore: false)
    { }

    internal MainForm(
        string folder,
        AuthSessionService authSession,
        Func<UserSessionDto, InventoryStore> openStore,
        bool initializeStore = true)
    {
        _folder = folder;
        _authSession = authSession;
        _openStore = openStore;
        InitializeComponent();
        // Mirror the layout, never the top-level HWND. Changing Form.RightToLeftLayout
        // at runtime destroys the window and recreates every native child handle.
        _shellRoot.RightToLeft = Desktop.Appearance.Direction;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2 && _page == Page.Pos && _focusBarcodeAction is not null)
            {
                e.Handled = true;
                _focusBarcodeAction();
            }
        };
        if (initializeStore)
        {
            var windowIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Icon = windowIcon;
            // Close followed by Dispose can run cleanup twice. Form.Icon can then
            // return WinForms' shared default, which the application does not own.
            Disposed += (_, _) => windowIcon?.Dispose();
            _store = _openStore(Session);
            _services = StoreServices.Create(_authSession);
            LoadCurrentStoreSettingsSafe();
            var area = Screen.FromControl(this).WorkingArea;
            if (Height > area.Height || Width > area.Width) WindowState = FormWindowState.Maximized;
            BuildShell();
            Display(Page.Overview);
        }
        else
        {
            BuildShellForDesigner();
        }
    }

    private void BuildShellForDesigner()
    {
        var placeholder = Theme.Layout(1, 1);
        placeholder.Controls.Add(Theme.Label("Stokora", 18, true, Color.White), 0, 0);
        sidebar.Controls.Add(placeholder);
    }

    private void BuildShell()
    {
        var session = Session;
        var permissions = session.Permissions;
        var collapsed = _sidebarCollapsed;
        var padH = collapsed ? 11 : 14;
        Theme.Columns(_shellRoot, collapsed ? ThemeTokens.SidebarCollapsedWidth : ThemeTokens.SidebarExpandedWidth, -100);
        sidebar.BackColor = ThemeTokens.SidebarBg;
        toolbar.BackColor = ThemeTokens.Surface;
        content.BackColor = ThemeTokens.Canvas;
        status.ForeColor = ThemeTokens.TextMuted;

        var menu = GetVisibleMenuItems(permissions);
        var nav = Theme.Layout(1, menu.Count + 6);
        nav.BackColor = ThemeTokens.SidebarBg;
        nav.Padding = new Padding(padH, 10, padH, 12);
        var navRowHeight = menu.Count >= 10 ? 36 : menu.Count > 8 ? 40 : 44;
        var rowHeights = new List<int> { 76, collapsed ? 8 : 26 };
        for (var i = 0; i < menu.Count; i++) rowHeights.Add(navRowHeight);
        rowHeights.Add(-100); // spacer
        rowHeights.Add(permissions.CanBackupAndRestore ? 38 : 0);
        rowHeights.Add(40); // switch workspace / demo
        rowHeights.Add(38); // sign out
        Theme.Rows(nav, [.. rowHeights]);

        nav.Controls.Add(BuildBrand(collapsed), 0, 0);
        if (!collapsed)
        {
            var section = Theme.Label(UiCopy.NavGroupOperations, 8f, true, ThemeTokens.SidebarMuted);
            section.Margin = new Padding(10, 4, 0, 0);
            nav.Controls.Add(section, 0, 1);
        }

        for (var i = 0; i < menu.Count; i++)
        {
            var item = menu[i];
            var btn = new ActionButton(item.Title, collapsed ? 46 : 204, item.Icon, "nav")
            {
                Compact = collapsed,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 3)
            };
            _sidebarTips.SetToolTip(btn, PageTitle(item.Page));
            btn.Click += (_, _) =>
            {
                _lowOnly = false;
                _movementProduct = null;
                _categoriesTab = false;
                Display(item.Page);
            };
            _navigation.Add(item.Page, btn);
            nav.Controls.Add(btn, 0, i + 2);
        }

        var footerStart = menu.Count + 3;
        if (permissions.CanBackupAndRestore)
        {
            var backup = new ActionButton(Words.Get("Verileri yedekle"), collapsed ? 46 : 204, "disk", "nav")
            {
                Compact = collapsed,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 4)
            };
            if (collapsed) _sidebarTips.SetToolTip(backup, Words.Get("Verileri yedekle"));
            backup.Click += (_, _) => Backup();
            nav.Controls.Add(backup, 0, footerStart);
        }

        var switchLabel = session.IsDemo ? Words.Get("Mağazaya geç") : Words.Get("Demoya geç");
        var switchBtn = new ActionButton(switchLabel, collapsed ? 46 : 204, "swap", "nav")
        {
            Compact = collapsed,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 4)
        };
        if (collapsed) _sidebarTips.SetToolTip(switchBtn, switchLabel);
        switchBtn.Click += async (_, _) => await SwitchWorkspaceModeAsync();
        nav.Controls.Add(switchBtn, 0, footerStart + 1);

        var signOutLabel = Words.Get(session.IsDemo ? "Giriş yap" : "Oturumu kapat");
        var signOut = new ActionButton(signOutLabel, collapsed ? 46 : 204, "logout", "nav")
        {
            Name = "SessionSignOut",
            Compact = collapsed,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };
        if (collapsed) _sidebarTips.SetToolTip(signOut, signOutLabel);
        signOut.Click += async (_, _) => await SignOutAndReturnAsync();
        nav.Controls.Add(signOut, 0, footerStart + 2);
        sidebar.Controls.Add(nav);

        // Top Bar (Breadcrumb + Store/Role Pill + Demo-Only Role Switcher + Theme/Language Pill + Refresh)
        var showDemoRoles = session.IsDemo;
        var bar = Theme.Layout(4, 1);
        bar.Padding = new Padding(18, 0, 18, 0);
        if (showDemoRoles)
            Theme.Columns(bar, -100, 444, 222, 42);
        else
            Theme.Columns(bar, -100, 195, 222, 42);

        _breadcrumb = Theme.Label("", 13f, true, ThemeTokens.TextPrimary);
        _breadcrumb.Anchor = AnchorStyles.Left;
        _breadcrumb.Dock = DockStyle.Fill;
        _breadcrumb.TextAlign = ContentAlignment.MiddleLeft;
        bar.Controls.Add(_breadcrumb, 0, 0);

        var nextCol = 1;
        if (showDemoRoles)
        {
            bar.Controls.Add(BuildDemoRoleSwitcher(session), nextCol++, 0);
        }

        else
        {
            var roleText = $"{CurrentStore.StoreName} • {UiCopy.RoleLabel(session.Role)}";
            var roleBadge = new Badge(roleText,
                session.IsDemo ? ThemeTokens.Accent : ThemeTokens.Emerald,
                session.IsDemo ? ThemeTokens.AccentSoft : ThemeTokens.EmeraldSoft)
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 15, 8, 15),
                AccessibleName = roleText
            };
            bar.Controls.Add(roleBadge, nextCol++, 0);
        }

        bar.Controls.Add(Desktop.Appearance.CreateTopBarControls(_folder, RefreshAppearance), nextCol++, 0);

        var refresh = new ActionButton("", 34, "refresh", "secondary")
        {
            Dock = DockStyle.Fill,
            Height = 32,
            Margin = new Padding(6, 12, 0, 12),
            AccessibleName = Words.Get("Yenile")
        };
        _sidebarTips.SetToolTip(refresh, Words.Get("Yenile"));
        refresh.Click += (_, _) => Display(_page);
        bar.Controls.Add(refresh, nextCol, 0);
        toolbar.Controls.Add(bar);
    }

    private Control BuildBrand(bool collapsed)
    {
        var collapseIcon = collapsed ? (Desktop.Appearance.Arabic ? "collapse" : "expand") : (Desktop.Appearance.Arabic ? "expand" : "collapse");
        var toggleTip = collapsed ? UiCopy.ExpandSidebar : UiCopy.CollapseSidebar;
        if (collapsed)
        {
            var stack = Theme.Layout(1, 2);
            Theme.Rows(stack, 38, 32);
            var mark = new BrandMark { Dock = DockStyle.Fill, Margin = new Padding(6, 2, 6, 4) };
            var toggle = new ActionButton("", 34, collapseIcon, "nav")
            {
                Compact = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(6, 2, 6, 0),
                AccessibleName = toggleTip
            };
            _sidebarTips.SetToolTip(toggle, toggleTip);
            toggle.Name = "ToggleSidebar";
            toggle.Click += (_, _) => ToggleSidebar();
            stack.Controls.Add(mark, 0, 0);
            stack.Controls.Add(toggle, 0, 1);
            return stack;
        }

        var brand = Theme.Layout(3, 2);
        brand.Padding = new Padding(2, 6, 2, 8);
        Theme.Columns(brand, 44, -100, 32);
        Theme.Rows(brand, 38, 22);
        var emblem = new BrandMark { Dock = DockStyle.Fill, Margin = new Padding(0, 5, 8, 5) };
        brand.Controls.Add(emblem, 0, 0);
        brand.SetRowSpan(emblem, 2);
        brand.Controls.Add(Theme.Label(Words.Get("Stokora"), 16f, true, Color.White), 1, 0);
        brand.Controls.Add(Theme.Label(Words.Get("Envanter Yönetimi"), 8.5f, false, ThemeTokens.SidebarMuted), 1, 1);
        var collapseBtn = new ActionButton("", 30, collapseIcon, "nav")
        {
            Compact = true,
            Dock = DockStyle.Fill,
            Height = 30,
            Margin = new Padding(0, 6, 0, 6),
            AccessibleName = toggleTip
        };
        _sidebarTips.SetToolTip(collapseBtn, toggleTip);
        collapseBtn.Name = "ToggleSidebar";
        collapseBtn.Click += (_, _) => ToggleSidebar();
        brand.Controls.Add(collapseBtn, 2, 0);
        brand.SetRowSpan(collapseBtn, 2);
        return brand;
    }

    private Control BuildDemoRoleSwitcher(UserSessionDto session)
    {
        var wrap = Theme.Layout(5, 1);
        wrap.Margin = new Padding(4, 11, 4, 11);
        Theme.Columns(wrap, 80, -22, -24, -22, -32);
        var caption = Theme.Label(UiCopy.RoleBannerLabel, 8.25f, true, ThemeTokens.TextMuted);
        caption.Dock = DockStyle.Fill;
        caption.AutoSize = false;
        caption.TextAlign = ContentAlignment.MiddleLeft;
        _sidebarTips.SetToolTip(caption, UiCopy.DemoRoleBannerHint);
        wrap.Controls.Add(caption, 0, 0);

        EmployeeRole[] roles = [EmployeeRole.Owner, EmployeeRole.Manager, EmployeeRole.Cashier, EmployeeRole.InventoryClerk];
        for (var i = 0; i < roles.Length; i++)
        {
            var role = roles[i];
            var title = role switch
            {
                EmployeeRole.Manager => UiCopy.Pick("المدير", "Müdür", "Manager"),
                EmployeeRole.InventoryClerk => UiCopy.Pick("أمين المخزون", "Stokçu", "Stock clerk"),
                _ => UiCopy.RoleLabel(role)
            };
            var btn = new ActionButton(title, 70, kind: "seg")
            {
                Name = "DemoRole_" + role,
                Selected = session.Role == role,
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(2, 0, 2, 0),
                Font = Typography.Get(8f, true),
                AccessibleName = title
            };
            _sidebarTips.SetToolTip(btn, UiCopy.RoleLabel(role) + " · " + UiCopy.DemoRoleBannerHint);
            btn.Click += async (_, _) => await SwitchDemoRoleAsync(role);
            wrap.Controls.Add(btn, i + 1, 0);
        }
        return wrap;
    }

    private static List<(Page Page, string Title, string Icon)> GetVisibleMenuItems(PermissionSet permissions)
    {
        var items = new List<(Page, string, string)>
        {
            (Page.Overview, PageTitle(Page.Overview), "home"),
            (Page.Products, UiCopy.Pick("الأصناف والفئات", "Ürünler", "Products"), "box")
        };
        if (permissions.CanSellPos)
            items.Add((Page.Pos, PageTitle(Page.Pos), "pos"));
        if (permissions.CanProcessReturns)
            items.Add((Page.Returns, PageTitle(Page.Returns), "returns"));
        if (permissions.CanManagePayments || permissions.CanViewFinancialReports || permissions.CanSellPos)
            items.Add((Page.Customers, PageTitle(Page.Customers), "users"));
        if (permissions.CanManageInventory || permissions.CanSellPos || permissions.CanProcessReturns)
            items.Add((Page.Movements, PageTitle(Page.Movements), "swap"));
        items.Add((Page.Forecast, PageTitle(Page.Forecast), "spark"));
        if (permissions.CanManagePurchasesAndSuppliers && permissions.CanViewCostAndProfit)
            items.Add((Page.Purchases, PageTitle(Page.Purchases), "truck"));
        if (CanViewInventoryReports(permissions))
            items.Add((Page.Reports, PageTitle(Page.Reports), "file"));
        if (CanViewFinancialReportsSection(permissions))
            items.Add((Page.Finance, PageTitle(Page.Finance), "wallet"));
        if (permissions.CanManageEmployees || permissions.CanManageStoreSettings || permissions.CanBackupAndRestore)
            items.Add((Page.Settings, PageTitle(Page.Settings), "settings"));
        return items;
    }

    private static bool CanViewInventoryReports(PermissionSet p) => p.CanManageInventory || p.CanViewFinancialReports;

    private static bool CanViewFinancialReportsSection(PermissionSet p) => p.CanViewFinancialReports && p.CanViewCostAndProfit;

    private static bool IsPageAllowed(Page page, PermissionSet p) => page switch
    {
        Page.Overview or Page.Products or Page.Forecast => true,
        Page.Pos => p.CanSellPos,
        Page.Returns => p.CanProcessReturns,
        Page.Customers => p.CanManagePayments || p.CanViewFinancialReports || p.CanSellPos,
        Page.Movements => p.CanManageInventory || p.CanSellPos || p.CanProcessReturns,
        Page.Purchases => p.CanManagePurchasesAndSuppliers && p.CanViewCostAndProfit,
        Page.Reports => CanViewInventoryReports(p),
        Page.Finance => CanViewFinancialReportsSection(p),
        Page.Settings => p.CanManageEmployees || p.CanManageStoreSettings || p.CanBackupAndRestore,
        _ => false
    };

    private void ToggleSidebar()
    {
        _sidebarCollapsed = !_sidebarCollapsed;
        RebuildShell();
    }

    private async Task SwitchDemoRoleAsync(EmployeeRole role)
    {
        if (_sessionBusy || !Session.IsDemo || Session.Role == role) return;
        _sessionBusy = true;
        try
        {
            var next = await _authSession.SwitchDemoRoleAsync(role);
            ResetSessionWorkspaceState(next);
        }
        catch (Exception ex)
        {
            Diagnostics.Write("demo-role-switch", ex);
            DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _sessionBusy = false; }
    }

    private async Task SwitchWorkspaceModeAsync()
    {
        if (_sessionBusy) return;
        if (Session.IsDemo)
        {
            await SignOutAndReturnAsync();
            return;
        }
        var destination = Words.Get("Sentetik demo verileri");
        if (DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Format("{0} açılacak. Veriler ayrı dosyalarda saklanır.", destination),
            Words.Get("Çalışma alanını değiştir"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
            return;

        _sessionBusy = true;
        try
        {
            var next = await _authSession.StartDemoSessionAsync();
            ResetSessionWorkspaceState(next);
        }
        catch (Exception ex)
        {
            Diagnostics.Write("demo-switch", ex);
            DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _sessionBusy = false; }
    }

    private async Task SignOutAndReturnAsync()
    {
        if (_sessionBusy) return;
        _sessionBusy = true;
        try
        {
            await _authSession.SignOutAsync();
            if (IsDisposed) return;
            ReturnToLogin = true;
            Close();
        }
        catch (Exception ex)
        {
            Diagnostics.Write("sign-out", ex);
            if (!IsDisposed) ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
        }
        finally { _sessionBusy = false; }
    }

    private void LoadCurrentStoreSettingsSafe()
    {
        try
        {
            _storeSettings = _services.Settings.GetSettingsAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Diagnostics.Write("settings-load", ex);
            _storeSettings = Session.Store;
        }
    }

    private void RefreshStoreSettings(StoreSettingsDto updated)
    {
        _storeSettings = updated;
        if (!IsDisposed && status is not null)
            status.Text = UiCopy.StatusBarSession(Session, updated);
        RebuildShell();
    }

    private void ResetSessionWorkspaceState(UserSessionDto next)
    {
        _products = [];
        _categories = [];
        _lowOnly = false;
        _movementProduct = null;
        _categoriesTab = false;
        _posHistoryTab = false;
        _purchasesOrdersTab = true;
        _settingsStaffTab = false;
        _dashboardRange = ChartRange.Daily;
        _lastForecastProduct = null;
        _focusBarcodeAction = null;
        _posCart.Clear();
        _posPayments.Clear();
        _posCustomerId = null;
        _posDiscount = 0;
        _posRequestId = Guid.NewGuid();
        _returnRequestId = Guid.NewGuid();
        _storeSettings = null;
        _store = _openStore(next);
        // Recreate every session-bound commerce service whenever the session or demo role changes.
        _services = StoreServices.Create(_authSession);
        LoadCurrentStoreSettingsSafe();
        if (!IsPageAllowed(_page, next.Permissions)) _page = Page.Overview;
        RebuildShell();
        Display(_page);
    }

    private void RebuildShell()
    {
        SuspendLayout();
        _sidebarTips.RemoveAll();
        ClearControls(sidebar);
        ClearControls(toolbar);
        _navigation.Clear();
        BuildShell();
        ResumeLayout(true);
    }

    private bool _displayedDark = Desktop.Appearance.Current.Dark;

    private void RefreshAppearance()
    {
        if (_displayedDark != Desktop.Appearance.Current.Dark)
        {
            // Keep controls, input, selection, scroll position and data bindings alive.
            Desktop.Appearance.EnsureSkin();
            ThemePalette.Apply(this);
            _displayedDark = Desktop.Appearance.Current.Dark;
            return;
        }

        SuspendLayout();
        _shellRoot.SuspendLayout();
        try
        {
            ClearControls(sidebar);
            ClearControls(toolbar);
            _navigation.Clear();
            // Retire the previous page before changing its reading direction.
            ++_screenGeneration;
            _focusBarcodeAction = null;
            _currentScreen?.Dispose();
            _currentScreen = null;
            _shellRoot.RightToLeft = Desktop.Appearance.Direction;
            Text = Words.Get("Stokora | Envanter Yönetimi");
            BackColor = content.BackColor = ThemeTokens.Canvas;
            toolbar.BackColor = ThemeTokens.Surface;
            status.ForeColor = ThemeTokens.TextMuted;
            BuildShell();
            Display(_page);
        }
        finally
        {
            _shellRoot.ResumeLayout(true);
            ResumeLayout(true);
        }
    }

    private string SampleName(string raw) => _isDemo ? Words.Sample(raw) : raw;

    private string DisplayNote(MovementView entry) =>
        (_isDemo && entry.Note is "Sentetik demo açılışı" or "Demo tedarik girişi" or "Demo günlük satışı" or "Demo mağaza satışı") ||
        (entry.Kind == MovementKind.Opening && entry.Note is "Ürün açılış stoku" or "CSV açılış stoku")
            ? Words.Get(entry.Note) : entry.Note;

    private void Display(Page page)
    {
        var session = Session;
        if (!IsPageAllowed(page, session.Permissions)) page = Page.Overview;
        _page = page;
        var generation = ++_screenGeneration;
        foreach (var (key, item) in _navigation)
        {
            item.Selected = key == page;
            item.Invalidate();
        }

        _breadcrumb.Text = PageTitle(page);
        status.Text = UiCopy.StatusBarSession(session, CurrentStore);
        _focusBarcodeAction = null;

        content.SuspendLayout();
        var nextScreen = new UserControl
        {
            RightToLeft = Desktop.Appearance.Direction,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = ThemeTokens.Canvas,
            AutoScaleDimensions = new SizeF(96, 96),
            AutoScaleMode = AutoScaleMode.Dpi
        };
        try
        {
            if (page is Page.Overview or Page.Products or Page.Movements or Page.Forecast)
                _products = _store.Products().Select(item => _isDemo
                    ? item with { Name = SampleName(item.Name), Category = SampleName(item.Category) } : item).ToArray();
            if (page is Page.Overview or Page.Products or Page.Pos)
                _categories = _store.Categories().Select(item => _isDemo ? item with { Name = SampleName(item.Name) } : item).ToArray();
            nextScreen.Controls.Add(page switch
            {
                Page.Overview => Overview(generation),
                Page.Products => Catalog(generation),
                Page.Pos => PosPage(generation),
                Page.Returns => ReturnsPage(generation),
                Page.Customers => CustomersPage(generation),
                Page.Movements => Movements(generation),
                Page.Forecast => Forecast(generation),
                Page.Purchases => PurchasesPage(generation),
                Page.Reports => ReportsPage(generation),
                Page.Finance => FinancePage(generation),
                Page.Settings => SettingsPage(generation),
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
            nextScreen.Controls.Add(panel);
        }

        _currentScreen?.Dispose();
        _currentScreen = nextScreen;
        content.Controls.Add(nextScreen);
        content.ResumeLayout(true);
    }

    private static string PageTitle(Page page) => page switch
    {
        Page.Overview => Words.Get("Genel Bakış"),
        Page.Products => Words.Get("Ürünler ve Kategoriler"),
        Page.Pos => UiCopy.PagePos,
        Page.Returns => UiCopy.PageReturns,
        Page.Customers => UiCopy.PageCustomers,
        Page.Movements => Words.Get("Stok Hareketleri"),
        Page.Forecast => UiCopy.PageAdvisor,
        Page.Purchases => UiCopy.PagePurchases,
        Page.Reports => UiCopy.PageReports,
        Page.Finance => UiCopy.PageFinance,
        Page.Settings => UiCopy.PageSettings,
        _ => throw new ArgumentOutOfRangeException(nameof(page))
    };

    private static TableLayoutPanel PageLayout(params int[] rows)
    {
        var root = Theme.Layout(1, rows.Length);
        root.Padding = new Padding(27, 17, 26, 4);
        Theme.Rows(root, rows);
        Theme.Columns(root, -100);
        return root;
    }

    private static Control Heading(string title, string subtitle, int actionsWidth = 1, params Control[] actions) =>
        new WorkspaceBanner(title, subtitle, false, actions);

    private static StoreCommand Button(string title, int width, string icon, Action action, string kind = "secondary")
    {
        var button = new StoreCommand(title, width, icon, kind);
        button.Click += (_, _) => action();
        return button;
    }

    private void ShowInfoError(string message) =>
        XtraMessageBox.Show(this, message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);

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
            XtraMessageBox.Show(this, exception.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (UnauthorizedAccessException)
        {
            XtraMessageBox.Show(this, UiCopy.RestrictedSectionNotice, UiCopy.UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("operation", exception);
            ShowInfoError(Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."));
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

    private async void NewProduct()
    {
        if (!Permissions.CanManageCatalogAndPrices)
        {
            DevExpress.XtraEditors.XtraMessageBox.Show(this, UiCopy.RestrictedSectionNotice, UiCopy.UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            if (_categories.Count == 0)
            {
                using var category = new CategoryDialog(_services.Categories, null);
                if (category.ShowDialog(this) != DialogResult.OK) return;
                _categories = _store.Categories().Select(item => _isDemo ? item with { Name = SampleName(item.Name) } : item).ToArray();
            }
            using var dialog = new ProductDialog(_services, _categories, null, Permissions.CanViewCostAndProfit, CurrentStore.CurrencySymbol);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await Task.Yield();
            Display(_page);
            status.Text = Words.Get("Yeni ürün kaydedildi.");
        }
        catch (UnauthorizedAccessException)
        {
            DevExpress.XtraEditors.XtraMessageBox.Show(this, UiCopy.RestrictedSectionNotice, UiCopy.UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("new-product", exception);
            DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void NewMovement(int? product = null, MovementKind? preferred = null) => Run(() =>
    {
        if (preferred.HasValue && !_store.Allows(preferred.Value))
            throw new UnauthorizedAccessException();
        if (!_products.Any(item => !item.Archived)) throw new RuleException(Words.Get("Önce etkin bir ürün oluşturun."));
        OpenEditor(EditDialog.Movement(_store, _products, product, preferred), Words.Get("Hareket kaydedildi. Stok güncellendi."));
    });

    private async void Backup()
    {
        if (!Permissions.CanBackupAndRestore) return;
        using var dialog = new SaveFileDialog
        {
            Filter = UiCopy.Pick("نسخة ستوكورا الاحتياطية (*.zip)|*.zip", "Stokora yedeği (*.zip)|*.zip", "Stokora backup (*.zip)|*.zip"),
            AddExtension = true,
            OverwritePrompt = false,
            FileName = $"stokora-{(_isDemo ? "demo" : "magaza")}-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var manifest = await _services.Settings.BackupStoreAsync(dialog.FileName);
            status.Text = UiCopy.Pick(
                $"تم إنشاء النسخة الاحتياطية (صور: {manifest.IncludedImageCount}).",
                $"Yedek oluşturuldu (görsel: {manifest.IncludedImageCount}).",
                $"Backup created (images: {manifest.IncludedImageCount}).");
            DevExpress.XtraEditors.XtraMessageBox.Show(this,
                UiCopy.Pick(
                    $"تم حفظ النسخة الاحتياطية والتحقق من سلامتها.\nالمتجر: {manifest.StoreName}\nالإصدار: {manifest.AppVersion} (المخطط {manifest.SchemaVersion})\nالصور المرفقة: {manifest.IncludedImageCount}",
                    $"Yedek kaydedildi ve doğrulandı.\nMağaza: {manifest.StoreName}\nSürüm: {manifest.AppVersion} (Şema {manifest.SchemaVersion})\nGörseller: {manifest.IncludedImageCount}",
                    $"Backup saved and verified.\nStore: {manifest.StoreName}\nVersion: {manifest.AppVersion} (Schema {manifest.SchemaVersion})\nIncluded images: {manifest.IncludedImageCount}"),
                "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (RuleException exception)
        {
            DevExpress.XtraEditors.XtraMessageBox.Show(this, exception.Message, "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (UnauthorizedAccessException)
        {
            DevExpress.XtraEditors.XtraMessageBox.Show(this, UiCopy.RestrictedSectionNotice, UiCopy.UnauthorizedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception exception)
        {
            Diagnostics.Write("backup", exception);
            DevExpress.XtraEditors.XtraMessageBox.Show(this, Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."), "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static bool Confirm(IWin32Window owner, string title, string message) =>
        XtraMessageBox.Show(owner, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            == DialogResult.Yes;

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) _sidebarTips.Dispose();
        base.Dispose(disposing);
    }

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
            g.Clear(ThemeTokens.SidebarBg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var dimension = Math.Min(Width, Height);
            Theme.Fill(g, new Rectangle(0, (Height - dimension) / 2, dimension, dimension),
                10 * DeviceDpi / 96f, ThemeTokens.AccentSolid);
            AtelierMark.Draw(g, 0, (Height - dimension) / 2f, dimension);
        }
    }
}
