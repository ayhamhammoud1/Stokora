using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Stokora.Core;

namespace Stokora.Data;

public sealed partial class InventoryDb(DbContextOptions<InventoryDb> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        ConfigureCommerce(model);
        model.Entity<AuditLog>().HasIndex(a => a.Action);
        model.Entity<AuditLog>().HasIndex(a => new { a.OccurredAt, a.Id });
        model.Entity<StockMovement>().HasIndex(m => new { m.SourceDocumentType, m.SourceDocumentId, m.Kind });
        model.Entity<StockMovement>().HasIndex(m => new { m.Day, m.Id });
        model.Entity<SalesInvoice>().HasIndex(i => new { i.CreatedAt, i.Id });
        model.Entity<SalesReturn>().HasIndex(r => r.CreatedAt);
        model.Entity<Expense>().HasIndex(e => new { e.Day, e.Id });
        model.Entity<PurchaseOrder>().HasIndex(o => new { o.OrderedAt, o.Id });
        model.Entity<Product>().HasIndex(p => new { p.Archived, p.Name });
        model.Entity<Category>().HasIndex(category => category.NameKey).IsUnique();
        model.Entity<Category>().Property(category => category.Name).HasMaxLength(60);
        model.Entity<Product>().HasIndex(product => product.Sku).IsUnique();
        model.Entity<Product>().Property(product => product.Sku).HasMaxLength(32);
        model.Entity<Product>().Property(product => product.Name).HasMaxLength(100);
        model.Entity<Product>().HasOne<Category>().WithMany().HasForeignKey(product => product.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<Product>().ToTable(table =>
            table.HasCheckConstraint("CK_Product_Thresholds", "\"LowLimit\" >= 0 AND \"SafetyStock\" >= 0"));
        model.Entity<StockMovement>().HasOne<Product>().WithMany().HasForeignKey(movement => movement.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<StockMovement>().HasIndex(movement => movement.RequestId).IsUnique();
        model.Entity<StockMovement>().HasIndex(movement => new { movement.ProductId, movement.Day, movement.Id });
        model.Entity<StockMovement>().Property(movement => movement.Note).HasMaxLength(240);
        model.Entity<StockMovement>().ToTable(table => table.HasCheckConstraint("CK_StockMovement_Delta",
            "\"Quantity\" BETWEEN 1 AND 1000000 AND \"Kind\" BETWEEN 0 AND 5 AND " +
            "\"Delta\" = CASE WHEN \"Kind\" IN (2,5) THEN -\"Quantity\" ELSE \"Quantity\" END"));
    }

    public static DbContextOptions<InventoryDb> Options(string path) => new DbContextOptionsBuilder<InventoryDb>()
        .UseSqlite(new SqliteConnectionStringBuilder
        {
            DataSource = path, ForeignKeys = true, DefaultTimeout = 10
        }.ConnectionString).Options;
}

public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<InventoryDb>
{
    public InventoryDb CreateDbContext(string[] args) => new(InventoryDb.Options("stokora-design.db"));
}
