namespace Stokora.Core.Contracts;

public enum EmployeeRole { Owner = 1, Manager = 2, Cashier = 3, InventoryClerk = 4 }
public enum PaymentMethod { Cash = 1, Card = 2, BankTransfer = 3 }
public enum ChartRange { Daily = 1, Weekly = 2, Monthly = 3 }
public enum StockMovementKind { Opening = 1, Receipt = 2, Sale = 3, Return = 4, Increase = 5, Decrease = 6 }
public enum PurchaseOrderStatus { Draft = 1, Ordered = 2, PartiallyReceived = 3, Received = 4, Cancelled = 5 }
public enum PartyType { Customer = 1, Supplier = 2 }
public enum ReportType { SalesSummary = 1, ProfitAndLoss = 2, InventoryValuation = 3, StockCount = 4, PartyBalances = 5 }
public enum ReportFormat { Pdf = 1, Csv = 2, HtmlReceipt = 3 }

public sealed record PermissionSet(
    bool CanViewCostAndProfit,
    bool CanViewFinancialReports,
    bool CanExportReports,
    bool CanManageCatalogAndPrices,
    bool CanManageInventory,
    bool CanSellPos,
    bool CanApplyDiscounts,
    bool CanProcessReturns,
    bool CanManagePurchasesAndSuppliers,
    bool CanManagePayments,
    bool CanManageExpenses,
    bool CanManageEmployees,
    bool CanManageStoreSettings,
    bool CanBackupAndRestore);

public sealed record StoreSettingsDto(
    Guid StoreId,
    string StoreName,
    string CurrencyCode,
    string CurrencySymbol,
    decimal DefaultTaxRate,
    string? LogoRelativePath,
    string? ReceiptFooter);

public sealed record UserSessionDto(
    Guid AccountId,
    Guid StoreId,
    bool IsDemo,
    int EmployeeId,
    string Username,
    string FullName,
    EmployeeRole Role,
    PermissionSet Permissions,
    StoreSettingsDto Store)
{
    // Refresh only the display settings. Identity and permissions stay bound to this login.
    public StoreSettingsDto Store { get; internal set; } = Store;
}

// Paging & Queries
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

public sealed record ProductQuery(
    string? Search = null,
    int? CategoryId = null,
    bool? LowOnly = null,
    bool? DeadStockOnly = null,
    bool IncludeArchived = false,
    string SortBy = "Name",
    bool Descending = false,
    int PageNumber = 1,
    int PageSize = 24,
    bool ArchivedOnly = false);

public sealed record InvoiceQuery(
    string? Search = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int? CustomerId = null,
    bool UnpaidOnly = false,
    int PageNumber = 1,
    int PageSize = 25);

public sealed record MovementQuery(
    int? ProductId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    StockMovementKind? Kind = null,
    int PageNumber = 1,
    int PageSize = 30);

// Dashboard
public sealed record RevenuePointDto(string Label, decimal Sales, decimal? GrossProfit, decimal? NetProfit);
public sealed record ProductHighlightDto(int ProductId, string Name, string Sku, int SoldUnits7d, int Balance, int LowLimit, bool IsLow, decimal? GrossProfit7d);
public sealed record RecentInvoiceRowDto(int InvoiceId, string InvoiceNumber, DateTime CreatedAt, string? CustomerName, decimal NetTotal, decimal PaidAmount, decimal RemainingDebt, decimal? GrossProfit);

public sealed record DashboardSummaryDto(
    decimal TodaySales,
    decimal? TodayGrossProfit,
    decimal? TodayNetProfit,
    decimal? InventoryCostValue,
    int ActiveProductCount,
    int LowStockCount,
    int DeadStockCount,
    int StoreHealthScore,
    IReadOnlyList<RevenuePointDto> RevenueSeries,
    IReadOnlyList<ProductHighlightDto> BestSellersAndAlerts,
    IReadOnlyList<RecentInvoiceRowDto> RecentInvoices,
    string? TopAiRecommendationText);

// Catalog & Categories & Images
public sealed record CategoryDto(int Id, string Name, int ProductCount);
public sealed record SaveCategoryCommand(int? Id, string Name, Guid RequestId);

public sealed record ProductCardDto(
    int Id, string Name, string Sku, string? Barcode,
    int CategoryId, string CategoryName,
    int? DefaultSupplierId, string? SupplierName,
    string? ThumbnailRelativePath, string? FullImageRelativePath,
    decimal SalePrice, decimal? WeightedCost, decimal? LastPurchaseCost, decimal? MarginPercent,
    int Balance, int LowLimit, int SafetyStock,
    bool IsLow, bool IsDeadStock, bool Archived);

public sealed record SaveProductCommand(
    int? Id, string Name, string Sku, string? Barcode,
    int CategoryId, int? DefaultSupplierId,
    decimal SalePrice, decimal? InitialCostPrice,
    int LowLimit, int SafetyStock, string? ImageRelativePath,
    string? PriceChangeReason, Guid RequestId);

public sealed record PriceHistoryDto(
    int Id, DateTime ChangedAt, string EmployeeName,
    decimal OldCost, decimal NewCost,
    decimal OldSalePrice, decimal NewSalePrice, string? Reason);

public sealed record StoredImageDto(string RelativePath, string? ThumbnailRelativePath);
public sealed record StoreImageUploadCommand(string SourceFilePath, bool IsLogo);

// Inventory Movements
public sealed record InventoryMovementRowDto(
    int Id, int ProductId, string ProductName, string ProductSku,
    StockMovementKind Kind, int Quantity, int Delta,
    decimal? UnitCostSnapshot, string? SourceDocumentType, int? SourceDocumentId,
    DateOnly Day, string? Note);

public sealed record RecordAdjustmentCommand(
    int ProductId, StockMovementKind Kind, int Quantity, DateOnly Day, string Reason, Guid RequestId);

// POS & Payments & Returns
public sealed record CheckoutLineCommand(int ProductId, int Quantity);
public sealed record PaymentLineCommand(PaymentMethod Method, decimal Amount, string? Note = null);
public sealed record PaymentLineDto(int Id, PaymentMethod Method, decimal Amount, DateTime PaidAt, string? Note);

public sealed record CheckoutCommand(
    IReadOnlyList<CheckoutLineCommand> Lines,
    decimal DiscountAmount,
    IReadOnlyList<PaymentLineCommand> Payments,
    int? CustomerId,
    Guid RequestId);

public sealed record InvoiceLinePreviewDto(
    int ProductId, string ProductName, string ProductSku, int Quantity,
    decimal UnitSalePrice, decimal LineGrossSubtotal, decimal DiscountShare, decimal TaxShare, decimal LineNetTotal,
    decimal? UnitCostSnapshot, decimal? LineGrossProfit);

public sealed record CheckoutPreviewDto(
    decimal GrossSubtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal NetTotal,
    decimal PaidTotal,
    decimal RemainingCreditBalance,
    decimal? TotalCogs,
    decimal? EstimatedGrossProfit,
    IReadOnlyList<InvoiceLinePreviewDto> Lines);

public sealed record InvoiceLineReceiptDto(
    int InvoiceItemId, int ProductId, string ProductNameSnapshot, string ProductSkuSnapshot,
    int Quantity, decimal UnitSalePrice, decimal DiscountShare, decimal TaxShare, decimal LineNetTotal,
    decimal? UnitCostSnapshot, decimal? LineGrossProfit);

public sealed record InvoiceReceiptDto(
    int InvoiceId, string InvoiceNumber, DateTime CreatedAt,
    string CashierName, int? CustomerId, string? CustomerName,
    decimal GrossSubtotal, decimal DiscountAmount, decimal TaxAmount, decimal NetTotal,
    decimal PaidAmount, decimal RemainingDebt, decimal? TotalCogs, decimal? GrossProfit,
    IReadOnlyList<InvoiceLineReceiptDto> Lines,
    IReadOnlyList<PaymentLineDto> Payments);

public sealed record ReturnableLineDto(
    int OriginalInvoiceItemId, int ProductId, string ProductNameSnapshot, string ProductSkuSnapshot,
    int SoldQuantity, int AlreadyReturnedQuantity, int RemainingReturnableQuantity,
    decimal UnitNetRefundable, decimal? UnitCostSnapshot);

public sealed record ReturnableInvoiceDto(
    int InvoiceId, string InvoiceNumber, DateTime CreatedAt, string? CustomerName,
    IReadOnlyList<ReturnableLineDto> Lines);

public sealed record ReturnLineCommand(int OriginalInvoiceItemId, int Quantity);
public sealed record CreateReturnCommand(int OriginalInvoiceId, IReadOnlyList<ReturnLineCommand> Lines, string? Reason, Guid RequestId);

public sealed record SalesReturnLineReceiptDto(
    int ProductId, string ProductNameSnapshot, string ProductSkuSnapshot,
    int Quantity, decimal DiscountShareRefund, decimal TaxShareRefund, decimal LineRefundTotal, decimal? UnitCostSnapshot);

public sealed record SalesReturnReceiptDto(
    int ReturnId, string ReturnNumber, int OriginalInvoiceId, string OriginalInvoiceNumber,
    DateTime CreatedAt, string ProcessedByName, decimal RefundTotal, decimal? RestoredCogs, string? Reason,
    IReadOnlyList<SalesReturnLineReceiptDto> Lines)
{
    public decimal PayoutAmount { get; init; }
    public decimal DebtReduction => RefundTotal - PayoutAmount;
}

// Suppliers, Purchases, Customers & Finance
public sealed record SupplierSummaryDto(int Id, string Name, string? Phone, string? Email, int LeadTimeDays, decimal DerivedPayableBalance);
public sealed record SaveSupplierCommand(int? Id, string Name, string? Phone, string? Email, int LeadTimeDays, Guid RequestId);
public sealed record PurchaseOrderLineCommand(int ProductId, int Quantity, decimal UnitCost);
public sealed record CreatePurchaseOrderCommand(int SupplierId, IReadOnlyList<PurchaseOrderLineCommand> Lines, Guid RequestId);
public sealed record ReceivePurchaseLineCommand(int PurchaseOrderItemId, int ReceivedQuantity, decimal? ActualUnitCost);
public sealed record ReceivePurchaseOrderCommand(int PurchaseOrderId, IReadOnlyList<ReceivePurchaseLineCommand> Lines, DateTime ReceivedAt, Guid RequestId);
public sealed record PurchaseOrderDto(int Id, string OrderNumber, int SupplierId, string SupplierName, PurchaseOrderStatus Status, decimal TotalCost, decimal PaidAmount, decimal DerivedRemainingDebt, DateTime OrderedAt, DateTime? ReceivedAt);

public sealed record CustomerSummaryDto(int Id, string Name, string? Phone, string? Note, decimal DerivedReceivableBalance);
public sealed record SaveCustomerCommand(int? Id, string Name, string? Phone, string? Note, Guid RequestId);
public sealed record PartyLedgerEntryDto(DateTime Date, string DocumentNumber, string Type, decimal Debit, decimal Credit, decimal RunningBalance);
public sealed record RecordPaymentCommand(PartyType PartyType, int PartyId, string? DocumentType, int? DocumentId, PaymentMethod Method, decimal Amount, string? Note, Guid RequestId);

public sealed record ExpenseDto(int Id, string Title, string Category, decimal Amount, DateOnly Day, string? Note);
public sealed record AddExpenseCommand(string Title, string Category, decimal Amount, DateOnly Day, string? Note, Guid RequestId);
public sealed record ProfitLossReportDto(
    DateOnly From, DateOnly To,
    decimal GrossSales, decimal Discounts, decimal ReturnsTotal, decimal NetSales,
    decimal? TotalCogs, decimal? GrossProfit, decimal OperatingExpenses, decimal? NetProfit,
    IReadOnlyList<ExpenseDto> Expenses);

// AI, Employees, Reports & Audit
public sealed record ForecastPointDto(DateOnly Day, int? HistoricalDemand, int? PredictedDemand);
public sealed record DemandForecastResultDto(int ProductId, string ProductName, bool HasEnoughHistory, int ReliableDaysCount, decimal? MeanAbsoluteError, int SuggestedOrderQuantity, IReadOnlyList<ForecastPointDto> Points, string ExplanationText);
public sealed record MerchantAnswerDto(string QuestionKey, string AnswerText, string FormulaUsed, string LimitationsNote, bool RestrictedByPermissions);

public sealed record EmployeeDto(int Id, Guid AccountId, string Username, string FullName, EmployeeRole Role, PermissionSet Permissions, bool IsActive);
public sealed record CreateEmployeeAccountCommand(string Username, string Password, string FullName, EmployeeRole Role, PermissionSet CustomPermissions, Guid RequestId);
public sealed record UpdateEmployeePermissionsCommand(int EmployeeId, EmployeeRole Role, PermissionSet Permissions, bool IsActive, Guid RequestId);

public sealed record ReportFilterCommand(ReportType Type, DateOnly? From, DateOnly? To, int? CategoryId, ReportFormat Format);
public sealed record ReportPreviewDto(ReportType Type, string Title, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows, string SummaryLine);
public sealed record ReportExportResultDto(string SuggestedFileName, byte[] Content, string MimeType);

public sealed record AuditLogRowDto(int Id, DateTime OccurredAt, string EmployeeName, string Action, string EntityName, string Summary);
public sealed record BackupManifestDto(string AppVersion, int SchemaVersion, Guid StoreId, string StoreName, DateTime CreatedAtUtc, int IncludedImageCount);
