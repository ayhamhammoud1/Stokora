using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    [Fact]
    public async Task ActiveSessionOpensOnlyItsOwnDatabaseAndRevokesPriorWorkspace()
    {
        var auth = new AuthSessionService(folder);
        var password = Guid.NewGuid().ToString();
        var first = await auth.RegisterAsync("first", password, "First");
        var a = auth.OpenCurrentStore(first);
        a.SaveCategory(null, "First shop");
        var next = await auth.RegisterAsync("second", password, "Second");
        var b = auth.OpenCurrentStore(next);
        Assert.NotEqual(a.DatabasePath, b.DatabasePath);
        Assert.Empty(b.Categories());
        Assert.Throws<UnauthorizedAccessException>(() => auth.OpenCurrentStore(first));
        Assert.Throws<UnauthorizedAccessException>(() => auth.OpenCurrentStore(next with { IsDemo = true }));
        Assert.Throws<UnauthorizedAccessException>(() => a.SaveCategory(null, "Stale"));
        var again = await auth.SignInAsync("first", password);
        Assert.Equal("First shop", Assert.Single(auth.OpenCurrentStore(again).Categories()).Name);
        await auth.SignOutAsync();
        Assert.Throws<UnauthorizedAccessException>(() => auth.OpenCurrentStore(again));
    }

    [Fact]
    public async Task MovementPermissionsAreCheckedOnWriteAndOnRoleChange()
    {
        var auth = new AuthSessionService(folder);
        var owner = auth.OpenCurrentStore(await auth.StartDemoSessionAsync());
        var product = owner.Products().First(x => x.Balance > 0 && !x.Archived);
        MovementInput Move(MovementKind kind) => new(product.Id, kind, 1, owner.Today, "", Guid.NewGuid());
        var cash = auth.OpenCurrentStore(await auth.SwitchDemoRoleAsync(EmployeeRole.Cashier));
        Assert.Throws<UnauthorizedAccessException>(() => owner.Products());
        Assert.Equal([MovementKind.Sale], Enum.GetValues<MovementKind>().Where(cash.Allows));
        foreach (var kind in Enum.GetValues<MovementKind>().Where(k => k != MovementKind.Sale))
            Assert.Throws<UnauthorizedAccessException>(() => cash.Record(Move(kind)));
        Assert.Throws<UnauthorizedAccessException>(() => cash.SaveCategory(null, "Denied"));
        Assert.Throws<UnauthorizedAccessException>(() => cash.Backup(FileAt("denied.db")));
        cash.Record(Move(MovementKind.Sale));
        var clerk = auth.OpenCurrentStore(await auth.SwitchDemoRoleAsync(EmployeeRole.InventoryClerk));
        Assert.Throws<UnauthorizedAccessException>(() => cash.Record(Move(MovementKind.Sale)));
        Assert.Throws<UnauthorizedAccessException>(() => clerk.Record(Move(MovementKind.Sale)));
        Assert.Throws<UnauthorizedAccessException>(() => clerk.Record(Move(MovementKind.Return)));
        clerk.Record(Move(MovementKind.Receipt));
        Assert.Equal(product.Balance, clerk.Products().Single(x => x.Id == product.Id).Balance);
        var manager = auth.OpenCurrentStore(await auth.SwitchDemoRoleAsync(EmployeeRole.Manager));
        Assert.True(manager.Allows(MovementKind.Return));
        Assert.False(manager.Allows(MovementKind.Opening));
    }
}
