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
    public static string PageCustomers => Pick("العملاء والديون", "Müşteriler", "Customers");
    public static string PagePurchases => Pick("الاستلام", "Mal kabul", "Receipts");
    public static string PageReports => Pick("تقارير المخزون", "Stok raporları", "Stock reports");
    public static string PageFinance => Pick("الأرباح والمصاريف", "Kâr ve giderler", "Profit & expenses");
    public static string PageSettings => Pick("إعدادات المتجر", "Mağaza ayarları", "Store settings");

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

    public static string StatusBarSession(UserSessionDto session) =>
        session.IsDemo
            ? $"{RoleLabel(session.Role)}  •  {Words.Get("Sentetik demo verisi   •   Yerel veritabanı")}"
            : $"{session.Store.StoreName}  •  {session.FullName} ({RoleLabel(session.Role)})  •  {Words.Get("Mağaza çalışma alanı   •   Yerel veritabanı")}";
}
