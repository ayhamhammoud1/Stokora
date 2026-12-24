using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

// The same authenticated workspace and SQLite snapshot are used throughout each operation.
internal sealed class CommerceSession(AuthSessionService auth)
{
    internal UserSessionDto User { get; } = auth.CurrentSession ?? throw new UnauthorizedAccessException();
    internal PermissionSet Access => User.Permissions;

    internal static void Require(bool allowed)
    {
        if (!allowed) throw new UnauthorizedAccessException();
    }

    internal Task<T> Read<T>(Func<InventoryDb,T> read, CancellationToken token) =>
        auth.InSessionAsync(User, store =>
        {
            using var db = store.Open();
            db.Database.OpenConnection();
            using var tx = ((SqliteConnection)db.Database.GetDbConnection()).BeginTransaction(deferred: true);
            db.Database.UseTransaction(tx);
            CheckAccess(db);
            var value = read(db);
            tx.Commit();
            return value;
        }, token);

    internal Task<T> Write<T>(Func<InventoryDb,T> write, CancellationToken token) =>
        auth.InSessionAsync(User, store => store.Write(db =>
        {
            CheckAccess(db);
            return write(db);
        }), token);

    internal void CheckAccess(InventoryDb db)
    {
        var employee = db.Employees.AsNoTracking().SingleOrDefault(e => e.Id == User.EmployeeId && e.AccountId == User.AccountId);
        if (employee is null || !employee.IsActive || employee.Role != User.Role ||
            (!User.IsDemo && RolePermissions.Read(employee.PermissionsMask) != Access) ||
            !db.StoreSettings.Any(s => s.StoreId == User.StoreId))
            throw new UnauthorizedAccessException();
    }

    // Called inside an immediate write transaction. A retry never repeats inventory or cash movements.
    internal int Once<T>(InventoryDb db, Guid id, T command, Func<int> save)
    {
        if (id == Guid.Empty) throw new RuleException(Words.Get("Catalog.Request"));
        var action = $"{typeof(T).Name}/{id:N}";
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(command)));
        var existing = db.AuditLogs.SingleOrDefault(a => a.Action == action);
        if (existing != null)
        {
            if (existing.EmployeeId != User.EmployeeId || !existing.Summary.EndsWith("/" + hash, StringComparison.Ordinal))
                throw new RuleException(Words.Get("Catalog.Request"));
            return int.Parse(existing.Summary.Split('/')[0], System.Globalization.CultureInfo.InvariantCulture);
        }
        var result = save();
        db.AuditLogs.Add(new AuditLog { EmployeeId = User.EmployeeId, EntityName = typeof(T).Name,
            Action = action, Summary = FormattableString.Invariant($"{result}/{hash}"), OccurredAt = DateTime.UtcNow });
        db.SaveChanges();
        return result;
    }

    internal static int Offset(int page, int size)
    {
        if (page < 1 || size is < 1 or > 250 || (page - 1L) * size > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(page));
        return (page - 1) * size;
    }

    internal static string Text(string? text, int max)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > max) throw CheckoutPricing.Error("Fields");
        return value;
    }
}
