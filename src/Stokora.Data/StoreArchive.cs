using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

// One workspace only. Account credentials from accounts.db are never archived or replaced.
internal sealed class StoreArchive(InventoryStore store, CommerceSession scope, StoreImageService images, CancellationToken token)
{
    private const long MaxBytes = 4L * 1024 * 1024 * 1024;
    private const int MaxEntries = 50000;
    private const int MaxManifest = 16 * 1024 * 1024;
    private const string Database = "store.db";
    private const string Manifest = "manifest.json";
    private string Root => Path.GetDirectoryName(store.DatabasePath)!;
    private string ImageRoot => Path.GetDirectoryName(Path.GetDirectoryName(images.Resolve(store, "images/logo/check.png"))!)!;
    private static RuleException Invalid() => Error("Backup");

    private static SqliteConnection Connect(string file, bool readOnly)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, Pooling = false, ForeignKeys = true,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite
        }.ConnectionString);
        try { c.Open(); return c; }
        catch { c.Dispose(); throw; }
    }

    private static InventoryDb Context(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<InventoryDb>().UseSqlite(connection).Options);

    private static void Inspect(SqliteConnection source)
    {
        using var check = source.CreateCommand();
        check.CommandText = "PRAGMA trusted_schema=OFF";
        check.ExecuteNonQuery();
        check.CommandText = "PRAGMA quick_check";
        if (!Equals(check.ExecuteScalar(), "ok")) throw Invalid();
        check.CommandText = "PRAGMA foreign_key_check";
        if (check.ExecuteScalar() != null) throw Invalid();
    }

    private static string[] Schema(SqliteConnection source)
    {
        using var query = source.CreateCommand();
        query.CommandText = "SELECT sql FROM sqlite_schema WHERE sql IS NOT NULL AND name NOT LIKE 'sqlite_%' ORDER BY type,name";
        using var reader = query.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result.ToArray();
    }

    private IEnumerable<string> ImageKeys()
    {
        foreach (string folder in new[] { "products", "logo" })
        {
            string dir = Path.GetDirectoryName(images.Resolve(store, $"images/{folder}/check.png"))!;
            if (!Directory.Exists(dir)) continue;
            foreach (var path in Directory.EnumerateFiles(dir))
            {
                var key = $"images/{folder}/{Path.GetFileName(path)}";
                images.Resolve(store, key);
                yield return key;
            }
        }
    }

    private static void CheckReferences(InventoryDb db, IDictionary<string,string> hashes)
    {
        var logo = db.StoreSettings.Select(s => s.LogoRelativePath).Single();
        if (logo != null && (!logo.StartsWith("images/logo/", StringComparison.Ordinal) || !hashes.ContainsKey(logo)))
            throw Error("MissingImage");
        foreach (var path in db.Products.Where(p => p.ImageRelativePath != null).Select(p => p.ImageRelativePath!))
        {
            if (!path.StartsWith("images/products/", StringComparison.Ordinal) || !hashes.ContainsKey(path) ||
                (StoreImageService.Thumbnail(path) is string thumbnail && !hashes.ContainsKey(thumbnail)))
                throw Error("MissingImage");
        }
    }

    internal BackupManifestDto Create(string destination, bool safety = false)
    {
        var path = Path.GetFullPath(destination);
        if (File.Exists(path)) throw new RuleException(Words.Get("Bu dosya zaten var. Yeni bir yedek dosyası adı seçin."));
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(ImageRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw Invalid();
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var stage = Directory.CreateTempSubdirectory("stokora-save-");
        try
        {
            token.ThrowIfCancellationRequested();
            var database = Path.Combine(stage.FullName, Database);
            store.Backup(database);
            using var sqlite = Connect(database, true);
            Inspect(sqlite);
            using var db = Context(sqlite);
            scope.CheckAccess(db);
            var hashes = new Dictionary<string,string>(StringComparer.Ordinal);
            long remaining = MaxBytes;
            BackupManifestDto info;
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
            {
                void Add(string name, string file)
                {
                    token.ThrowIfCancellationRequested();
                    using var input = File.OpenRead(file);
                    if (hashes.Count >= MaxEntries || input.Length <= 0 || input.Length > remaining) throw Invalid();
                    remaining -= input.Length;
                    using var entry = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
                    hashes.Add(name, Copy(input, entry, input.Length));
                }
                Add(Database, database);
                foreach (var key in ImageKeys()) Add(key, images.Resolve(store, key));
                // A missing live image must not prevent recovering it from a healthy archive.
                if (!safety) CheckReferences(db, hashes);
                info = new BackupManifestDto(typeof(StoreArchive).Assembly.GetName().Version!.ToString(),
                    db.Database.GetAppliedMigrations().Count(), scope.User.StoreId,
                    db.StoreSettings.Single().StoreName, DateTime.UtcNow, hashes.Count - 1);
                var node = JsonSerializer.SerializeToNode(info)!.AsObject();
                node["Files"] = JsonSerializer.SerializeToNode(hashes);
                node["SafetySnapshot"] = safety;
                var bytes = JsonSerializer.SerializeToUtf8Bytes(node);
                if (bytes.Length > MaxManifest) throw Invalid();
                using var manifest = zip.CreateEntry(Manifest).Open();
                manifest.Write(bytes);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, path);
            return info;
        }
        finally
        {
            File.Delete(temp);
            stage.Delete(true);
        }
    }

    private string Copy(Stream input, Stream output, long expected)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        int n;
        while ((n = input.Read(buffer)) != 0)
        {
            token.ThrowIfCancellationRequested();
            if ((expected -= n) < 0) throw Invalid();
            hash.AppendData(buffer, 0, n);
            output.Write(buffer, 0, n);
        }
        if (expected != 0) throw Invalid();
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal BackupManifestDto Read(string sourcePath, bool restore)
    {
        var stage = Directory.CreateTempSubdirectory("stokora-read-");
        try
        {
            BackupManifestDto info;
            try { info = Unpack(sourcePath, stage.FullName); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or SqliteException or InvalidOperationException)
            {
                throw Invalid();
            }
            if (restore) Replace(stage.FullName);
            return info;
        }
        finally { stage.Delete(true); }
    }

    private BackupManifestDto Unpack(string path, string stage)
    {
        using var zip = ZipFile.OpenRead(path);
        var meta = zip.GetEntry(Manifest) ?? throw Invalid();
        if (meta.Length is <= 0 or > MaxManifest || zip.Entries.Count > MaxEntries + 1) throw Invalid();
        using var stream = meta.Open();
        using var bytes = new MemoryStream();
        Copy(stream, bytes, meta.Length);
        var node = JsonNode.Parse(bytes.ToArray())?.AsObject() ?? throw Invalid();
        var info = node.Deserialize<BackupManifestDto>() ?? throw Invalid();
        var hashes = node["Files"]?.Deserialize<Dictionary<string,string>>() ?? throw Invalid();
        if (info.StoreId != scope.User.StoreId || !hashes.ContainsKey(Database) ||
            hashes.Count != zip.Entries.Count - 1 || info.IncludedImageCount != hashes.Count - 1) throw Invalid();

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long remaining = MaxBytes;
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName;
            if (!names.Add(name)) throw Invalid();
            if (name == Manifest) continue;
            if (name != Database) images.Resolve(store, name); // Enforces the exact images/{products|logo}/file layout.
            if (entry.Length <= 0 || entry.Length > remaining || !hashes.TryGetValue(name, out var expected)) throw Invalid();
            remaining -= entry.Length;
            var target = Path.Combine(stage, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = entry.Open();
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            if (Copy(input, output, entry.Length) != expected) throw Invalid();
        }
        using var source = Connect(Path.Combine(stage, Database), true);
        using var live = Connect(store.DatabasePath, true);
        if (!Schema(live).SequenceEqual(Schema(source))) throw Invalid();
        Inspect(source);
        using var db = Context(source);
        if (db.StoreSettings.Single().StoreId != info.StoreId || db.StoreSettings.Single().StoreName != info.StoreName ||
            !db.Database.GetAppliedMigrations().SequenceEqual(db.Database.GetMigrations()) ||
            info.SchemaVersion != db.Database.GetMigrations().Count()) throw Invalid();
        scope.CheckAccess(db);
        if (node["SafetySnapshot"]?.GetValue<bool>() != true) CheckReferences(db, hashes);
        return info;
    }

    private void Replace(string stage)
    {
        var recovery = Directory.CreateDirectory(Path.Combine(Root, "backups", scope.User.StoreId.ToString("N")));
        Create(Path.Combine(recovery.FullName, $"before-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zip"), true);
        token.ThrowIfCancellationRequested();
        // Copy only validated entries. Keep unrelated files and use same-volume moves for rollback.
        var replaced = new Stack<(string Path, string? Original)>();
        var success = false;
        try
        {
            var assets = Path.Combine(stage, "images");
            if (Directory.Exists(assets))
            {
                foreach (var file in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories))
                {
                    token.ThrowIfCancellationRequested();
                    var dest = images.Resolve(store, Path.GetRelativePath(stage, file).Replace('\\', '/'));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    var old = File.Exists(dest) ? dest + "." + Guid.NewGuid().ToString("N") + ".old" : null;
                    if (old != null) File.Move(dest, old);
                    replaced.Push((dest, old));
                    File.Copy(file, dest);
                }
            }
            token.ThrowIfCancellationRequested();
            using var source = Connect(Path.Combine(stage, Database), true);
            using var target = Connect(store.DatabasePath, false);
            source.BackupDatabase(target);
            success = true;
        }
        finally
        {
            while (replaced.TryPop(out var file))
            {
                if (!success) File.Delete(file.Path);
                if (file.Original == null) continue;
                if (success) File.Delete(file.Original);
                else File.Move(file.Original, file.Path);
            }
        }
    }
}
