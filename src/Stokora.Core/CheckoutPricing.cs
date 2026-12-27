using Stokora.Core.Contracts;

namespace Stokora.Core;

public sealed partial class StockMovement
{
    public static StockMovement ForSale(SalesInvoice invoice, SalesInvoiceItem line, DateOnly day) =>
        new(new MovementInput(line.ProductId, MovementKind.Sale, line.Quantity, day, invoice.InvoiceNumber, Guid.NewGuid()))
        {
            UnitCostSnapshot = line.UnitCostSnapshot, SourceDocumentType = nameof(SalesInvoice),
            SourceDocumentId = invoice.Id, SourceLineId = line.Id
        };
}

public static class CheckoutPricing
{
    public static RuleException Error(string key) => new(Words.Get("Commerce." + key));

    public static void CheckMoney(decimal amount, bool zeroAllowed = false)
    {
        if (amount < 0 || (!zeroAllowed && amount == 0) || amount > long.MaxValue / 100m || Math.Round(amount, 2) != amount)
            throw Error("Amount");
    }

    public static void CheckPayment(PaymentMethod method, decimal amount, string? note)
    {
        CheckMoney(amount);
        if (!Enum.IsDefined(method) || note?.Length > 240) throw Error("Payment");
    }

    private static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);

    // The last cumulative share is always the full amount. No rounding remainder is lost.
    private static decimal[] Allocate(decimal total, decimal[] weights)
    {
        var sum = weights.Sum();
        var result = new decimal[weights.Length];
        if (total == 0) return result;
        // Two validated Int64 cent amounts fit in an Int128 product. Divide
        // only once so a repeating ratio cannot shift an exact half cent.
        var sumCents = (long)(sum * 100);
        var totalCents = (long)(total * 100);
        long running = 0, previous = 0;
        for (int i = 0; i < weights.Length; ++i)
        {
            running += (long)(weights[i] * 100);
            var allocated = (long)(((Int128)running * totalCents + sumCents / 2) / sumCents);
            result[i] = (allocated - previous) / 100m;
            previous = allocated;
        }
        return result;
    }

    // Prices are tax-exclusive. Tax is applied once after the invoice discount.
    public static CheckoutPreviewDto Calculate(CheckoutCommand cmd, IReadOnlyDictionary<int, (Product Item, long Stock)> catalog,
        decimal taxRate)
    {
        if (cmd.Lines.Count == 0 || taxRate is < 0 or > 1) throw Error("Cart");
        CheckMoney(cmd.DiscountAmount, true);
        foreach (var payment in cmd.Payments) CheckPayment(payment.Method, payment.Amount, payment.Note);
        if (cmd.Lines.Any(l => l.Quantity is <= 0 or > InventoryRules.MaxQuantity)) throw Error("Cart");
        var items = cmd.Lines.GroupBy(l => l.ProductId).Select(group =>
        {
            if (!catalog.TryGetValue(group.Key, out var entry) || entry.Item.Archived) throw Error("Cart");
            var quantity = group.Sum(l => (long)l.Quantity);
            if (quantity > entry.Stock || quantity > InventoryRules.MaxQuantity) throw Error("Stock");
            if (entry.Item.SalePrice <= 0) throw Error("Price");
            var gross = entry.Item.SalePrice * quantity;
            CheckMoney(gross);
            return (entry.Item, Quantity: (int)quantity, Gross: gross);
        }).ToArray();
        var gross = items.Sum(i => i.Gross);
        CheckMoney(gross);
        if (cmd.DiscountAmount > gross) throw Error("Discount");
        var taxable = gross - cmd.DiscountAmount;
        var tax = Round(taxable * taxRate);
        var net = taxable + tax;
        CheckMoney(net, true);
        var paid = cmd.Payments.Sum(p => p.Amount);
        if (paid > net) throw Error("Overpaid");
        var discounts = Allocate(cmd.DiscountAmount, items.Select(x => x.Gross).ToArray());
        var taxes = Allocate(tax, items.Select((x, i) => x.Gross - discounts[i]).ToArray());
        decimal costs = 0;
        var lines = items.Select((item, i) =>
        {
            var p = item.Item;
            var lineCost = Round(p.WeightedCost * item.Quantity);
            costs += lineCost;
            var revenue = item.Gross - discounts[i];
            return new InvoiceLinePreviewDto(p.Id, p.Name, p.Sku, item.Quantity, p.SalePrice,
                item.Gross, discounts[i], taxes[i], revenue + taxes[i], p.WeightedCost, revenue - lineCost);
        }).ToArray();
        CheckMoney(costs, true);
        return new(gross, cmd.DiscountAmount, tax, net, paid, net - paid, costs, taxable - costs, lines);
    }
}
