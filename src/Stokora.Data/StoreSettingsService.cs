using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class StoreSettingsService(AuthSessionService auth) : IStoreSettingsService
{
    private readonly CommerceSession scope = new(auth);
    private readonly StoreImageService images = new(auth);

    private static StoreSettingsDto Snapshot(StoreSettings s) =>
        new(s.StoreId, s.StoreName, s.CurrencyCode, s.CurrencySymbol, s.DefaultTaxRate, s.LogoRelativePath, s.ReceiptFooter);

    public Task<StoreSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        scope.Read(db => Snapshot(db.StoreSettings.Single()), cancellationToken);

    // Publish after a successful commit and before releasing the session gate.
    private Task UpdateSettings(Func<InventoryStore, StoreSettingsDto> update, CancellationToken token) =>
        auth.InSessionAsync(scope.User, store => scope.User.Store = update(store), token);

    public Task SaveSettingsAsync(StoreSettingsDto dto, CancellationToken cancellationToken = default) =>
        UpdateSettings(store => store.Write(db =>
        {
            scope.CheckAccess(db);
            Require(scope.Access.CanManageStoreSettings && dto.StoreId == scope.User.StoreId);
            var settings = db.StoreSettings.Single();
            var code = Text(dto.CurrencyCode, 3).ToUpperInvariant();
            if (code.Length != 3 || !code.All(char.IsAsciiLetter) || dto.DefaultTaxRate is < 0 or > 1 ||
                decimal.Round(dto.DefaultTaxRate, 6) != dto.DefaultTaxRate || dto.ReceiptFooter?.Length > 500)
                throw Error("Fields");
            // A different currency must never reinterpret prices or posted transactions.
            if (code != settings.CurrencyCode && (db.Products.Any() || db.SalesInvoices.Any() ||
                db.PurchaseOrders.Any() || db.Expenses.Any() || db.Payments.Any())) throw Error("Fields");
            if (dto.LogoRelativePath is { } logo && (!logo.StartsWith("images/logo/", StringComparison.Ordinal) ||
                !File.Exists(images.Resolve(store, logo)))) throw Error("MissingImage");
            settings.StoreName = Text(dto.StoreName, 120);
            settings.CurrencyCode = code;
            settings.CurrencySymbol = Text(dto.CurrencySymbol, 10);
            settings.DefaultTaxRate = dto.DefaultTaxRate;
            settings.LogoRelativePath = dto.LogoRelativePath;
            settings.ReceiptFooter = dto.ReceiptFooter?.Trim();
            db.SaveChanges();
            return Snapshot(settings);
        }), cancellationToken);

    public Task<BackupManifestDto> BackupStoreAsync(string destinationZipPath, CancellationToken cancellationToken = default) =>
        BackupAction(package => package.Create(destinationZipPath), cancellationToken);

    public Task<BackupManifestDto> ValidateBackupAsync(string sourceZipPath, CancellationToken cancellationToken = default) =>
        BackupAction(package => package.Read(sourceZipPath, restore: false), cancellationToken);

    public Task RestoreStoreAsync(string sourceZipPath, CancellationToken cancellationToken = default) =>
        UpdateSettings(store =>
        {
            OpenArchive(store, cancellationToken).Read(sourceZipPath, restore: true);
            using var db = store.Open();
            return Snapshot(db.StoreSettings.Single());
        }, cancellationToken);

    private Task<BackupManifestDto> BackupAction(Func<StoreArchive, BackupManifestDto> action, CancellationToken token) =>
        auth.InSessionAsync(scope.User, store => action(OpenArchive(store, token)), token);

    private StoreArchive OpenArchive(InventoryStore store, CancellationToken token)
    {
        Require(scope.Access.CanBackupAndRestore);
        using var db = store.Open();
        scope.CheckAccess(db);
        return new StoreArchive(store, scope, images, token);
    }
}
