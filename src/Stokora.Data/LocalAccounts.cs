using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Stokora.Core;

namespace Stokora.Data;

public sealed record StoreAccount(string Username, string StoreFile, Guid AccountId, Guid StoreId, bool IsOwner);

public sealed class LocalAccounts(string directory)
{
    private const int Iterations = 600_000;

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(directory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "accounts.db"), ForeignKeys = true
        }.ConnectionString);
        try
        {
            connection.Open();
            using var tx = connection.BeginTransaction(deferred: false);
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt32(cmd.ExecuteScalar());
            if (version == 0) Upgrade(connection, cmd);
            else if (version != 2) throw new InvalidDataException("Unsupported account schema.");
            tx.Commit();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void Upgrade(SqliteConnection connection, SqliteCommand cmd)
    {
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Accounts'";
        var legacy = Convert.ToInt32(cmd.ExecuteScalar()) != 0;
        if (legacy)
        {
            // The immediate transaction keeps other writers out while the second connection takes a snapshot.
            using var reader = new SqliteConnection(connection.ConnectionString);
            using var backup = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = connection.DataSource + $".pre-upgrade-{Guid.NewGuid():N}.db", Pooling = false
            }.ConnectionString);
            reader.Open();
            backup.Open();
            reader.BackupDatabase(backup);
            cmd.CommandText = "ALTER TABLE Accounts RENAME TO LegacyAccounts";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = """
            CREATE TABLE Stores (StoreId TEXT PRIMARY KEY NOT NULL, StoreFile TEXT NOT NULL UNIQUE);
            CREATE TABLE Accounts (
                NameKey TEXT PRIMARY KEY NOT NULL, Username TEXT NOT NULL, Salt BLOB NOT NULL,
                Hash BLOB NOT NULL, Iterations INTEGER NOT NULL, AccountId TEXT NOT NULL UNIQUE,
                StoreId TEXT NOT NULL REFERENCES Stores(StoreId), IsOwner INTEGER NOT NULL CHECK(IsOwner IN (0,1)));
            CREATE UNIQUE INDEX UX_StoreOwner ON Accounts(StoreId) WHERE IsOwner = 1;
            PRAGMA user_version = 2;
            """;
        cmd.ExecuteNonQuery();
        if (!legacy) return;
        connection.CreateFunction("new_id", () => Guid.NewGuid().ToString("D").ToUpperInvariant());
        cmd.CommandText = """
            INSERT INTO Stores SELECT new_id(), StoreFile FROM LegacyAccounts;
            INSERT INTO Accounts SELECT NameKey, Username, Salt, Hash, Iterations, new_id(), StoreId, 1
                FROM LegacyAccounts JOIN Stores USING(StoreFile);
            DROP TABLE LegacyAccounts;
            """;
        cmd.ExecuteNonQuery();
    }

    private static string Key(string value) => value.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();

    internal static (string Username, string NameKey, byte[] Salt, byte[] Hash, int Iterations) Credentials(string username, string password)
    {
        username = username.Trim();
        if (username.Length is < 2 or > 40 || username.Any(char.IsControl))
            throw new RuleException(Words.Get("Kullanıcı adı 2–40 karakter olmalıdır."));
        if (password.Length < 8) throw new RuleException(Words.Get("Parola en az 8 karakter olmalıdır."));
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return (username, Key(username), salt, hash, Iterations);
    }

    public StoreAccount Register(string username, string password)
    {
        var credentials = Credentials(username, password);
        username = credentials.Username;
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT EXISTS(SELECT 1 FROM Accounts)";
        var first = Convert.ToInt32(cmd.ExecuteScalar()) == 0;
        var storeFile = first ? "magaza.db" : $"magaza-{Guid.NewGuid():N}.db";
        var storeId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        cmd.CommandText = """
            INSERT INTO Stores VALUES ($store, $file);
            INSERT INTO Accounts VALUES ($key, $name, $salt, $hash, $iterations, $account, $store, 1);
            """;
        cmd.Parameters.AddWithValue("$store", storeId);
        cmd.Parameters.AddWithValue("$account", accountId);
        cmd.Parameters.AddWithValue("$key", credentials.NameKey);
        cmd.Parameters.AddWithValue("$name", username);
        cmd.Parameters.AddWithValue("$salt", credentials.Salt);
        cmd.Parameters.AddWithValue("$hash", credentials.Hash);
        cmd.Parameters.AddWithValue("$iterations", Iterations);
        cmd.Parameters.AddWithValue("$file", storeFile);
        try { cmd.ExecuteNonQuery(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        { throw new RuleException(Words.Get("Bu kullanıcı adı alınmış.")); }
        transaction.Commit();
        return new(username, storeFile, accountId, storeId, true);
    }

    // The original desktop flow has no permission checks. Only owners can use it.
    public StoreAccount SignIn(string username, string password)
    {
        var account = Authenticate(username, password);
        if (!account.IsOwner) throw new UnauthorizedAccessException();
        return account;
    }

    internal StoreAccount Authenticate(string username, string password)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Username, StoreFile, Salt, Hash, Iterations, AccountId, StoreId, IsOwner FROM Accounts JOIN Stores USING(StoreId) WHERE NameKey = $key";
        cmd.Parameters.AddWithValue("$key", Key(username));
        using var row = cmd.ExecuteReader();
        bool found = row.Read();
        var salt = found ? (byte[])row[2] : new byte[16];
        var expected = found ? (byte[])row[3] : new byte[32];
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, found ? row.GetInt32(4) : Iterations, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(expected, actual) || !found)
            throw new RuleException(Words.Get("Kullanıcı adı veya parola hatalı."));
        return new(row.GetString(0), row.GetString(1), row.GetGuid(5), row.GetGuid(6), row.GetBoolean(7));
    }
}
