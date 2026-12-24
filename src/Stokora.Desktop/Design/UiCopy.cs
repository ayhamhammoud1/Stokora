using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Desktop.Design;

/// <summary>
/// Clean, merchant-facing trilingual UI copy for v2 Desktop navigation, roles, permissions, and commerce screens.
/// Never exposes developer terminology; delegates legacy keys to Words.Get.
/// </summary>
internal static class UiCopy
{
    private static string Lang => Appearance.Current.Language switch
    {
        "tr" => "tr",
        "en" => "en",
        _ => "ar"
    };

    public static string Pick(string ar, string tr, string en) => Lang switch
    {
        "tr" => tr,
        "en" => en,
        _ => ar
    };

    public static string RoleLabel(EmployeeRole role) => role switch
    {
        EmployeeRole.Owner => Pick("المالك", "Sahip", "Owner"),
        EmployeeRole.Manager => Pick("مدير المتجر", "Mağaza Müdürü", "Manager"),
        EmployeeRole.Cashier => Pick("كاشير", "Kasiyer", "Cashier"),
        EmployeeRole.InventoryClerk => Pick("أمين المخزون", "Stok Sorumlusu", "Inventory Clerk"),
        _ => role.ToString()
    };

    public static string RoleBannerLabel => Pick("جرّب دور", "Rol seç", "Try role");
    public static string DemoRoleBannerHint => Pick(
        "الوضع التجريبي: غيّر الدور لمشاهدة تغيّر الصلاحيات فوراً",
        "Demo Modu: Yetki farklarını görmek için rol değiştirin",
        "Demo Mode: switch roles to preview permissions live");

    public static string CollapseSidebar => Pick("طي القائمة", "Menüyü daralt", "Collapse sidebar");
    public static string ExpandSidebar => Pick("توسيع القائمة", "Menüyü genişlet", "Expand sidebar");

    public static string NavGroupOperations => Pick("العمليات اليومية", "GÜNLÜK İŞLEMLER", "OPERATIONS");
    public static string NavGroupCommerce => Pick("إدارة المتجر", "MAĞAZA YÖNETİMİ", "STORE MANAGEMENT");

    public static string PagePos => Pick("نقطة البيع", "Hızlı Kasa", "Point of Sale");
    public static string PageReturns => Pick("المرتجعات", "İadeler", "Returns");
    public static string PageCustomers => Pick("العملاء والديون", "Müşteriler", "Customers");
    public static string PagePurchases => Pick("المشتريات والموردون", "Satın Alma", "Purchases");
    public static string PageAdvisor => Pick("المساعد الذكي", "Akıllı Asistan", "AI Advisor");
    public static string PageReports => Pick("التقارير والتصدير", "Raporlar", "Reports & Export");
    public static string PageFinance => Pick("الأرباح والمصاريف", "Kâr ve giderler", "Profit & expenses");
    public static string PageSettings => Pick("إعدادات المتجر", "Mağaza ayarları", "Store settings");

    public static string PurchaseOrderStatusLabel(PurchaseOrderStatus status) => status switch
    {
        PurchaseOrderStatus.Draft => Pick("مسودة", "Taslak", "Draft"),
        PurchaseOrderStatus.Ordered => Pick("قيد الانتظار", "Sipariş verildi", "Ordered"),
        PurchaseOrderStatus.PartiallyReceived => Pick("استلام جزئي", "Kısmi teslim", "Partially received"),
        PurchaseOrderStatus.Received => Pick("مكتمل الاستلام", "Teslim alındı", "Received"),
        PurchaseOrderStatus.Cancelled => Pick("ملغى", "İptal edildi", "Cancelled"),
        _ => status.ToString()
    };

    public static string ChartRangeLabel(ChartRange range) => range switch
    {
        ChartRange.Daily => Pick("يومي (7 أيام)", "Günlük (7 gün)", "Daily (7 days)"),
        ChartRange.Weekly => Pick("أسبوعي (4 أسابيع)", "Haftalık (4 hafta)", "Weekly (4 weeks)"),
        ChartRange.Monthly => Pick("شهري (6 أشهر)", "Aylık (6 ay)", "Monthly (6 months)"),
        _ => range.ToString()
    };

    public static string ReportTypeLabel(ReportType type) => type switch
    {
        ReportType.SalesSummary => Pick("ملخص المبيعات", "Satış özeti", "Sales summary"),
        ReportType.ProfitAndLoss => Pick("الأرباح والخسائر", "Kâr ve zarar", "Profit & loss"),
        ReportType.InventoryValuation => Pick("تقييم المخزون", "Stok değerleme", "Inventory valuation"),
        ReportType.StockCount => Pick("جرد الكميات", "Stok sayımı", "Stock count"),
        ReportType.PartyBalances => Pick("أرصدة العملاء والموردين", "Cari bakiyeler", "Party balances"),
        _ => type.ToString()
    };

    public static string MovementKindLabel(StockMovementKind kind) => kind switch
    {
        StockMovementKind.Opening => Pick("رصيد افتتاحي", "Açılış", "Opening"),
        StockMovementKind.Receipt => Pick("استلام بضاعة", "Mal kabul", "Receipt"),
        StockMovementKind.Sale => Pick("بيع", "Satış", "Sale"),
        StockMovementKind.Return => Pick("مرتجع", "İade", "Return"),
        StockMovementKind.Increase => Pick("زيادة جرد", "Sayım artışı", "Count increase"),
        StockMovementKind.Decrease => Pick("نقص جرد", "Sayım azalışı", "Count decrease"),
        _ => kind.ToString()
    };

    public static string PermissionLabel(string key) => key switch
    {
        nameof(PermissionSet.CanViewCostAndProfit) => Pick("عرض التكلفة والأرباح", "Maliyet ve kârı gör", "View cost & profit"),
        nameof(PermissionSet.CanViewFinancialReports) => Pick("التقارير المالية", "Finansal raporlar", "Financial reports"),
        nameof(PermissionSet.CanExportReports) => Pick("تصدير التقارير", "Rapor dışa aktar", "Export reports"),
        nameof(PermissionSet.CanManageCatalogAndPrices) => Pick("إدارة الأصناف والأسعار", "Ürün ve fiyat yönetimi", "Manage catalog & prices"),
        nameof(PermissionSet.CanManageInventory) => Pick("إدارة المخزون والجرد", "Stok ve sayım yönetimi", "Manage inventory"),
        nameof(PermissionSet.CanSellPos) => Pick("البيع (نقطة البيع)", "Kasa / Satış", "POS sales"),
        nameof(PermissionSet.CanApplyDiscounts) => Pick("تطبيق الخصومات", "İndirim uygula", "Apply discounts"),
        nameof(PermissionSet.CanProcessReturns) => Pick("معالجة المرتجعات", "İade işlemleri", "Process returns"),
        nameof(PermissionSet.CanManagePurchasesAndSuppliers) => Pick("المشتريات والموردون", "Satın alma ve tedarikçi", "Purchases & suppliers"),
        nameof(PermissionSet.CanManagePayments) => Pick("إدارة الدفعات والتحصيل", "Ödeme yönetimi", "Manage payments"),
        nameof(PermissionSet.CanManageExpenses) => Pick("إدارة المصاريف", "Gider yönetimi", "Manage expenses"),
        nameof(PermissionSet.CanManageEmployees) => Pick("إدارة الموظفين والصلاحيات", "Personel ve yetki yönetimi", "Manage employees"),
        nameof(PermissionSet.CanManageStoreSettings) => Pick("إعدادات المتجر", "Mağaza ayarları", "Store settings"),
        nameof(PermissionSet.CanBackupAndRestore) => Pick("النسخ الاحتياطي والاستعادة", "Yedekleme ve geri yükleme", "Backup & restore"),
        _ => key
    };

    public static string AdvisorQuestionLabel(string key) => key switch
    {
        "low_stock" => Pick("ما المنتجات الناقصة؟", "Hangi ürünler azaldı?", "Which products are low?"),
        "dead_stock" => Pick("ما المنتجات الراكدة؟", "Hangi ürünler durgun?", "Which products are dead stock?"),
        "top_sellers" => Pick("ما الأكثر مبيعاً؟", "En çok satanlar hangileri?", "What are the top sellers?"),
        "stock_value" => Pick("كم قيمة المخزون؟", "Stok değeri ne kadar?", "What is the stock value?"),
        "profit" => Pick("كم أرباح الأسبوع؟", "Bu haftanın kârı ne kadar?", "What is this week's profit?"),
        _ when key.StartsWith("restock:", StringComparison.OrdinalIgnoreCase) =>
            Pick("كم أشتري من هذا الصنف؟", "Bu üründen kaç adet almalıyım?", "How many should I restock?"),
        _ => key
    };

    public static string UnauthorizedTitle => Pick("صلاحية غير متاحة", "Erişim Kısıtlı", "Restricted Access");
    public static string UnauthorizedLogin => Pick(
        "هذا الحساب غير مفعّل أو لا يملك صلاحية الدخول لهذا المتجر.",
        "Bu hesap aktif değil veya bu mağazaya giriş yetkisi yok.",
        "This account is inactive or not authorized for this store.");

    public static string RestrictedSectionNotice => Pick(
        "لا تملك صلاحية عرض هذه الصفحة في دورك الحالي.",
        "Mevcut rolünüz bu bölümü görüntüleme yetkisine sahip değil.",
        "Your current role does not have permission to view this section.");

    public static string CostHiddenBadge => Pick(
        "إخفاء التكلفة والأرباح مفعّل لهذا الدور",
        "Maliyet ve kâr bilgileri bu rol için gizlendi",
        "Cost & profit visibility restricted for this role");

    public static string PaymentMethodLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => Pick("نقدي", "Nakit", "Cash"),
        PaymentMethod.Card => Pick("بطاقة", "Kart", "Card"),
        PaymentMethod.BankTransfer => Pick("تحويل بنكي", "Havale / EFT", "Bank transfer"),
        _ => method.ToString()
    };

    public static string LedgerTypeLabel(string type) => type switch
    {
        "SalesInvoice" => Pick("فاتورة بيع", "Satış faturası", "Sales invoice"),
        "SalesReturn" => Pick("مرتجع مبيعات", "Satış iadesi", "Sales return"),
        "PurchaseOrder" => Pick("أمر شراء", "Satın alma", "Purchase order"),
        "Payment" => Pick("دفعة", "Ödeme", "Payment"),
        _ => type
    };

    public static string StatusBarSession(UserSessionDto session, StoreSettingsDto? storeOverride = null) =>
        session.IsDemo
            ? $"{RoleLabel(session.Role)}  •  {Words.Get("Sentetik demo verisi   •   Yerel veritabanı")}"
            : $"{(storeOverride ?? session.Store).StoreName}  •  {session.FullName} ({RoleLabel(session.Role)})  •  {Words.Get("Mağaza çalışma alanı   •   Yerel veritabanı")}";
}
