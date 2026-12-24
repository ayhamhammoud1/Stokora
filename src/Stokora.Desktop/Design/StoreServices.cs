using System.Globalization;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Desktop.Design;

/// <summary>
/// Holds session-bound commerce services. Must be recreated on every sign-in, workspace change, or demo role switch.
/// </summary>
internal sealed record StoreServices(
    IProductCatalogService Catalog,
    IStoreImageService Images,
    IPosCheckoutService Pos,
    IPartyLedgerService Parties,
    IFinanceService Finance,
    IReturnsService Returns,
    IPurchaseOrderDetailsService Purchases,
    IMerchantAdvisorService Advisor,
    IStoreSettingsService Settings,
    IDashboardService Dashboard,
    ICategoryService Categories,
    IInventoryMovementService Movements,
    IReportService Reports,
    IEmployeeService Employees)
{
    public static StoreServices Create(AuthSessionService auth) => new(
        new ProductCatalogService(auth),
        new StoreImageService(auth),
        new PosCheckoutService(auth),
        new PartyLedgerService(auth),
        new FinanceService(auth),
        new ReturnsService(auth),
        new PurchaseOrderService(auth),
        new MerchantAdvisorService(auth),
        new StoreSettingsService(auth),
        new DashboardService(auth),
        new CategoryService(auth),
        new InventoryMovementService(auth),
        new ReportService(auth),
        new EmployeeService(auth));

    /// <summary>Loads an image file completely into memory so the file on disk is never locked.</summary>
    public static Bitmap? LoadBitmapNoLock(string? absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath) || !File.Exists(absolutePath)) return null;
        try
        {
            using var stream = File.OpenRead(absolutePath);
            using var source = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return new Bitmap(source);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            Diagnostics.Write("image-load", ex);
            return null;
        }
    }

    public static string Money(decimal value, string symbol) =>
        value.ToString("N2", CultureInfo.CurrentCulture) + " " + symbol;
}
