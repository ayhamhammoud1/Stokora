using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class ReturnsService(AuthSessionService auth) : IReturnsService
{
    private readonly CommerceSession scope = new(auth);

    private static Dictionary<int,int> Returned(InventoryDb db, int invoiceId) =>
        (from line in db.SalesReturnItems
         join r in db.SalesReturns on line.SalesReturnId equals r.Id
         where r.OriginalInvoiceId == invoiceId
         group line by line.OriginalInvoiceItemId into g
         select new { Id = g.Key, Units = g.Sum(x => x.Quantity) }).ToDictionary(x => x.Id, x => x.Units);

    public Task<ReturnableInvoiceDto?> GetReturnableInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default) =>
        scope.Read(db =>
        {
            Require(scope.Access.CanProcessReturns);
            var number = invoiceNumber.Trim().ToUpperInvariant();
            var invoice = db.SalesInvoices.AsNoTracking().SingleOrDefault(i => i.InvoiceNumber == number);
            if (invoice == null) return null;
            var customer = db.Customers.Where(c => c.Id == invoice.CustomerId).Select(c => c.Name).SingleOrDefault();
            var done = Returned(db, invoice.Id);
            var lines = db.SalesInvoiceItems.AsNoTracking().Where(i => i.InvoiceId == invoice.Id).OrderBy(i => i.Id)
                .ToArray().Select(l =>
                {
                    var previous = done.GetValueOrDefault(l.Id);
                    return new ReturnableLineDto(l.Id, l.ProductId, l.ProductNameSnapshot, l.ProductSkuSnapshot,
                        l.Quantity, previous, l.Quantity - previous, Round(l.LineNetTotal / l.Quantity),
                        scope.Access.CanViewCostAndProfit ? l.UnitCostSnapshot : null);
                }).ToArray();
            return new ReturnableInvoiceDto(invoice.Id, number, invoice.CreatedAt, customer, lines);
        }, cancellationToken);

    private static decimal Round(decimal x) => decimal.Round(x, 2, MidpointRounding.AwayFromZero);

    private sealed record Plan(SalesInvoice Invoice, SalesReturn Header, SalesReturnItem[] Lines);

    private Plan CalculateReturn(InventoryDb db, CreateReturnCommand cmd)
    {
        Require(scope.Access.CanProcessReturns);
        if (cmd.Lines.Count == 0 || cmd.Reason?.Length > 240 || cmd.Lines.Any(l => l.Quantity <= 0))
            throw Error("Return");
        var invoice = db.SalesInvoices.Find(cmd.OriginalInvoiceId) ?? throw Error("Return");
        var sold = db.SalesInvoiceItems.Where(l => l.InvoiceId == invoice.Id).ToDictionary(l => l.Id);
        var done = Returned(db, invoice.Id);
        var header = new SalesReturn
        {
            RequestId = cmd.RequestId, OriginalInvoiceId = invoice.Id, CreatedAt = DateTime.Now,
            EmployeeId = scope.User.EmployeeId, Reason = cmd.Reason?.Trim()
        };
        var lines = cmd.Lines.GroupBy(l => l.OriginalInvoiceItemId).Select(group =>
        {
            var previous = done.GetValueOrDefault(group.Key);
            var count = group.Sum(l => (long)l.Quantity);
            if (!sold.TryGetValue(group.Key, out var original) || count > original.Quantity - previous)
                throw Error("Return");

            // Subtract cumulative rounded allocations so the last unit settles every cent.
            decimal Portion(decimal total) =>
                Round(total * (previous + count) / original.Quantity) - Round(total * previous / original.Quantity);
            var discount = Portion(original.DiscountShare);
            var tax = Portion(original.TaxShare);
            var refund = original.UnitSalePrice * count - discount + tax;
            header.RefundTotal += refund;
            header.RestoredCogs += Portion(Round(original.UnitCostSnapshot * original.Quantity));
            return new SalesReturnItem
            {
                OriginalInvoiceItemId = original.Id, ProductId = original.ProductId, Quantity = (int)count,
                DiscountShareRefund = discount, TaxShareRefund = tax, UnitCostSnapshot = original.UnitCostSnapshot,
                LineRefundTotal = refund
            };
        }).ToArray();
        return new(invoice, header, lines);
    }

    public Task<SalesReturnReceiptDto> PreviewReturnAsync(CreateReturnCommand cmd, CancellationToken cancellationToken = default)
    {
        var request = cmd with { Lines = cmd.Lines.ToArray() };
        return scope.Read(db =>
        {
            var plan = CalculateReturn(db, request);
            return Receipt(db, plan.Header, plan.Lines);
        }, cancellationToken);
    }

    public Task<SalesReturnReceiptDto> CreateReturnAsync(CreateReturnCommand cmd, CancellationToken cancellationToken = default)
    {
        var request = cmd with { Lines = cmd.Lines.ToArray() };
        return scope.Write(db =>
        {
            Require(scope.Access.CanProcessReturns);
            var id = scope.Once(db, request.RequestId, request, () =>
            {
                var plan = CalculateReturn(db, request);
                var header = plan.Header;
                header.ReturnNumber = request.RequestId.ToString("N");
                db.Add(header);
                db.SaveChanges();
                header.ReturnNumber = FormattableString.Invariant($"RET-{header.CreatedAt:yyyyMMdd}-{header.Id:D6}");
                foreach (var line in plan.Lines) line.SalesReturnId = header.Id;
                db.AddRange(plan.Lines);
                db.SaveChanges();
                InboundStock.Apply(db, scope.User.EmployeeId, plan.Lines.Select(l => StockMovement.FromReturn(header, l)));
                return header.Id;
            });
            return Receipt(db, db.SalesReturns.Find(id)!, db.SalesReturnItems.Where(l => l.SalesReturnId == id).OrderBy(l => l.Id).ToArray());
        }, cancellationToken);
    }

    // Settle the original invoice first. The excess leaves the till immediately
    // and is not an incoming Payment or store credit against unrelated sales.
    internal static decimal Payout(decimal refund, decimal outstanding) =>
        Math.Max(0m, refund - Math.Max(0m, outstanding));

    private SalesReturnReceiptDto Receipt(InventoryDb db, SalesReturn header, SalesReturnItem[] lines)
    {
        var invoice = db.SalesInvoices.Find(header.OriginalInvoiceId)!;
        var sold = db.SalesInvoiceItems.Where(l => l.InvoiceId == invoice.Id).ToDictionary(l => l.Id);
        // Request retries must reproduce the original split even after another
        // payment or return. A preview (Id == 0) includes every posted return.
        var paid = db.Payments.Where(p => p.SalesInvoiceId == invoice.Id && p.PaidAt <= header.CreatedAt)
            .Sum(p => p.Amount);
        var prior = db.SalesReturns.Where(r => r.OriginalInvoiceId == invoice.Id && (header.Id == 0 || r.Id < header.Id))
            .Sum(r => r.RefundTotal);
        var costs = scope.Access.CanViewCostAndProfit;
        return new(header.Id, header.ReturnNumber, invoice.Id, invoice.InvoiceNumber, header.CreatedAt,
            scope.User.FullName, header.RefundTotal, costs ? header.RestoredCogs : null, header.Reason,
            lines.Select(l => new SalesReturnLineReceiptDto(l.ProductId, sold[l.OriginalInvoiceItemId].ProductNameSnapshot,
                sold[l.OriginalInvoiceItemId].ProductSkuSnapshot, l.Quantity, l.DiscountShareRefund, l.TaxShareRefund,
                l.LineRefundTotal, costs ? l.UnitCostSnapshot : null)).ToArray())
        {
            PayoutAmount = Payout(header.RefundTotal, invoice.NetTotal - paid - prior)
        };
    }
}
