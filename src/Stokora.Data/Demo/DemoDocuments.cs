using Stokora.Core;
using Stokora.Core.Contracts;

namespace Stokora.Data;

internal sealed partial class DemoCommerce
{
    private void AddPurchases(Supplier[] suppliers)
    {
        var orders = new List<(PurchaseOrder Order, (StockMovement? Move, PurchaseOrderItem Line)[] Items)>();
        var groups = movements.Where(m => m.Kind == MovementKind.Receipt)
            .GroupBy(m => (m.Day, SupplierId: products[m.ProductId].DefaultSupplierId!.Value)).OrderBy(g => g.Key.Day);
        foreach (var group in groups)
        {
            var supplier = suppliers.Single(s => s.Id == group.Key.SupplierId);
            var received = At(group.Key.Day, 8, 15);
            var partial = group.Key.Day >= today.AddDays(-6) && supplier == suppliers[0];
            var items = group.Select(m => ((StockMovement?)m, new PurchaseOrderItem
            {
                ProductId = m.ProductId, UnitCost = m.UnitCostSnapshot,
                OrderedQty = m.Quantity + (partial ? 3 : 0), ReceivedQty = m.Quantity
            })).ToArray();
            Add(supplier, received.AddDays(-supplier.LeadTimeDays), received,
                partial ? PurchaseOrderStatus.PartiallyReceived : PurchaseOrderStatus.Received, items);
        }
        var reorder = products.Values.Where(p => p.DefaultSupplierId == suppliers[3].Id).Take(3)
            .Select(p => ((StockMovement?)null, new PurchaseOrderItem
            {
                ProductId = p.Id, OrderedQty = 24, UnitCost = p.WeightedCost
            })).ToArray();
        if (reorder.Length != 0) Add(suppliers[3], At(today, 10), null, PurchaseOrderStatus.Ordered, reorder);
        db.SaveChanges();
        foreach (var (order, items) in orders)
        {
            foreach (var (_, line) in items)
            {
                line.PurchaseOrderId = order.Id;
                db.PurchaseOrderItems.Add(line);
            }
            if (order.ReceivedAt is not DateTime paidAt) continue;
            var amount = items.Sum(i => i.Line.UnitCost * i.Line.ReceivedQty);
            if (paidAt.Date >= now.Date.AddDays(-7)) amount = decimal.Round(amount / 2, 2);
            db.Payments.Add(new Payment
            {
                PurchaseOrderId = order.Id, SupplierId = order.SupplierId, RequestId = Guid.NewGuid(),
                PaidAt = paidAt, Amount = amount, Method = PaymentMethod.BankTransfer
            });
        }
        db.SaveChanges();
        foreach (var (order, items) in orders)
            foreach (var (move, line) in items)
                if (move != null) Link(move, nameof(PurchaseOrder), order.Id, line.Id, order.OrderNumber);

        void Add(Supplier supplier, DateTime ordered, DateTime? received, PurchaseOrderStatus status,
            (StockMovement? Move, PurchaseOrderItem Line)[] lines)
        {
            var order = new PurchaseOrder
            {
                OrderNumber = FormattableString.Invariant($"PO-D{ordered:yyyyMMdd}-{orders.Count + 1:D4}"),
                EmployeeId = employeeId, SupplierId = supplier.Id, RequestId = Guid.NewGuid(),
                OrderedAt = ordered, ReceivedAt = received, Status = status,
                TotalCost = lines.Sum(i => i.Line.OrderedQty * i.Line.UnitCost)
            };
            db.PurchaseOrders.Add(order);
            orders.Add((order, lines));
        }
    }

    private void AddSales(Customer[] customers)
    {
        var catalog = products.ToDictionary(p => p.Key, p => (Item: p.Value, Stock: 0L));
        var sales = new List<(SalesInvoice Invoice, StockMovement[] Moves, CheckoutPreviewDto Quote)>();
        foreach (var day in movements.GroupBy(m => m.Day).OrderBy(g => g.Key))
        {
            foreach (var m in day.Where(m => m.Delta > 0))
                catalog[m.ProductId] = (products[m.ProductId], catalog[m.ProductId].Stock + m.Delta);
            int hour = 9;
            foreach (var cart in day.Where(m => m.Kind == MovementKind.Sale).Chunk(3))
            {
                int n = sales.Count + 1;
                int? customerId = n % 4 == 0 ? null : customers[n % customers.Length].Id;
                var items = cart.Select(m => new CheckoutLineCommand(m.ProductId, m.Quantity)).ToArray();
                var cmd = new CheckoutCommand(items, n % 8 == 0 ? 10m : 0m, [], customerId, Guid.NewGuid());
                var quote = CheckoutPricing.Calculate(cmd, catalog, settings.DefaultTaxRate);
                var invoice = new SalesInvoice
                {
                    InvoiceNumber = FormattableString.Invariant($"INV-D{day.Key:yyyyMMdd}-{n:D4}"),
                    EmployeeId = employeeId, CustomerId = customerId, RequestId = cmd.RequestId,
                    CreatedAt = At(day.Key, hour++, n * 17 % 60), GrossSubtotal = quote.GrossSubtotal,
                    DiscountAmount = quote.DiscountAmount, TaxAmount = quote.TaxAmount,
                    NetTotal = quote.NetTotal, TotalCogs = quote.TotalCogs!.Value
                };
                db.SalesInvoices.Add(invoice);
                sales.Add((invoice, cart, quote));
                foreach (var m in cart)
                    catalog[m.ProductId] = (products[m.ProductId], catalog[m.ProductId].Stock + m.Delta);
            }
        }
        db.SaveChanges();
        var links = new List<(SalesInvoice Invoice, StockMovement Move, SalesInvoiceItem Line)>();
        var returns = new List<(SalesReturn Header, SalesInvoiceItem Original)>();
        foreach (var (invoice, moves, quote) in sales)
        {
            var lines = PosCheckoutService.SnapshotLines(invoice, quote);
            db.SalesInvoiceItems.AddRange(lines);
            foreach (var line in lines)
                links.Add((invoice, moves.Single(m => m.ProductId == line.ProductId), line));
            int age = (now.Date - invoice.CreatedAt.Date).Days;
            decimal amount = invoice.NetTotal;
            var paidAt = invoice.CreatedAt;
            if (invoice.CustomerId != null && age is >= 2 and <= 50 && lines.Length > 1 &&
                invoice.Id % 11 == 0 && lines.FirstOrDefault(l => newIds.Contains(l.ProductId)) is { } original)
            {
                // A customer on credit brought one full line back before settling the balance.
                paidAt = invoice.CreatedAt.AddDays(1);
                var header = new SalesReturn
                {
                    ReturnNumber = FormattableString.Invariant($"RET-D{paidAt:yyyyMMdd}-{returns.Count + 1:D3}"),
                    CreatedAt = paidAt, EmployeeId = employeeId, OriginalInvoiceId = invoice.Id,
                    RequestId = Guid.NewGuid(), RefundTotal = original.LineNetTotal,
                    RestoredCogs = original.Quantity * original.UnitCostSnapshot
                };
                db.SalesReturns.Add(header);
                returns.Add((header, original));
                amount -= original.LineNetTotal;
            }
            if (age <= 10 && invoice.CustomerId.HasValue)
            {
                if (invoice.Id % 7 == 0) continue;
                if (invoice.Id % 3 == 0) amount = decimal.Round(amount / 2, 2);
            }
            db.Payments.Add(new Payment
            {
                SalesInvoiceId = invoice.Id, CustomerId = invoice.CustomerId, PaidAt = paidAt,
                RequestId = Guid.NewGuid(), Amount = amount,
                Method = invoice.Id % 2 == 0 ? PaymentMethod.Cash : PaymentMethod.Card
            });
        }
        db.SaveChanges();
        foreach (var (invoice, move, line) in links)
            Link(move, nameof(SalesInvoice), invoice.Id, line.Id, invoice.InvoiceNumber);
        var refunded = returns.Select(r => new SalesReturnItem
        {
            SalesReturnId = r.Header.Id, OriginalInvoiceItemId = r.Original.Id, ProductId = r.Original.ProductId,
            Quantity = r.Original.Quantity, UnitCostSnapshot = r.Original.UnitCostSnapshot,
            LineRefundTotal = r.Original.LineNetTotal, DiscountShareRefund = r.Original.DiscountShare,
            TaxShareRefund = r.Original.TaxShare
        }).ToArray();
        db.SalesReturnItems.AddRange(refunded);
        db.SaveChanges();
        for (int i = 0; i < refunded.Length; i++)
            db.StockMovements.Add(StockMovement.FromReturn(returns[i].Header, refunded[i]));
    }

    private void AddExpenses()
    {
        for (int weeks = 0; weeks < 13; weeks++)
        {
            var day = today.AddDays(-7 * weeks);
            Add(day, "Teslimat", "Kargo", 145 + weeks % 4 * 35);
            if (weeks % 2 == 1) Add(day, "Ambalaj", "Malzeme", 380 + weeks * 10);
        }
        for (var month = new DateOnly(today.Year, today.Month, 1); month >= today.AddDays(-89); month = month.AddMonths(-1))
        {
            Add(month, "Mağaza kirası", "Kira", 12500);
            if (month.AddDays(8) <= today) Add(month.AddDays(8), "Elektrik ve su", "Faturalar", 1970);
        }

        void Add(DateOnly day, string title, string category, decimal amount) => db.Expenses.Add(new Expense
        {
            Title = title, Category = category, Amount = amount, Day = day, RequestId = Guid.NewGuid()
        });
    }
}
