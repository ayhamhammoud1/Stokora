using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Stokora.Core;

namespace Stokora.Data;

public sealed record StoreAccount(string Username, string StoreFile);

public sealed class LocalAccounts(string directory)
{
    private const int Iterations = 600_000;

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(directory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "accounts.db")
        }.ConnectionString);
        connection.Open();
        using var create = connection.CreateCommand();
        create.CommandText = """
            CREATE TABLE IF NOT EXISTS Accounts (
                NameKey TEXT PRIMARY KEY, Username TEXT NOT NULL, Salt BLOB NOT NULL,
                Hash BLOB NOT NULL, Iterations INTEGER NOT NULL, StoreFile TEXT NOT NULL UNIQUE)
            """;
        create.ExecuteNonQuery();
        return connection;
    }

    private static string Key(string value) => value.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();

    public StoreAccount Register(string username, string password)
    {
        username = username.Trim();
        if (username.Length is < 2 or > 40 || username.Any(char.IsControl))
            throw new RuleException(Words.Get("Kullanıcı adı 2–40 karakter olmalıdır."));
        if (password.Length < 8) throw new RuleException(Words.Get("Parola en az 8 karakter olmalıdır."));
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT EXISTS(SELECT 1 FROM Accounts)";
        var first = Convert.ToInt32(cmd.ExecuteScalar()) == 0;
        var storeFile = first ? "magaza.db" : $"magaza-{Guid.NewGuid():N}.db";
        cmd.CommandText = "INSERT INTO Accounts VALUES ($key, $name, $salt, $hash, $iterations, $file)";
        cmd.Parameters.AddWithValue("$key", Key(username));
        cmd.Parameters.AddWithValue("$name", username);
        cmd.Parameters.AddWithValue("$salt", salt);
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$iterations", Iterations);
        cmd.Parameters.AddWithValue("$file", storeFile);
        try { cmd.ExecuteNonQuery(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        { throw new RuleException(Words.Get("Bu kullanıcı adı alınmış.")); }
        transaction.Commit();
        return new(username, storeFile);
    }

    public StoreAccount SignIn(string username, string password)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Username, StoreFile, Salt, Hash, Iterations FROM Accounts WHERE NameKey = $key";
        cmd.Parameters.AddWithValue("$key", Key(username));
        using var row = cmd.ExecuteReader();
        bool found = row.Read();
        var salt = found ? (byte[])row[2] : new byte[16];
        var expected = found ? (byte[])row[3] : new byte[32];
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, found ? row.GetInt32(4) : Iterations, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(expected, actual) || !found)
            throw new RuleException(Words.Get("Kullanıcı adı veya parola hatalı."));
        return new(row.GetString(0), row.GetString(1));
    }
}
