using Microsoft.Data.Sqlite;
using Stokora.Core;
using Stokora.Data;
using Xunit.Abstractions;

namespace Stokora.Tests;

public sealed class InventoryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Stokora.Tests", Guid.NewGuid().ToString("N"));
    private static readonly DateOnly Today = new(2026, 12, 11);
    private InventoryStore Store(string file = "store.db", DateOnly? day = null) =>
        new(Path.Combine(_folder, file), () => day ?? Today);

    private static int Create(InventoryStore store, int balance = 10)
    {
        store.Initialize();
        var category = store.SaveCategory(null, "Kahve");
        return store.SaveProduct(null, new("Demo", "STK-001", category, 5, 6, balance));
    }

    private static MovementInput Change(int id, int quantity, MovementKind kind = MovementKind.Sale, DateOnly? day = null) =>
        new(id, kind, quantity, day ?? Today, "", Guid.NewGuid());

    [Fact]
    public void AccountRegistrationPreservesExistingStoreAndIsolatesNewStores()
    {
        Create(Store("magaza.db"));
        var accounts = new LocalAccounts(_folder);
        var password = Guid.NewGuid().ToString("N");
        var owner = accounts.Register(" Owner ", password);
        Assert.Equal("magaza.db", owner.StoreFile);
        Assert.Equal(10, Assert.Single(Store(owner.StoreFile).Products()).Balance);
        Assert.Throws<RuleException>(() => accounts.Register("OWNER", password));
        Assert.Throws<RuleException>(() => accounts.SignIn("owner", password + "x"));
        Assert.Throws<RuleException>(() => accounts.SignIn("unknown", password));
        Assert.Equal(owner, new LocalAccounts(_folder).SignIn("owner", password));
        var other = accounts.Register("أيهم", password);
        Assert.NotEqual(owner.StoreFile, other.StoreFile);
        var second = Store(other.StoreFile);
        second.Initialize();
        Assert.Empty(second.Products());
        Assert.Equal(other, accounts.SignIn("أيهم", password));
    }

    [Theory]
    [InlineData("ar", "اسم الصنف")]
    [InlineData("en", "Item name")]
    [InlineData("tr", "Ürün adı")]
    public void LocalizedTemplatesCanBeImportedAfterSwitchingLanguages(string culture, string label)
    {
        Directory.CreateDirectory(_folder);
        var header = Words.InLanguage(CatalogCsv.Header, System.Globalization.CultureInfo.GetCultureInfo(culture));
        Assert.StartsWith(label, header);
        var csv = Path.Combine(_folder, "sample.csv");
        File.WriteAllLines(csv, [header, "قهوة;KHV-20;Kahve;3;2;10"]);
        var row = Assert.Single(CatalogCsv.Read(csv));
        Assert.Null(row.Error);
        Assert.Equal("قهوة", row.Product!.Name);
        Assert.Equal(10, row.Product.Opening);
    }

    [Fact]
    public void ProductAndCategoryCrudWithUniqueSkuAndRestrictedRelations()
    {
        var store = Store();
        var product = Create(store, 0);
        var category = Assert.Single(store.Categories());
        store.SaveCategory(category.Id, "Çay");
        Assert.Equal("Çay", Assert.Single(store.Categories()).Name);
        Assert.Throws<RuleException>(() => store.DeleteCategory(category.Id));
        Assert.Throws<RuleException>(() => store.SaveProduct(null, new("Duplicate", " stk - ００１ ", category.Id, 0, 0)));
        using (var sql = new SqliteConnection($"Data Source={store.DatabasePath};Foreign Keys=True"))
        {
            sql.Open();
            using var command = sql.CreateCommand();
            command.CommandText = "INSERT INTO Products (Archived,CategoryId,LowLimit,Name,SafetyStock,Sku,TrackedSince) " +
                "SELECT Archived, CategoryId, LowLimit, Name, SafetyStock, Sku, TrackedSince FROM Products";
            Assert.Equal(19, Assert.Throws<SqliteException>(() => command.ExecuteNonQuery()).SqliteErrorCode);
        }

        store.SaveProduct(product, new("Değişti", "STK-002", category.Id, 8, 2));
        var saved = Assert.Single(store.Products());
        Assert.Equal(("Değişti", "STK-002", 8, 2), (saved.Name, saved.Sku, saved.LowLimit, saved.SafetyStock));
        Assert.False(store.RemoveOrArchive(product));
        Assert.Empty(store.Products());
        store.DeleteCategory(category.Id);
        Assert.Empty(store.Categories());
    }

    [Fact]
    public void DemoFlowPersistsAndRejectsInvalidSalesAndDuplicateSubmission()
    {
        var store = Store();
        var id = Create(store, 0);
        store.Record(Change(id, 10, MovementKind.Receipt));
        var sale = Change(id, 7);
        var recorded = store.Record(sale);
        Assert.Equal(recorded, store.Record(sale));
        Assert.Throws<RuleException>(() => store.Record(sale with { Quantity = 2 }));
        Assert.Throws<RuleException>(() => store.Record(Change(id, 0)));
        Assert.Throws<RuleException>(() => store.Record(Change(id, -2)));
        Assert.Throws<RuleException>(() => store.Record(Change(id, 4)));
        Assert.Throws<RuleException>(() => store.Record(Change(id, 1, MovementKind.Decrease)));
        Assert.Equal(2, store.Movements().Count);

        var reopened = Store();
        reopened.Initialize();
        var product = Assert.Single(reopened.Products());
        Assert.Equal(3, product.Balance);
        Assert.True(product.IsLow);
        Assert.True(reopened.RemoveOrArchive(id));
        Assert.True(Assert.Single(reopened.Products()).Archived);
        Assert.Throws<RuleException>(() => reopened.Record(Change(id, 1)));
        reopened.Reactivate(id);
        Assert.False(Assert.Single(reopened.Products()).Archived);
    }

    [Fact]
    public async Task TwoConcurrentSalesCannotOverspendStock()
    {
        var first = Store();
        var id = Create(first);
        var second = Store();
        using var ready = new Barrier(2);
        Task<bool> Sell(InventoryStore store) => Task.Run(() =>
        {
            Assert.True(ready.SignalAndWait(TimeSpan.FromSeconds(5)));
            try { store.Record(Change(id, 7)); return true; }
            catch (RuleException exception) when (exception.Field == "Adet") { return false; }
        });
        var results = await Task.WhenAll(Sell(first), Sell(second));
        Assert.Single(results, result => result);
        Assert.Equal(3, Assert.Single(first.Products()).Balance);
        Assert.Equal(2, first.Movements().Count);
    }

    [Fact]
    public void AFailedOpeningRollsBackProductAndMovement()
    {
        var store = Store();
        store.Initialize();
        var category = store.SaveCategory(null, "Kahve");
        using var sql = new SqliteConnection($"Data Source={store.DatabasePath}");
        sql.Open();
        using var trigger = sql.CreateCommand();
        trigger.CommandText = "CREATE TRIGGER fail_opening BEFORE INSERT ON StockMovements " +
            "BEGIN SELECT RAISE(ABORT, 'test failure'); END";
        trigger.ExecuteNonQuery();
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() =>
            store.SaveProduct(null, new("Hata", "TEST-123", category, 5, 1, 10)));
        Assert.Empty(store.Products());
        Assert.Empty(store.Movements());
    }

    [Fact]
    public void BackdatedSaleCannotMakeAnIntermediateBalanceNegative()
    {
        var initial = Store(day: Today.AddDays(-4));
        var id = Create(initial);
        initial.Record(Change(id, 6, day: initial.Today));
        var now = Store();
        now.Record(Change(id, 3, day: Today.AddDays(-1)));
        now.Record(Change(id, 8, MovementKind.Receipt));
        Assert.Throws<RuleException>(() => now.Record(Change(id, 3, day: initial.Today)));
        Assert.Equal(9, Assert.Single(now.Products()).Balance);
        Assert.Equal(4, now.Movements().Count);
    }

    [Fact]
    public void PastSalesDistinguishZeroFromOutOfStockAndExcludeOtherTypes()
    {
        var first = Today.AddDays(-4);
        var initial = Store(day: first);
        var id = Create(initial, 3);
        var now = Store();
        now.Record(Change(id, 2, MovementKind.Return, first.AddDays(1)));
        now.Record(Change(id, 5, day: first.AddDays(2)));
        now.Record(Change(id, 10, MovementKind.Receipt, first.AddDays(3)));
        var history = now.History(id, Today);
        Assert.Equal(new float?[] { 0, 0, null, null, 0 }, history.Select(day => day.Units));
    }

    [Fact]
    public void BackupCanBeOpenedIndependentlyAndDemoIsSeparateAndRepeatable()
    {
        var store = Store();
        var id = Create(store);
        var backup = Store("restore-test.db");
        store.Backup(backup.DatabasePath);
        store.Record(Change(id, 3));
        backup.Initialize();
        Assert.Equal(10, Assert.Single(backup.Products()).Balance);
        Assert.Equal(7, Assert.Single(store.Products()).Balance);

        var demo = Store("demo.db");
        demo.Initialize(demo: true);
        var count = demo.Movements().Count;
        demo.Initialize(demo: true);
        Assert.Equal(14, demo.Products().Count);
        Assert.Equal(count, demo.Movements().Count);
        Assert.All(demo.Products(), item => Assert.True(item.Balance >= 0));
        var noHistory = new ForecastService(new SsaForecaster()).Get(demo.History(
            demo.Products().Single(item => item.Sku == "EKP-117").Id, Today.AddDays(-1)), Today, 3, 18);
        Assert.False(noHistory.Available);
        Assert.Equal(8, noHistory.TrainingDays);
    }

    [Fact]
    public void CsvPreviewRejectsDuplicatesAndImportRechecksBeforeWriting()
    {
        var store = Store();
        var existing = Create(store);
        var category = Assert.Single(store.Categories());
        var csv = Path.Combine(_folder, "products.csv");
        File.WriteAllLines(csv, [CatalogCsv.Header, "\"Türk Kahvesi; 250 g\"; yk - 01 ;Kahve;5;2;10",
            "Kopya;YK-01;Kahve;5;2;10", "Çakışma;STK-001;Kahve;1;0;1"]);
        var source = CatalogCsv.Read(csv);
        var preview = store.PreviewImport(source);
        Assert.Null(preview[0].Error);
        Assert.All(preview.Skip(1), item => Assert.NotNull(item.Error));
        Assert.Throws<RuleException>(() => store.Import(source));
        Assert.Equal(existing, Assert.Single(store.Products()).Id);

        string[] valid = [CatalogCsv.Header, "\"Türk Kahvesi; 250 g\"; yk - 01 ;Kahve;5;2;10",
            "Gül Şurubu;SRP-01;Şuruplar;2;4;18"];
        File.WriteAllLines(csv, valid);
        source = CatalogCsv.Read(csv);
        Assert.All(store.PreviewImport(source), item => Assert.Null(item.Error));
        store.Import(source);
        Assert.Equal(3, store.Products().Count);
        Assert.Equal(2, store.Categories().Count);
        Assert.Equal(10, store.Products().Single(item => item.Sku == "YK-01").Balance);
        Assert.Equal("Türk Kahvesi; 250 g", store.Products().Single(item => item.Sku == "YK-01").Name);
        Assert.Throws<RuleException>(() => store.Import(source));
        Assert.Equal(3, store.Movements().Count);
        var backup = Store("snapshot.db");
        store.Backup(backup.DatabasePath);
        Assert.Throws<RuleException>(() => store.Backup(backup.DatabasePath));
        Assert.Equal(category.Id, store.Products().Single(item => item.Sku == "YK-01").CategoryId);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}

public sealed class ForecastTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(38, 6, 22, 22)]
    [InlineData(38, 6, 44, 0)]
    [InlineData(38.1, 6, 22, 23)]
    public void SuggestedOrderRoundsUpAndNeverGoesNegative(double demand, int safety, long balance, long expected) =>
        Assert.Equal(expected, ForecastService.Suggest(demand, safety, balance));

    [Fact]
    public void RollingEvaluationNeverUsesItsTestPeriodInTraining()
    {
        var start = new DateOnly(2026, 7, 1);
        var data = Enumerable.Range(0, 120).Select(i => new DailyDemand(start.AddDays(i), i)).ToArray();
        var auditModel = new AuditedModel();
        var result = Assert.IsType<EvaluationResult>(new ForecastService(auditModel).Evaluate(data));
        Assert.Equal(new[] { 92, 99, 106, 113 }, result.Rounds.Select(item => item.TrainingCount));
        Assert.Equal(new[] { 91f, 98f, 105f, 112f }, auditModel.LastSeen);
    }

    [Fact]
    public void TwoDemoItemsForecastAndProduceMeasuredFourFoldMae()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Stokora.Evaluation", Guid.NewGuid().ToString("N"));
        try
        {
            var today = new DateOnly(2026, 12, 11);
            var store = new InventoryStore(Path.Combine(folder, "demo.db"), () => today);
            store.Initialize(demo: true);
            var service = new ForecastService(new SsaForecaster());
            foreach (var sku in new[] { "KHV-001", "KHV-002" })
            {
                var product = store.Products().Single(item => item.Sku == sku);
                var history = store.History(product.Id, today.AddDays(-1));
                var result = service.Get(history, today, product.SafetyStock, product.Balance);
                Assert.Equal(120, result.TrainingDays);
                Assert.Equal(7, result.Future.Count);
                Assert.All(result.Future, item => Assert.True(item.Units is >= 0));
                var metrics = Assert.IsType<EvaluationResult>(service.Evaluate(history));
                Assert.Equal(4, metrics.Rounds.Count);
                Assert.Equal(new[] { 92, 99, 106, 113 }, metrics.Rounds.Select(round => round.TrainingCount));
                Assert.True(double.IsFinite(metrics.SsaMae) && double.IsFinite(metrics.AverageMae));
                output.WriteLine(FormattableString.Invariant(
                    $"{sku}: SSA MAE {metrics.SsaMae:F3}, Average MAE {metrics.AverageMae:F3}, Demand {result.Demand:F2}, Suggested {result.Suggested}"));
                foreach (var round in metrics.Rounds)
                    output.WriteLine(FormattableString.Invariant(
                        $"{round.Start:yyyy-MM-dd} | {round.TrainingCount} | {round.SsaMae:F3} | {round.AverageMae:F3}"));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class AuditedModel : IDemandForecaster
    {
        public List<float> LastSeen { get; } = [];
        public IReadOnlyList<float> Predict(IReadOnlyList<float> known, int horizon)
        {
            LastSeen.Add(known[^1]);
            return Enumerable.Repeat(known[^1], horizon).ToArray();
        }
    }
}
