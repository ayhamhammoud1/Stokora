using Stokora.Core;
using Stokora.Core.Contracts;
using Stokora.Data;

namespace Stokora.Tests;

public sealed partial class FoundationTests
{
    private static CreateEmployeeAccountCommand Staff(string username) =>
        new(username, Guid.NewGuid().ToString(), "Employee", EmployeeRole.Cashier,
            RolePermissions.Read(RolePermissions.DefaultMask(EmployeeRole.Cashier)), Guid.NewGuid());

    [Fact]
    public async Task StaffSharesOnlyItsStoreAndLosesAccessAfterRevocation()
    {
        var auth = new AuthSessionService(folder);
        var owner = await auth.RegisterAsync("store1", Guid.NewGuid().ToString(), "Alex");
        var service = new EmployeeService(auth);
        var cmd = Staff("counter1");
        var id = await service.CreateEmployeeAsync(cmd);
        Assert.Equal(id, await service.CreateEmployeeAsync(cmd));
        await Assert.ThrowsAsync<RuleException>(() => service.CreateEmployeeAsync(Staff("COUNTER1")));
        var employee = (await service.GetEmployeesAsync()).Single(x => x.Id == id);
        Assert.Equal(cmd.Username,employee.Username);
        var other = new AuthSessionService(folder);
        await other.RegisterAsync("store2",Guid.NewGuid().ToString(),"Alex");
        Assert.Single(await new EmployeeService(other).GetEmployeesAsync());
        var staff = await other.SignInAsync(cmd.Username,cmd.Password);
        Assert.Equal(owner.StoreId,staff.StoreId);
        var store = other.OpenCurrentStore(staff);
        var catalog = new ProductCatalogService(other);
        Assert.Empty(store.Products());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new EmployeeService(other).GetEmployeesAsync());
        await service.UpdatePermissionsAsync(new(id, cmd.Role, cmd.CustomPermissions, false, Guid.NewGuid()));
        Assert.Throws<UnauthorizedAccessException>(() => store.Products());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.QueryAsync(new()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => other.SignInAsync(cmd.Username,cmd.Password));
        var audit = await service.GetAuditLogsAsync();
        Assert.Equal(2,audit.TotalCount);
        Assert.All(audit.Items, x => Assert.Equal(id.ToString(), x.Summary));
    }

    [Fact]
    public async Task EmployeeManagementCannotCreateAnOwnerOrChangeOwnerOrWriteInDemo()
    {
        var auth = new AuthSessionService(folder);
        var owner = await auth.RegisterAsync("shop", Guid.NewGuid().ToString(), "Owner");
        var service = new EmployeeService(auth);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateEmployeeAsync(Staff("fake") with { Role = EmployeeRole.Owner }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UpdatePermissionsAsync(
            new(owner.EmployeeId,EmployeeRole.Manager,owner.Permissions,false,Guid.NewGuid())));
        await auth.StartDemoSessionAsync();
        await Assert.ThrowsAsync<RuleException>(() => new EmployeeService(auth).CreateEmployeeAsync(Staff("fake")));
        for (int i=0; i<=RolePermissions.All; i++) Assert.Equal(i,RolePermissions.ToMask(RolePermissions.Read(i)));
    }
}
