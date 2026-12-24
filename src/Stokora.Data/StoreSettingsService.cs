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

    public Task<StoreSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        scope.Read(db => db.StoreSettings.Select(s => new StoreSettingsDto(s.StoreId, s.StoreName, s.CurrencyCode,
            s.CurrencySymbol, s.DefaultTaxRate, s.LogoRelativePath, s.ReceiptFooter)).Single(), cancellationToken);

    public Task SaveSettingsAsync(StoreSettingsDto dto, CancellationToken cancellationToken = default) =>
        auth.InSessionAsync(scope.User, store => store.Write(db =>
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
            return db.SaveChanges();
        }), cancellationToken);

    public Task<BackupManifestDto> BackupStoreAsync(string destinationZipPath, CancellationToken cancellationToken = default) =>
        BackupAction(package => package.Create(destinationZipPath), cancellationToken);

    public Task<BackupManifestDto> ValidateBackupAsync(string sourceZipPath, CancellationToken cancellationToken = default) =>
        BackupAction(package => package.Read(sourceZipPath, restore: false), cancellationToken);

    public Task RestoreStoreAsync(string sourceZipPath, CancellationToken cancellationToken = default) =>
        BackupAction(package => package.Read(sourceZipPath, restore: true), cancellationToken);

    private Task<BackupManifestDto> BackupAction(Func<StoreArchive, BackupManifestDto> action, CancellationToken token) =>
        auth.InSessionAsync(scope.User, store =>
        {
            Require(scope.Access.CanBackupAndRestore);
            using (var db = store.Open()) scope.CheckAccess(db);
            return action(new StoreArchive(store, scope, images, token));
        }, token);
}
