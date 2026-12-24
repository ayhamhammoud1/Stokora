using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

/// <summary>One instance per desktop session. Never accept a store path or a role from a sign-in form.</summary>
public sealed class AuthSessionService(string directory) : IAuthSessionService
{
    // Inventory-only fixtures can opt out of populating sales documents.
    public bool IncludeDemoCommerce { get; init; } = true;
    private readonly LocalAccounts accounts = new(directory);
    private readonly SemaphoreSlim gate = new(1, 1);
    private sealed record Workspace(UserSessionDto Session, string Path);
    private volatile Workspace? active;

    public InventoryStore OpenCurrentStore(UserSessionDto session)
    {
        var workspace = active;
        if (workspace is null || !ReferenceEquals(workspace.Session, session)) throw new UnauthorizedAccessException();
        return new InventoryStore(workspace.Path)
        {
            SessionAccess = () =>
            {
                if (!ReferenceEquals(active, workspace)) throw new UnauthorizedAccessException();
                if (!session.IsDemo && session.Role != EmployeeRole.Owner)
                {
                    using var db = new InventoryDb(InventoryDb.Options(workspace.Path));
                    var mask = RolePermissions.ToMask(session.Permissions);
                    if (!db.Employees.AsNoTracking().Any(e => e.Id == session.EmployeeId &&
                        e.AccountId == session.AccountId && e.IsActive && e.Role == session.Role && e.PermissionsMask == mask))
                        throw new UnauthorizedAccessException();
                }
                return session.Permissions;
            }
        };
    }

    // Hold the session stable until the SQLite operation has completed, including its commit.
    internal async Task<T> InSessionAsync<T>(UserSessionDto expected, Func<InventoryStore,T> operation, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var store = OpenCurrentStore(expected);
            return await Task.Run(() => operation(store), token).ConfigureAwait(false);
        }
        finally { gate.Release(); }
    }

    public UserSessionDto? CurrentSession => active?.Session;

    public Task<UserSessionDto> RegisterAsync(string username, string password, string fullName,
        CancellationToken cancellationToken = default) =>
        Transition(() => Start(accounts.Register(username, password), fullName), cancellationToken);

    public Task<UserSessionDto> SignInAsync(string username, string password,
        CancellationToken cancellationToken = default) =>
        Transition(() => Start(accounts.Authenticate(username, password), null), cancellationToken);

    public Task<UserSessionDto> StartDemoSessionAsync(CancellationToken cancellationToken = default) =>
        Transition(() => Demo(EmployeeRole.Owner), cancellationToken);

    public Task<UserSessionDto> SwitchDemoRoleAsync(EmployeeRole role, CancellationToken cancellationToken = default) =>
        Transition(() => Demo(role), cancellationToken, demoOnly: true);

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { active = null; }
        finally { gate.Release(); }
    }

    private async Task<UserSessionDto> Transition(Func<Workspace> operation, CancellationToken token, bool demoOnly = false)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (demoOnly && CurrentSession?.IsDemo != true) throw new UnauthorizedAccessException();
            // SQLite and password derivation are synchronous. Once started, finish the transaction.
            if (!demoOnly) active = null;
            var next = await Task.Run(operation, token).ConfigureAwait(false);
            active = next;
            return next.Session;
        }
        finally { gate.Release(); }
    }

    private Workspace Demo(EmployeeRole role)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        var account = new StoreAccount($"demo-{role}", "demo.db",
            new Guid((int)role, 0, 0, new byte[8]), new Guid("1ff41d7d-8be0-4572-abc7-8c85213a56d8"),
            role == EmployeeRole.Owner);
        return Start(account, role.ToString(), role);
    }

    private Workspace Start(StoreAccount account, string? fullName, EmployeeRole? demoRole = null)
    {
        bool demo = demoRole.HasValue;
        var file = account.StoreFile;
        if (Path.GetFileName(file) != file || !file.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
            || (!demo && !file.StartsWith("magaza", StringComparison.Ordinal)))
            throw new InvalidDataException("Invalid store file.");
        var path = Path.Combine(directory, file);
        new InventoryStore(path).Initialize(demo);
        using var db = new InventoryDb(InventoryDb.Options(path));
        using var tx = db.Database.BeginTransaction();
        var settings = db.StoreSettings.SingleOrDefault();
        if (settings is null && (account.IsOwner || demo))
        {
            settings = new StoreSettings { Id = 1, StoreId = account.StoreId, StoreName = demo ? "Stokora Demo" : account.Username,
                CurrencyCode = "TRY", CurrencySymbol = "₺" };
            db.StoreSettings.Add(settings);
        }
        if (settings is null || settings.StoreId != account.StoreId) throw new UnauthorizedAccessException();

        var employee = db.Employees.SingleOrDefault(x => x.AccountId == account.AccountId);
        if (employee is null && (demo || account.IsOwner))
        {
            var role = demoRole ?? EmployeeRole.Owner;
            employee = new Employee { AccountId = account.AccountId, IsActive = true, Role = role,
                FullName = string.IsNullOrWhiteSpace(fullName) ? account.Username : fullName.Trim(),
                PermissionsMask = RolePermissions.DefaultMask(role) };
            db.Employees.Add(employee);
        }
        if (employee is null || !employee.IsActive || account.IsOwner != (employee.Role == EmployeeRole.Owner)
            || (demo && employee.Role != demoRole)) throw new UnauthorizedAccessException();

        var permissions = RolePermissions.Read(demo ? RolePermissions.DefaultMask(employee.Role) : employee.PermissionsMask);
        db.SaveChanges();
        using var images = new DemoImages(path, settings.StoreId);
        if (demo && IncludeDemoCommerce && employee.Role == EmployeeRole.Owner)
            DemoCommerce.Seed(db, employee.Id, settings, images, DateTime.Now);
        tx.Commit();
        images.Commit();
        return new(new(account.AccountId, account.StoreId, demo, employee.Id, account.Username, employee.FullName,
            employee.Role, permissions, new(settings.StoreId, settings.StoreName, settings.CurrencyCode,
                settings.CurrencySymbol, settings.DefaultTaxRate, settings.LogoRelativePath, settings.ReceiptFooter)), path);
    }
}
