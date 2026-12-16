using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Stokora.Core;

namespace Stokora.Data;

public sealed partial class InventoryDb
{
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
    public DbSet<ProductPriceHistory> ProductPriceHistory => Set<ProductPriceHistory>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceItem> SalesInvoiceItems => Set<SalesInvoiceItem>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Store money as integer minor units and average costs/rates at six decimals.
    private static ValueConverter<decimal, long> FixedPoint(decimal scale) => new(
        value => checked((long)decimal.Round(value * scale, 0, MidpointRounding.AwayFromZero)),
        value => value / scale);

    private static void ConfigureCommerce(ModelBuilder model)
    {
        var money = FixedPoint(100m);
        var precise = FixedPoint(1_000_000m);

        model.Entity<StoreSettings>(entity =>
        {
            entity.Property(x => x.DefaultTaxRate).HasConversion(precise);
            entity.HasIndex(x => x.StoreId).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_StoreSettings_Valid", "Id = 1"));
        });

        model.Entity<Product>(entity =>
        {
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => x.DefaultSupplierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.Barcode).IsUnique();
            entity.Property(x => x.WeightedCost).HasConversion(precise);
            entity.Property(x => x.LastPurchaseCost).HasConversion(precise);
            entity.Property(x => x.SalePrice).HasConversion(money);
            entity.ToTable(t => t.HasCheckConstraint("CK_Products_Valid", "WeightedCost >= 0 AND LastPurchaseCost >= 0 AND SalePrice >= 0"));
        });

        model.Entity<ProductPriceHistory>(entity =>
        {
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.OldCost).HasConversion(precise);
            entity.Property(x => x.NewCost).HasConversion(precise);
            entity.Property(x => x.OldSalePrice).HasConversion(money);
            entity.Property(x => x.NewSalePrice).HasConversion(money);
        });

        model.Entity<StockMovement>(entity =>
        {
            entity.Property(x => x.UnitCostSnapshot).HasConversion(precise);
        });

        model.Entity<SalesInvoice>(entity =>
        {
            entity.HasIndex(x => x.InvoiceNumber).IsUnique();
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.GrossSubtotal).HasConversion(money);
            entity.Property(x => x.DiscountAmount).HasConversion(money);
            entity.Property(x => x.TaxAmount).HasConversion(money);
            entity.Property(x => x.NetTotal).HasConversion(money);
            entity.Property(x => x.TotalCogs).HasConversion(money);
            entity.HasIndex(x => x.RequestId).IsUnique();
        });

        model.Entity<SalesInvoiceItem>(entity =>
        {
            entity.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.UnitSalePrice).HasConversion(money);
            entity.Property(x => x.DiscountShare).HasConversion(money);
            entity.Property(x => x.TaxShare).HasConversion(money);
            entity.Property(x => x.UnitCostSnapshot).HasConversion(precise);
            entity.Property(x => x.LineNetTotal).HasConversion(money);
            entity.Property(x => x.LineGrossProfit).HasConversion(money);
            entity.ToTable(t => t.HasCheckConstraint("CK_SalesInvoiceItems_Valid", "Quantity > 0"));
        });

        model.Entity<SalesReturn>(entity =>
        {
            entity.HasIndex(x => x.ReturnNumber).IsUnique();
            entity.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.RefundTotal).HasConversion(money);
            entity.Property(x => x.RestoredCogs).HasConversion(money);
            entity.HasIndex(x => x.RequestId).IsUnique();
        });

        model.Entity<SalesReturnItem>(entity =>
        {
            entity.HasOne<SalesReturn>().WithMany().HasForeignKey(x => x.SalesReturnId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesInvoiceItem>().WithMany().HasForeignKey(x => x.OriginalInvoiceItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.DiscountShareRefund).HasConversion(money);
            entity.Property(x => x.TaxShareRefund).HasConversion(money);
            entity.Property(x => x.UnitCostSnapshot).HasConversion(precise);
            entity.Property(x => x.LineRefundTotal).HasConversion(money);
            entity.ToTable(t => t.HasCheckConstraint("CK_SalesReturnItems_Valid", "Quantity > 0"));
        });

        model.Entity<PurchaseOrder>(entity =>
        {
            entity.HasIndex(x => x.OrderNumber).IsUnique();
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.TotalCost).HasConversion(money);
            entity.HasIndex(x => x.RequestId).IsUnique();
        });

        model.Entity<PurchaseOrderItem>(entity =>
        {
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.UnitCost).HasConversion(precise);
            entity.ToTable(t => t.HasCheckConstraint("CK_PurchaseOrderItems_Valid", "OrderedQty > 0 AND ReceivedQty BETWEEN 0 AND OrderedQty"));
        });

        model.Entity<Payment>(entity =>
        {
            entity.Property(x => x.Amount).HasConversion(money);
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_Payments_Valid", "Amount > 0 AND Method BETWEEN 1 AND 3 AND ((SalesInvoiceId IS NOT NULL AND PurchaseOrderId IS NULL AND SupplierId IS NULL) OR (PurchaseOrderId IS NOT NULL AND SalesInvoiceId IS NULL AND CustomerId IS NULL) OR (SalesInvoiceId IS NULL AND PurchaseOrderId IS NULL AND (CustomerId IS NULL) <> (SupplierId IS NULL)))"));
        });

        model.Entity<Supplier>(entity =>
        {
        });

        model.Entity<Customer>(entity =>
        {
        });

        model.Entity<Expense>(entity =>
        {
            entity.Property(x => x.Amount).HasConversion(money);
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Expenses_Valid", "Amount > 0"));
        });

        model.Entity<Employee>(entity =>
        {
            entity.HasIndex(x => x.AccountId).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Employees_Valid", "Role BETWEEN 1 AND 4 AND PermissionsMask BETWEEN 0 AND 16383"));
        });

        model.Entity<AuditLog>(entity =>
        {
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
