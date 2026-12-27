using Microsoft.EntityFrameworkCore;
using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Data.CommerceSession;
using static Stokora.Core.CheckoutPricing;

namespace Stokora.Data;

public sealed class PartyLedgerService(AuthSessionService auth) : IPartyLedgerService
{
    private readonly CommerceSession scope = new(auth);

    public Task<int> SaveCustomerAsync(SaveCustomerCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManagePayments || (scope.Access.CanSellPos && cmd.Id == null));
            return scope.Once(db, cmd.RequestId, cmd, () =>
            {
                var customer = cmd.Id is int id ? db.Customers.Find(id) ?? throw Error("Customer") : new Customer();
                customer.Name = Text(cmd.Name, 120);
                if (cmd.Phone?.Length > 40 || cmd.Note?.Length > 240) throw Error("Fields");
                customer.Phone = cmd.Phone?.Trim();
                customer.Note = cmd.Note?.Trim();
                if (!cmd.Id.HasValue) db.Add(customer);
                db.SaveChanges();
                return customer.Id;
            });
        }, cancellationToken);

    public Task<PagedResult<CustomerSummaryDto>> GetCustomersAsync(string? search, int pageNumber = 1,
        int pageSize = 25, CancellationToken cancellationToken = default) =>
        scope.Read(db =>
        {
            var finances = scope.Access.CanManagePayments || scope.Access.CanViewFinancialReports;
            Require(finances || scope.Access.CanSellPos);
            var skip = Offset(pageNumber, pageSize);
            var customers = db.Customers.AsNoTracking().AsQueryable();
            if (search?.Trim() is { Length: > 0 } term)
                customers = customers.Where(c => InventoryDb.NameContains(c.Name, term) || (c.Phone != null && c.Phone.Contains(term)));
            var count = customers.Count();
            var page = CustomerBalances(db, customers.OrderBy(c => c.Name).ThenBy(c => c.Id).Skip(skip).Take(pageSize), finances);
            return new PagedResult<CustomerSummaryDto>(page, count, pageNumber, pageSize);
        }, cancellationToken);

    internal static CustomerSummaryDto[] CustomerBalances(InventoryDb db, IQueryable<Customer> customers, bool finances)
    {
        // A return settles only its original invoice. Any excess is paid out at
        // return time, not carried as an unallocated credit against another sale.
        var outstanding = from i in db.SalesInvoices
                          let paid = db.Payments.Where(p => p.SalesInvoiceId == i.Id).Sum(p => p.Amount)
                          let returned = db.SalesReturns.Where(r => r.OriginalInvoiceId == i.Id).Sum(r => r.RefundTotal)
                          where i.NetTotal > paid + returned
                          select new { i.CustomerId, Due = i.NetTotal - paid - returned };
        return customers.Select(c => new CustomerSummaryDto(c.Id, c.Name, c.Phone, finances ? c.Note : null,
            outstanding.Where(invoice => invoice.CustomerId == c.Id).Sum(invoice => invoice.Due))).ToArray();
    }

    private sealed record Document(int Id, DateTime Time, string Number, decimal Amount);
    private sealed record Entry(int DocumentId, DateTime Time, string Number, string Type, decimal Change, int Order);

    private static Document[] Documents(InventoryDb db, PartyType type, int id)
    {
        if (type == PartyType.Customer && db.Customers.Any(c => c.Id == id))
            return db.SalesInvoices.Where(i => i.CustomerId == id).OrderBy(i => i.CreatedAt).ThenBy(i => i.Id)
                .Select(i => new Document(i.Id, i.CreatedAt, i.InvoiceNumber, i.NetTotal)).ToArray();
        if (type == PartyType.Supplier && db.Suppliers.Any(s => s.Id == id))
        {
            var orders = db.PurchaseOrders.AsNoTracking().Where(o => o.SupplierId == id &&
                (o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.PartiallyReceived))
                .OrderBy(o => o.OrderedAt).ThenBy(o => o.Id).ToArray();
            var posted = PurchaseOrderService.Posted(db, orders);
            return orders.Select(o => new Document(o.Id, o.ReceivedAt ?? o.OrderedAt, o.OrderNumber, posted[o.Id])).ToArray();
        }
        throw Error("Party");
    }

    private static IQueryable<SalesReturn> Returns(InventoryDb db, int customer) =>
        from r in db.SalesReturns join i in db.SalesInvoices on r.OriginalInvoiceId equals i.Id
        where i.CustomerId == customer select r;

    public Task<IReadOnlyList<PartyLedgerEntryDto>> GetLedgerAsync(PartyType partyType, int partyId,
        CancellationToken cancellationToken = default) =>
        scope.Read<IReadOnlyList<PartyLedgerEntryDto>>(db =>
        {
            Require(scope.Access.CanManagePayments || scope.Access.CanViewFinancialReports);
            bool customer = partyType == PartyType.Customer;
            var documents = Documents(db, partyType, partyId);
            var numbers = documents.ToDictionary(d => d.Id, d => d.Number);
            var events = documents.Select(d => new Entry(d.Id, d.Time, d.Number, customer ? nameof(SalesInvoice) : nameof(PurchaseOrder),
                d.Amount, 0)).ToList();
            if (customer)
                events.AddRange(Returns(db, partyId).OrderBy(r => r.Id)
                    .Select(r => new Entry(r.OriginalInvoiceId, r.CreatedAt, r.ReturnNumber, nameof(SalesReturn), -r.RefundTotal, 2)));
            var payments = db.Payments.AsNoTracking().Where(p => customer ? p.CustomerId == partyId : p.SupplierId == partyId)
                .OrderBy(p => p.Id).ToArray();
            foreach (var p in payments)
            {
                int id = p.SalesInvoiceId ?? p.PurchaseOrderId ?? 0;
                events.Add(new(id, p.PaidAt, numbers.GetValueOrDefault(id, $"PAY-{p.Id}"), nameof(Payment), -p.Amount, 1));
            }
            decimal balance = 0;
            var balances = new Dictionary<int, decimal>();
            return events.OrderBy(e => e.Time).ThenBy(e => e.Order).Select(e =>
            {
                // Show the entire goods credit and the amount refunded to the
                // customer on the same return row, including for historical data.
                var due = balances.GetValueOrDefault(e.DocumentId);
                var payout = e.Type == nameof(SalesReturn) ? ReturnsService.Payout(-e.Change, due) : 0m;
                balances[e.DocumentId] = due + e.Change + payout;
                balance += e.Change + payout;
                var debit = customer ? e.Change : -e.Change;
                return new PartyLedgerEntryDto(e.Time, e.Number, e.Type, Math.Max(0, debit) + payout, Math.Max(0, -debit), balance);
            }).ToArray();
        }, cancellationToken);

    public Task RecordPaymentAsync(RecordPaymentCommand cmd, CancellationToken cancellationToken = default) =>
        scope.Write(db =>
        {
            Require(scope.Access.CanManagePayments);
            return scope.Once(db, cmd.RequestId, cmd, () => Apply(db, cmd));
        }, cancellationToken);

    // A payment without a document pays the oldest open balances first, never creating an unallocated credit.
    private static int Apply(InventoryDb db, RecordPaymentCommand cmd)
    {
        CheckPayment(cmd.Method, cmd.Amount, cmd.Note);
        var customer = cmd.PartyType == PartyType.Customer;
        var expected = customer ? nameof(SalesInvoice) : nameof(PurchaseOrder);
        if (cmd.DocumentType != null && (!cmd.DocumentId.HasValue || cmd.DocumentType != expected))
            throw Error("Party");
        var documents = Documents(db, cmd.PartyType, cmd.PartyId);
        var paid = db.Payments.AsNoTracking().Where(p => customer ? p.CustomerId == cmd.PartyId : p.SupplierId == cmd.PartyId)
            .Select(p => new { Id = p.SalesInvoiceId ?? p.PurchaseOrderId ?? 0, p.Amount })
            .ToArray().GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        if (customer)
            foreach (var r in Returns(db, cmd.PartyId).Select(r => new { r.OriginalInvoiceId, r.RefundTotal }))
                paid[r.OriginalInvoiceId] = paid.GetValueOrDefault(r.OriginalInvoiceId) + r.RefundTotal;
        // Only the unpaid portion of each document is collectible. Check the
        // unallocated remainder below before inserting any payments.
        decimal left = cmd.Amount;
        var payments = new List<Payment>();
        var now = DateTime.Now;
        foreach (var doc in documents)
        {
            if (cmd.DocumentId.HasValue && cmd.DocumentId != doc.Id) continue;
            var amount = Math.Min(left, doc.Amount - paid.GetValueOrDefault(doc.Id));
            if (amount <= 0) continue;
            payments.Add(new Payment
            {
                Amount = amount, Method = cmd.Method, Note = cmd.Note?.Trim(), PaidAt = now,
                CustomerId = customer ? cmd.PartyId : null, SupplierId = customer ? null : cmd.PartyId,
                SalesInvoiceId = customer ? doc.Id : null, PurchaseOrderId = customer ? null : doc.Id,
                RequestId = payments.Count == 0 ? cmd.RequestId : Guid.NewGuid()
            });
            left -= amount;
            if (left == 0) break;
        }
        if (left != 0) throw Error("Overpaid");
        db.Payments.AddRange(payments);
        db.SaveChanges();
        return payments[0].Id;
    }
}
