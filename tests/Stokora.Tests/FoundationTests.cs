using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("Stokora-v2-").FullName;
    private string FileAt(string name) => Path.Combine(folder, name);

    [Fact]
    public void UpgradeKeepsHistoryAndMakesOneRecoverableSnapshot()
    {
        var path = FileAt("magaza.db");
        using (var old = new InventoryDb(InventoryDb.Options(path)))
        {
            old.GetService<IMigrator>().Migrate("20261211164112_InitialInventory");
            old.Database.ExecuteSqlRaw("""
                INSERT INTO Categories VALUES(1,'Tea','TEA');
                INSERT INTO Products VALUES(3,'Green tea','T1',1,2,1,0,'2026-12-01');
                INSERT INTO StockMovements VALUES(1,3,0,10,10,'2026-12-01','initial','60CDC388-E312-4E57-B9F3-541F09435E52');
                INSERT INTO StockMovements VALUES(2,3,2,4,-4,'2026-12-02','sale','E221FC94-DBAF-4289-901D-3CDAB555068D');
                """);
        }
        var store = new InventoryStore(path);
        store.Initialize();
        store.Initialize();
        Assert.Equal(6, Assert.Single(store.Products()).Balance);
        using var current = new InventoryDb(InventoryDb.Options(path));
        Assert.Equal(StockMovementKind.Sale, current.StockMovements.Single(x => x.Id == 2).Kind.ToContract());
        Assert.Empty(current.Database.GetPendingMigrations());
        using var copy = new InventoryDb(InventoryDb.Options(Assert.Single(Directory.GetFiles(folder, "*.bak"))));
        Assert.Single(copy.Database.GetAppliedMigrations());
        Assert.Equal(2, copy.StockMovements.Count());
        foreach (var kind in Enum.GetValues<MovementKind>())
            Assert.Equal(kind, kind.ToContract().ToDomain());
    }

    [Fact]
    public void IntegerStoragePreservesRatesAndRejectsDuplicateExpense()
    {
        using var db = new InventoryDb(InventoryDb.Options(FileAt("finance.db")));
        db.Database.Migrate();
        var id = Guid.NewGuid();
        db.Expenses.Add(new Expense { Amount = 9.995m, RequestId = id });
        db.StoreSettings.Add(new StoreSettings { Id = 1, DefaultTaxRate = 0.123456m, StoreId = Guid.NewGuid() });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        Assert.Equal(10m, db.Expenses.Single().Amount);
        Assert.Equal(0.123456m, db.StoreSettings.Single().DefaultTaxRate);
        db.Expenses.Add(new Expense { Amount = 5, RequestId = id });
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, true);
    }
}
