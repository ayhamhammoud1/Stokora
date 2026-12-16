using Stokora.Core.Contracts;

namespace Stokora.Core;

public sealed class StoreSettings
{
    public int Id { get; set; }
    public string StoreName { get; set; } = "";
    public string CurrencyCode { get; set; } = "";
    public string CurrencySymbol { get; set; } = "";
    public decimal DefaultTaxRate { get; set; }
    public string? LogoRelativePath { get; set; }
    public string? ReceiptFooter { get; set; }
    public Guid StoreId { get; set; }
}

public sealed partial class Product
{
    public int? DefaultSupplierId { get; internal set; }
    public string? Barcode { get; internal set; }
    public decimal WeightedCost { get; internal set; }
    public decimal LastPurchaseCost { get; internal set; }
    public decimal SalePrice { get; internal set; }
    public string? ImageRelativePath { get; internal set; }
}

public sealed class ProductPriceHistory
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int EmployeeId { get; set; }
    public decimal OldCost { get; set; }
    public decimal NewCost { get; set; }
    public decimal OldSalePrice { get; set; }
    public decimal NewSalePrice { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }
}

public sealed partial class StockMovement
{
    public decimal UnitCostSnapshot { get; internal set; }
    public string? SourceDocumentType { get; internal set; }
    public int? SourceDocumentId { get; internal set; }
    public int? SourceLineId { get; internal set; }
}

public sealed class SalesInvoice
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public int? CustomerId { get; set; }
    public int EmployeeId { get; set; }
    public decimal GrossSubtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TotalCogs { get; set; }
    public Guid RequestId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SalesInvoiceItem
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public int ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public string ProductSkuSnapshot { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitSalePrice { get; set; }
    public decimal DiscountShare { get; set; }
    public decimal TaxShare { get; set; }
    public decimal UnitCostSnapshot { get; set; }
    public decimal LineNetTotal { get; set; }
    public decimal LineGrossProfit { get; set; }
}

public sealed class SalesReturn
{
    public int Id { get; set; }
    public string ReturnNumber { get; set; } = "";
    public int OriginalInvoiceId { get; set; }
    public int EmployeeId { get; set; }
    public decimal RefundTotal { get; set; }
    public decimal RestoredCogs { get; set; }
    public string? Reason { get; set; }
    public Guid RequestId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SalesReturnItem
{
    public int Id { get; set; }
    public int SalesReturnId { get; set; }
    public int OriginalInvoiceItemId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal DiscountShareRefund { get; set; }
    public decimal TaxShareRefund { get; set; }
    public decimal UnitCostSnapshot { get; set; }
    public decimal LineRefundTotal { get; set; }
}

public sealed class PurchaseOrder
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public int SupplierId { get; set; }
    public int EmployeeId { get; set; }
    public PurchaseOrderStatus Status { get; set; }
    public decimal TotalCost { get; set; }
    public Guid RequestId { get; set; }
    public DateTime OrderedAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
}

public sealed class PurchaseOrderItem
{
    public int Id { get; set; }
    public int PurchaseOrderId { get; set; }
    public int ProductId { get; set; }
    public int OrderedQty { get; set; }
    public int ReceivedQty { get; set; }
    public decimal UnitCost { get; set; }
}

public sealed class Payment
{
    public int Id { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public Guid RequestId { get; set; }
    public DateTime PaidAt { get; set; }
    public int? CustomerId { get; set; }
    public int? SupplierId { get; set; }
    public int? SalesInvoiceId { get; set; }
    public int? PurchaseOrderId { get; set; }
}

public sealed class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public int LeadTimeDays { get; set; }
}

public sealed class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Note { get; set; }
}

public sealed class Expense
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly Day { get; set; }
    public string? Note { get; set; }
    public Guid RequestId { get; set; }
}

public sealed class Employee
{
    public int Id { get; set; }
    public Guid AccountId { get; set; }
    public string FullName { get; set; } = "";
    public EmployeeRole Role { get; set; }
    public int PermissionsMask { get; set; }
    public bool IsActive { get; set; }
}

public sealed class AuditLog
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string Action { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string Summary { get; set; } = "";
    public DateTime OccurredAt { get; set; }
}
