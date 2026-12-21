using Stokora.Core.Contracts;

namespace Stokora.Core;

public sealed partial class Product
{
    public void SetCatalogDetails(SaveProductCommand command, bool allowInitialCost)
    {
        var barcode = command.Barcode?.Trim().ToUpperInvariant();
        var image = command.ImageRelativePath?.Trim().Replace('\\', '/');
        if (string.IsNullOrEmpty(image)) image = null;
        if (string.IsNullOrEmpty(barcode)) barcode = null;
        if (barcode is not null && (barcode.Length > 64 || barcode.Any(c => c < '!' || c > '~')))
            throw new RuleException(Words.Get("Catalog.Invalid"), nameof(Barcode));
        if (image is not null && !ValidImagePath(image))
            throw new RuleException(Words.Get("Catalog.Invalid"), nameof(ImageRelativePath));
        if (!ValidAmount(command.SalePrice, 2) || command.PriceChangeReason?.Length > 240)
            throw new RuleException(Words.Get("Catalog.Invalid"));
        if (command.InitialCostPrice is decimal cost)
        {
            if (!allowInitialCost && cost != WeightedCost)
                throw new RuleException(Words.Get("Catalog.Cost"));
            if (!ValidAmount(cost, 6)) throw new RuleException(Words.Get("Catalog.Invalid"));
            if (allowInitialCost) WeightedCost = LastPurchaseCost = cost;
        }
        SalePrice = command.SalePrice;
        Barcode = barcode;
        ImageRelativePath = image;
        DefaultSupplierId = command.DefaultSupplierId;
    }

    private static bool ValidAmount(decimal value, int digits) =>
        value >= 0 && value <= long.MaxValue / (digits == 2 ? 100m : 1_000_000m) && decimal.Round(value, digits) == value;

    private static bool ValidImagePath(string path)
    {
        var parts = path.Split('/');
        return parts is ["images", "products", var file] && file.Length <= 128 &&
            file.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') &&
            !file.StartsWith('.') && !file.Contains("..") &&
            Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp";
    }
}
