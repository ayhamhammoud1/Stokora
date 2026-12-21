using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Desktop.Design;

/// <summary>
/// Clean, merchant-facing trilingual UI copy for v2 Desktop navigation, roles, and permissions.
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
    public static string PagePurchases => Pick("المشتريات والموردون", "Tedarik & Alım", "Suppliers & Orders");
    public static string PageFinance => Pick("الأرباح والمصاريف", "Finans & Giderler", "Profit & Expenses");
    public static string PageSettings => Pick("الموظفون والإعدادات", "Personel & Ayarlar", "Team & Settings");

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

    public static string ModulePreparedTitle(string title) => title;
    public static string ModulePreparedDescription(string section) => section switch
    {
        "pos" => Pick(
            "شاشة الكاشير جاهزة لاستقبال الفواتير والباركود والدفع الجزئي بمجرد تفعيل خدمة المبيعات. يمكنك متابعة البيع اليومي حالياً من لوحة التحكم أو حركات المخزون.",
            "Hızlı satış, barkod okutma ve parçalı ödeme ekranı satış servisi etkinleştiğinde açılacaktır. Şu an günlük satışları Genel Bakış veya Stok Hareketleri üzerinden kaydedebilirsiniz.",
            "The fast checkout counter, barcode scanner, and partial payments workspace will activate as soon as checkout services are connected. Meanwhile, record sales from Overview or Stock Movements."),
        "purchases" => Pick(
            "شاشة إدارة الموردين وأوامر الشراء ومتوسط التكلفة جاهزة لمرحلتها القادمة. يمكنك تسجيل استلام البضائع الآن عبر صفحة الحركات أو الاختصار السريع في لوحة التحكم.",
            "Tedarikçi yönetimi, satın alma siparişleri ve maliyet takibi sonraki aşamada etkinleşecektir. Şu an mal kabul işlemlerini Stok Hareketleri ekranından kaydedebilirsiniz.",
            "Supplier profiles, purchase orders, and weighted cost tracking are staged for the next phase. You can record stock receipts now from Overview or Stock Movements."),
        "finance" => Pick(
            "لوحة مجمل الربح وصافي الربح والمصاريف التشغيلية ستعرض أرقامها الحقيقية هنا فور ربط خدمات المحاسبة، مع إخفاء تلقائي للتكاليف عن غير المخوّلين.",
            "Brüt kâr, net kâr ve gider analizi muhasebe servisi bağlandığında gerçek verilerle burada görünecektir; yetkisiz rollerde maliyetler gizli tutulur.",
            "Gross profit, net profit, and operating expenses will display live ledger figures once accounting services are connected, while staying hidden from unauthorized roles."),
        _ => Pick(
            "إدارة صلاحيات الموظفين، هوية المتجر، وسجل النشاطات مهيّأة بالكامل؛ ويمكنك الآن استخدام النسخ الاحتياطي وتبديل اللغات والمظهر بكل أمان.",
            "Personel yetkileri, mağaza kimliği ve işlem geçmişi bu bölümde yer alacaktır; şu an yedekleme, dil ve tema ayarlarını güvenle kullanabilirsiniz.",
            "Employee permissions, store branding, and activity audit logs belong here; meanwhile store backup, language, and Day/Night preferences are ready to use.")
    };

    public static string ReturnToOverview => Pick("العودة إلى لوحة التحكم", "Genel Bakışa Dön", "Back to Overview");
    public static string OpenMovementsShortcut => Pick("فتح حركات المخزون", "Stok Hareketlerini Aç", "Open Stock Movements");
    public static string StatusBarSession(UserSessionDto session) =>
        session.IsDemo
            ? $"{RoleLabel(session.Role)}  •  {Words.Get("Sentetik demo verisi   •   Yerel veritabanı")}"
            : $"{session.Store.StoreName}  •  {session.FullName} ({RoleLabel(session.Role)})  •  {Words.Get("Mağaza çalışma alanı   •   Yerel veritabanı")}";
}
