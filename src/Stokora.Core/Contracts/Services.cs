namespace Stokora.Core.Contracts;

public interface IAuthSessionService
{
    UserSessionDto? CurrentSession { get; }
    Task<UserSessionDto> StartDemoSessionAsync(CancellationToken cancellationToken = default);
    Task<UserSessionDto> SwitchDemoRoleAsync(EmployeeRole role, CancellationToken cancellationToken = default);
    Task<UserSessionDto> SignInAsync(string username, string password, CancellationToken cancellationToken = default);
    Task<UserSessionDto> RegisterAsync(string username, string password, string fullName, CancellationToken cancellationToken = default);
    Task SignOutAsync(CancellationToken cancellationToken = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(ChartRange range, CancellationToken cancellationToken = default);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<int> SaveAsync(SaveCategoryCommand cmd, CancellationToken cancellationToken = default);
    Task DeleteAsync(int categoryId, CancellationToken cancellationToken = default);
}

public interface IProductCatalogService
{
    Task<PagedResult<ProductCardDto>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default);
    Task<ProductCardDto?> FindByBarcodeOrSkuAsync(string code, CancellationToken cancellationToken = default);
    Task<int> SaveAsync(SaveProductCommand cmd, CancellationToken cancellationToken = default);
    Task ArchiveAsync(int productId, bool archived, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PriceHistoryDto>> GetPriceHistoryAsync(int productId, CancellationToken cancellationToken = default);
}

public interface IInventoryMovementService
{
    Task<PagedResult<InventoryMovementRowDto>> QueryAsync(MovementQuery query, CancellationToken cancellationToken = default);
    Task RecordAdjustmentAsync(RecordAdjustmentCommand cmd, CancellationToken cancellationToken = default);
}

public interface IPosCheckoutService
{
    Task<CheckoutPreviewDto> PreviewCheckoutAsync(CheckoutCommand cmd, CancellationToken cancellationToken = default);
    Task<InvoiceReceiptDto> CompleteSaleAsync(CheckoutCommand cmd, CancellationToken cancellationToken = default);
    Task<PagedResult<RecentInvoiceRowDto>> QueryInvoicesAsync(InvoiceQuery query, CancellationToken cancellationToken = default);
    Task<InvoiceReceiptDto?> GetInvoiceAsync(int invoiceId, CancellationToken cancellationToken = default);
}

public interface IReturnsService
{
    Task<ReturnableInvoiceDto?> GetReturnableInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default);
    Task<SalesReturnReceiptDto> PreviewReturnAsync(CreateReturnCommand cmd, CancellationToken cancellationToken = default);
    Task<SalesReturnReceiptDto> CreateReturnAsync(CreateReturnCommand cmd, CancellationToken cancellationToken = default);
}

public interface IPurchaseOrderService
{
    Task<PagedResult<SupplierSummaryDto>> GetSuppliersAsync(string? search, int pageNumber = 1, int pageSize = 25, CancellationToken cancellationToken = default);
    Task<int> SaveSupplierAsync(SaveSupplierCommand cmd, CancellationToken cancellationToken = default);
    Task<PagedResult<PurchaseOrderDto>> GetOrdersAsync(int? supplierId, int pageNumber = 1, int pageSize = 25, CancellationToken cancellationToken = default);
    Task<int> CreateOrderAsync(CreatePurchaseOrderCommand cmd, CancellationToken cancellationToken = default);
    Task ReceiveOrderAsync(ReceivePurchaseOrderCommand cmd, CancellationToken cancellationToken = default);
}

public interface IPartyLedgerService
{
    Task<PagedResult<CustomerSummaryDto>> GetCustomersAsync(string? search, int pageNumber = 1, int pageSize = 25, CancellationToken cancellationToken = default);
    Task<int> SaveCustomerAsync(SaveCustomerCommand cmd, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PartyLedgerEntryDto>> GetLedgerAsync(PartyType partyType, int partyId, CancellationToken cancellationToken = default);
    Task RecordPaymentAsync(RecordPaymentCommand cmd, CancellationToken cancellationToken = default);
}

public interface IFinanceService
{
    Task<ProfitLossReportDto> GetProfitLossAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<int> AddExpenseAsync(AddExpenseCommand cmd, CancellationToken cancellationToken = default);
    Task DeleteExpenseAsync(int expenseId, CancellationToken cancellationToken = default);
}

public interface IMerchantAdvisorService
{
    Task<DemandForecastResultDto> ComputeProductForecastAsync(int productId, CancellationToken cancellationToken = default);
    Task<MerchantAnswerDto> AskAsync(string questionKey, CancellationToken cancellationToken = default);
}

public interface IEmployeeService
{
    Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(CancellationToken cancellationToken = default);
    Task<int> CreateEmployeeAsync(CreateEmployeeAccountCommand cmd, CancellationToken cancellationToken = default);
    Task UpdatePermissionsAsync(UpdateEmployeePermissionsCommand cmd, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogRowDto>> GetAuditLogsAsync(int pageNumber = 1, int pageSize = 30, CancellationToken cancellationToken = default);
}

public interface IStoreImageService
{
    Task<StoredImageDto> SaveImageAsync(StoreImageUploadCommand cmd, CancellationToken cancellationToken = default);
    Task<string?> ResolveAbsolutePathAsync(string? relativePath, CancellationToken cancellationToken = default);
    Task DeleteUnusedImageAsync(string relativePath, CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<ReportPreviewDto> PreviewAsync(ReportFilterCommand cmd, CancellationToken cancellationToken = default);
    Task<ReportExportResultDto> ExportAsync(ReportFilterCommand cmd, CancellationToken cancellationToken = default);
}

public interface IStoreSettingsService
{
    Task<StoreSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task SaveSettingsAsync(StoreSettingsDto dto, CancellationToken cancellationToken = default);
    Task<BackupManifestDto> BackupStoreAsync(string destinationZipPath, CancellationToken cancellationToken = default);
    Task<BackupManifestDto> ValidateBackupAsync(string sourceZipPath, CancellationToken cancellationToken = default);
    Task RestoreStoreAsync(string sourceZipPath, CancellationToken cancellationToken = default);
}
