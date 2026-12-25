using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class PosCheckoutService(AuthSessionService auth) : IPosCheckoutService
{
    private readonly CommerceSession scope = new(auth);

    // Freeze the cart before yielding to the UI thread. Never trust client totals or stock.
    private static CheckoutCommand Snapshot(CheckoutCommand cmd) =>
        cmd with { Lines = cmd.Lines.ToArray(), Payments = cmd.Payments.ToArray() };

    private CheckoutPreviewDto Price(InventoryDb db, CheckoutCommand cmd)
    {
        Require(scope.Access.CanSellPos);
        if (cmd.DiscountAmount != 0) Require(scope.Access.CanApplyDiscounts);
        if (cmd.CustomerId is int customer && !db.Customers.Any(c => c.Id == customer)) throw Error("Customer");
        var ids = cmd.Lines.Select(l => l.ProductId).Distinct().ToArray();
        var catalog = db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { Item = p, Stock = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => (long)m.Delta) })
            .ToDictionary(x => x.Item.Id, x => (x.Item, x.Stock));
        return Calculate(cmd, catalog, db.StoreSettings.Select(s => s.DefaultTaxRate).Single());
    }

    public Task<CheckoutPreviewDto> PreviewCheckoutAsync(CheckoutCommand cmd, CancellationToken cancellationToken = default)
    {
        var cart = Snapshot(cmd);
        return scope.Read(db =>
        {
            var result = Price(db, cart);
            return scope.Access.CanViewCostAndProfit ? result : result with
            {
                TotalCogs = null, EstimatedGrossProfit = null,
                Lines = result.Lines.Select(l => l with { UnitCostSnapshot = null, LineGrossProfit = null }).ToArray()
            };
        }, cancellationToken);
    }

    public Task<InvoiceReceiptDto> CompleteSaleAsync(CheckoutCommand cmd, CancellationToken cancellationToken = default)
    {
        var cart = Snapshot(cmd);
        return scope.Write(db =>
        {
            Require(scope.Access.CanSellPos);
            var id = scope.Once(db, cart.RequestId, cart, () => Save(db, cart));
            return Receipt(db, db.SalesInvoices.Single(i => i.Id == id));
        }, cancellationToken);
    }

    private int Save(InventoryDb db, CheckoutCommand cmd)
    {
        var quote = Price(db, cmd);
        if (quote.RemainingCreditBalance > 0 && cmd.CustomerId == null) throw Error("Customer");
        var now = DateTime.Now;
        var invoice = new SalesInvoice
        {
            RequestId = cmd.RequestId, InvoiceNumber = cmd.RequestId.ToString("N"),
            CustomerId = cmd.CustomerId, EmployeeId = scope.User.EmployeeId, CreatedAt = now,
            GrossSubtotal = quote.GrossSubtotal, DiscountAmount = quote.DiscountAmount,
            TaxAmount = quote.TaxAmount, NetTotal = quote.NetTotal, TotalCogs = quote.TotalCogs!.Value
        };
        db.Add(invoice);
        db.SaveChanges();
        invoice.InvoiceNumber = FormattableString.Invariant($"INV-{now:yyyyMMdd}-{invoice.Id:D6}");
        var lines = SnapshotLines(invoice, quote);
        db.SalesInvoiceItems.AddRange(lines);
        db.SaveChanges();
        db.StockMovements.AddRange(lines.Select(l => StockMovement.ForSale(invoice, l, DateOnly.FromDateTime(now))));
        db.Payments.AddRange(cmd.Payments.Select(p => new Payment
        {
            SalesInvoiceId = invoice.Id, CustomerId = invoice.CustomerId, PaidAt = now, RequestId = Guid.NewGuid(),
            Amount = p.Amount, Method = p.Method, Note = p.Note?.Trim()
        }));
        db.SaveChanges();
        return invoice.Id;
    }

    internal static SalesInvoiceItem[] SnapshotLines(SalesInvoice invoice, CheckoutPreviewDto quote) =>
        quote.Lines.Select(l => new SalesInvoiceItem
        {
            InvoiceId = invoice.Id, ProductId = l.ProductId, ProductNameSnapshot = l.ProductName,
            ProductSkuSnapshot = l.ProductSku, Quantity = l.Quantity, UnitSalePrice = l.UnitSalePrice,
            DiscountShare = l.DiscountShare, TaxShare = l.TaxShare, LineNetTotal = l.LineNetTotal,
            UnitCostSnapshot = l.UnitCostSnapshot!.Value, LineGrossProfit = l.LineGrossProfit!.Value
        }).ToArray();

    private IQueryable<SalesInvoice> Visible(InventoryDb db)
    {
        var p = scope.Access;
        Require(p.CanSellPos || p.CanViewFinancialReports || p.CanManagePayments);
        var all = db.SalesInvoices.AsNoTracking();
        return p.CanViewFinancialReports || p.CanManagePayments ? all : all.Where(i => i.EmployeeId == scope.User.EmployeeId);
    }

    public Task<InvoiceReceiptDto?> GetInvoiceAsync(int invoiceId, CancellationToken cancellationToken = default) =>
        scope.Read(db => Visible(db).SingleOrDefault(i => i.Id == invoiceId) is { } invoice ? Receipt(db, invoice) : null, cancellationToken);

    private InvoiceReceiptDto Receipt(InventoryDb db, SalesInvoice i)
    {
        var cost = scope.Access.CanViewCostAndProfit;
        var name = db.Employees.Where(e => e.Id == i.EmployeeId).Select(e => e.FullName).Single();
        var customer = db.Customers.Where(c => c.Id == i.CustomerId).Select(c => c.Name).SingleOrDefault();
        var lines = db.SalesInvoiceItems.Where(l => l.InvoiceId == i.Id).OrderBy(l => l.Id)
            .Select(l => new InvoiceLineReceiptDto(l.Id, l.ProductId, l.ProductNameSnapshot, l.ProductSkuSnapshot,
                l.Quantity, l.UnitSalePrice, l.DiscountShare, l.TaxShare, l.LineNetTotal,
                cost ? l.UnitCostSnapshot : null, cost ? l.LineGrossProfit : null)).ToList();
        var payments = db.Payments.Where(p => p.SalesInvoiceId == i.Id).OrderBy(p => p.Id)
            .Select(p => new PaymentLineDto(p.Id, p.Method, p.Amount, p.PaidAt, p.Note)).ToList();
        var paid = payments.Sum(p => p.Amount);
        var returned = db.SalesReturns.Where(r => r.OriginalInvoiceId == i.Id).Sum(r => r.RefundTotal);
        return new(i.Id, i.InvoiceNumber, i.CreatedAt, name, i.CustomerId, customer, i.GrossSubtotal, i.DiscountAmount,
            i.TaxAmount, i.NetTotal, paid, Math.Max(0, i.NetTotal - paid - returned), cost ? i.TotalCogs : null,
            cost ? i.NetTotal - i.TaxAmount - i.TotalCogs : null, lines, payments);
    }

    public Task<PagedResult<RecentInvoiceRowDto>> QueryInvoicesAsync(InvoiceQuery query, CancellationToken cancellationToken = default) =>
        scope.Read(db => QueryInvoices(db, query), cancellationToken);

    internal PagedResult<RecentInvoiceRowDto> QueryInvoices(InventoryDb db, InvoiceQuery query)
    {
        int offset = Offset(query.PageNumber, query.PageSize);
        if (query.From > query.To) throw Error("Dates");
        var invoices = Visible(db);
        if (query.From is DateOnly from) invoices = invoices.Where(i => i.CreatedAt >= from.ToDateTime(TimeOnly.MinValue));
        if (query.To is DateOnly to) invoices = invoices.Where(i => i.CreatedAt <= to.ToDateTime(TimeOnly.MaxValue));
        if (query.CustomerId is int id) invoices = invoices.Where(i => i.CustomerId == id);
        var rows = from i in invoices
                   join c in db.Customers on i.CustomerId equals c.Id into customers
                   from c in customers.DefaultIfEmpty()
                   select new
                   {
                       Invoice = i, Customer = c == null ? null : c.Name,
                       Paid = db.Payments.Where(p => p.SalesInvoiceId == i.Id).Sum(p => p.Amount),
                       Returned = db.SalesReturns.Where(r => r.OriginalInvoiceId == i.Id).Sum(r => r.RefundTotal)
                   };
        if (query.Search?.Trim() is { Length: > 0 } term)
        {
            var number = term.ToUpperInvariant();
            rows = rows.Where(x => x.Invoice.InvoiceNumber.Contains(number) ||
                (x.Customer != null && (x.Customer.Contains(term) || x.Customer.ToUpper().Contains(number))));
        }
        if (query.UnpaidOnly) rows = rows.Where(x => x.Invoice.NetTotal > x.Paid + x.Returned);
        var count = rows.Count();
        var items = rows.OrderByDescending(x => x.Invoice.CreatedAt).ThenByDescending(x => x.Invoice.Id)
            .Skip(offset).Take(query.PageSize).ToList().Select(x => new RecentInvoiceRowDto(
                x.Invoice.Id, x.Invoice.InvoiceNumber, x.Invoice.CreatedAt, x.Customer, x.Invoice.NetTotal,
                x.Paid, Math.Max(0, x.Invoice.NetTotal - x.Paid - x.Returned),
                scope.Access.CanViewCostAndProfit ? x.Invoice.NetTotal - x.Invoice.TaxAmount - x.Invoice.TotalCogs : null)).ToArray();
        return new PagedResult<RecentInvoiceRowDto>(items, count, query.PageNumber, query.PageSize);
    }
}
