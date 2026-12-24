using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;

namespace Stokora.Data;

public sealed class EmployeeService(AuthSessionService auth) : IEmployeeService
{
    private readonly CommerceSession scope = new(auth);
    private sealed record StaffRegistration(string Username, string FullName, EmployeeRole Role, int Mask);

    private void RequireAdmin()
    {
        Require(scope.Access.CanManageEmployees);
        if (scope.User.IsDemo) throw new RuleException(Words.Get("Staff.Demo"));
    }

    private int Grant(EmployeeRole role, PermissionSet permissions)
    {
        Require(Enum.IsDefined(role) && role != EmployeeRole.Owner);
        var mask = RolePermissions.ToMask(permissions);
        Require((mask & ~RolePermissions.ToMask(scope.Access)) == 0);
        if (scope.User.Role != EmployeeRole.Owner)
            Require(!permissions.CanManageEmployees && !permissions.CanBackupAndRestore);
        return mask;
    }

    // Attach only the account database next to this authenticated store. No attachment is pooled.
    private static SqliteConnection OpenWithAccounts(InventoryStore store)
    {
        var accountPath = Path.Combine(Path.GetDirectoryName(store.DatabasePath)!, "accounts.db");
        if (!File.Exists(accountPath)) throw new UnauthorizedAccessException();
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = store.DatabasePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false, ForeignKeys = true
        }.ConnectionString);
        try
        {
            connection.Open();
            using var attach = connection.CreateCommand();
            attach.CommandText = "ATTACH DATABASE $path AS identitydb";
            attach.Parameters.AddWithValue("$path",accountPath);
            attach.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(CancellationToken cancellationToken = default) =>
        auth.InSessionAsync<IReadOnlyList<EmployeeDto>>(scope.User, store =>
        {
            Require(scope.Access.CanManageEmployees);
            using var db = store.Open();
            scope.CheckAccess(db);
            var names = new Dictionary<Guid,string>();
            if (!scope.User.IsDemo)
            {
                using var connection = OpenWithAccounts(store);
                using var lookup = connection.CreateCommand();
                lookup.CommandText = "SELECT AccountId, Username FROM identitydb.Accounts WHERE StoreId=$store";
                lookup.Parameters.AddWithValue("$store", scope.User.StoreId);
                using var reader = lookup.ExecuteReader();
                while (reader.Read()) names.Add(reader.GetGuid(0),reader.GetString(1));
            }
            return db.Employees.AsNoTracking().OrderBy(e => e.FullName).ThenBy(e => e.Id).ToArray()
                .Select(e => new EmployeeDto(e.Id, e.AccountId, names.GetValueOrDefault(e.AccountId, scope.User.IsDemo ? $"demo-{e.Role}" : ""),
                    e.FullName, e.Role, RolePermissions.Read(e.PermissionsMask), e.IsActive)).ToArray();
        }, cancellationToken);

    public Task<int> CreateEmployeeAsync(CreateEmployeeAccountCommand cmd, CancellationToken cancellationToken = default) =>
        auth.InSessionAsync(scope.User, store =>
        {
            RequireAdmin();
            var mask = Grant(cmd.Role,cmd.CustomPermissions);
            var name = Text(cmd.FullName,100);
            var login = LocalAccounts.Credentials(cmd.Username,cmd.Password);
            using var connection = OpenWithAccounts(store);
            using var tx = connection.BeginTransaction(deferred: false);
            using var db = new InventoryDb(new DbContextOptionsBuilder<InventoryDb>().UseSqlite(connection).Options);
            db.Database.UseTransaction(tx);
            scope.CheckAccess(db);
            // The request log deliberately excludes credentials, including password-derived values.
            var registration = new StaffRegistration(login.Username,name,cmd.Role,mask);
            int result = scope.Once(db,cmd.RequestId,registration,() =>
            {
                var id = Guid.NewGuid();
                using var insert = connection.CreateCommand();
                insert.Transaction = tx;
                insert.CommandText = """
                    INSERT INTO identitydb.Accounts(NameKey,Username,Salt,Hash,Iterations,AccountId,StoreId,IsOwner)
                    SELECT $key,$name,$salt,$hash,$iterations,$id,StoreId,0 FROM identitydb.Stores
                    WHERE StoreId=$store AND StoreFile=$file
                    """;
                insert.Parameters.AddWithValue("$key",login.NameKey);
                insert.Parameters.AddWithValue("$name",login.Username);
                insert.Parameters.AddWithValue("$salt",login.Salt);
                insert.Parameters.AddWithValue("$hash",login.Hash);
                insert.Parameters.AddWithValue("$iterations",login.Iterations);
                insert.Parameters.AddWithValue("$id",id);
                insert.Parameters.AddWithValue("$store",scope.User.StoreId);
                insert.Parameters.AddWithValue("$file",Path.GetFileName(store.DatabasePath));
                try { Require(insert.ExecuteNonQuery() == 1); }
                catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
                { throw new RuleException(Words.Get("Bu kullanıcı adı alınmış.")); }
                var employee = new Employee { AccountId = id, FullName = name, Role = cmd.Role, IsActive = true, PermissionsMask = mask };
                db.Employees.Add(employee);
                db.SaveChanges();
                return employee.Id;
            });
            tx.Commit();
            return result;
        },cancellationToken);

    public Task UpdatePermissionsAsync(UpdateEmployeePermissionsCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            RequireAdmin();
            var mask = Grant(cmd.Role, cmd.Permissions);
            return scope.Once(db,cmd.RequestId,cmd,() =>
            {
                var employee = db.Employees.Find(cmd.EmployeeId) ?? throw CheckoutPricing.Error("Fields");
                Require(employee.Role != EmployeeRole.Owner && employee.Id != scope.User.EmployeeId);
                if (scope.User.Role != EmployeeRole.Owner)
                    Require((employee.PermissionsMask & ~RolePermissions.ToMask(scope.Access)) == 0 &&
                        !RolePermissions.Read(employee.PermissionsMask).CanManageEmployees);
                employee.Role = cmd.Role;
                employee.PermissionsMask = mask;
                employee.IsActive = cmd.IsActive;
                db.SaveChanges();
                return employee.Id;
            });
        }, cancellationToken);

    public Task<PagedResult<AuditLogRowDto>> GetAuditLogsAsync(int pageNumber = 1, int pageSize = 30,
        CancellationToken cancellationToken = default) => scope.Read(db =>
    {
        Require(scope.Access.CanManageEmployees);
        var skip = Offset(pageNumber,pageSize);
        var rows = (from a in db.AuditLogs join e in db.Employees on a.EmployeeId equals e.Id
                    orderby a.OccurredAt descending, a.Id descending select new { Log = a, e.FullName })
                    .Skip(skip).Take(pageSize).ToArray();
        return new PagedResult<AuditLogRowDto>(rows.Select(x => new AuditLogRowDto(x.Log.Id, x.Log.OccurredAt,
            x.FullName, x.Log.Action.Split('/')[0], x.Log.EntityName, x.Log.Summary.Split('/')[0])).ToArray(),
            db.AuditLogs.Count(), pageNumber, pageSize);
    }, cancellationToken);
}
