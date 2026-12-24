using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task LegacyOwnersKeepSeparateStoresAndStableIdentities()
    {
        var password = Guid.NewGuid().ToString();
        using (var conn = new SqliteConnection($"Data Source={FileAt("accounts.db")}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE Accounts(NameKey TEXT PRIMARY KEY,Username TEXT NOT NULL,Salt BLOB NOT NULL,
                    Hash BLOB NOT NULL,Iterations INTEGER NOT NULL,StoreFile TEXT NOT NULL UNIQUE);
                INSERT INTO Accounts VALUES ('FIRST','First',$salt,$hash,600000,'magaza.db');
                INSERT INTO Accounts VALUES ('NEXT','Next',$salt,$hash,600000,'magaza-b.db');
                """;
            var salt = RandomNumberGenerator.GetBytes(16);
            cmd.Parameters.AddWithValue("$salt", salt);
            cmd.Parameters.AddWithValue("$hash", Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32));
            cmd.ExecuteNonQuery();
        }
        var auth = new AuthSessionService(folder);
        var first = await auth.SignInAsync("first", password);
        var second = await auth.SignInAsync("Next", password);
        Assert.NotEqual(first.StoreId, second.StoreId);
        Assert.NotEqual(first.AccountId, second.AccountId);
        Assert.Equal(EmployeeRole.Owner, first.Role);
        Assert.Equal(EmployeeRole.Owner, second.Role);
        Assert.Single(Directory.GetFiles(folder,"accounts.db.pre-upgrade-*.db"));
        Assert.Equal(first, await new AuthSessionService(folder).SignInAsync(" FIRST ", password));
        Assert.False(first.IsDemo);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => auth.SwitchDemoRoleAsync(EmployeeRole.Cashier));
        Assert.Equal(second, auth.CurrentSession);
        await Assert.ThrowsAsync<RuleException>(() => auth.SignInAsync("Next", "badpassword"));
        Assert.Null(auth.CurrentSession);
    }

    [Fact]
    public async Task DemoRolesAreIsolatedAndCannotBeSwitchedAfterLogout()
    {
        var auth = new AuthSessionService(folder);
        var owner = await auth.StartDemoSessionAsync();
        Assert.True(owner.IsDemo && owner.Permissions.CanViewCostAndProfit);
        var cashier = await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier);
        Assert.Equal(owner.StoreId, cashier.StoreId);
        Assert.True(cashier.Permissions.CanSellPos);
        Assert.False(cashier.Permissions.CanViewCostAndProfit || cashier.Permissions.CanBackupAndRestore);
        var clerk = await auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk);
        Assert.True(clerk.Permissions.CanManageInventory);
        Assert.False(clerk.Permissions.CanSellPos);
        Assert.Equal(50, new InventoryStore(FileAt("demo.db")).Products().Count);
        Assert.False(File.Exists(FileAt("accounts.db")));
        await auth.SignOutAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => auth.SwitchDemoRoleAsync(EmployeeRole.Owner));
        Assert.Null(auth.CurrentSession);
    }

    [Fact]
    public async Task StaffAccountIsBoundToOneStoreAndMustBeActive()
    {
        var auth = new AuthSessionService(folder);
        var password = Guid.NewGuid().ToString();
        var owner = await auth.RegisterAsync("shop", password, "Owner Name");
        var staffId = Guid.NewGuid();
        using (var conn = new SqliteConnection($"Data Source={FileAt("accounts.db")}"))
        {
            conn.Open();
            using var command = conn.CreateCommand();
            command.CommandText = """
                INSERT INTO Accounts SELECT 'STAFF','Staff',Salt,Hash,Iterations,$id,StoreId,0 FROM Accounts WHERE NameKey='SHOP';
                """;
            command.Parameters.AddWithValue("$id", staffId);
            command.ExecuteNonQuery();
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => auth.SignInAsync("staff", password));
        using var db = new InventoryDb(InventoryDb.Options(FileAt("magaza.db")));
        var employee = new Employee { AccountId = staffId, Role = EmployeeRole.Cashier, IsActive = true,
            FullName = "Staff", PermissionsMask = RolePermissions.DefaultMask(EmployeeRole.Cashier) };
        db.Employees.Add(employee);
        db.SaveChanges();
        var staff = await auth.SignInAsync("Staff", password);
        Assert.Equal(owner.StoreId, staff.StoreId);
        Assert.False(staff.Permissions.CanViewCostAndProfit);
        Assert.Throws<UnauthorizedAccessException>(() => new LocalAccounts(folder).SignIn("staff", password));
        employee.IsActive = false;
        db.SaveChanges();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => auth.SignInAsync("staff", password));
        Assert.Null(auth.CurrentSession);
    }
}
