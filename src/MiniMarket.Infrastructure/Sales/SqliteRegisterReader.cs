using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.Infrastructure.Sales;

public sealed record DigitalBreakdown(decimal Yape, decimal Plin, decimal Legacy, decimal Card, decimal Credit);
public sealed record ShiftFigures(RegisterBalance Cash, DigitalBreakdown Methods);

public sealed class SqliteRegisterReader(MiniMarketDbContext db)
{
    public async Task<ShiftFigures> ReadAsync(RegisterShift shift, CancellationToken ct)
    {
        var prefix = $"V-{shift.Station}-";
        var start = shift.OpenedUtc;
        var end = shift.ClosedUtc ?? DateTime.MaxValue;
        var sales = db.Sales.AsNoTracking().Where(s => s.Number.StartsWith(prefix) ||
            (shift.Station == "P0001" && !EF.Functions.Like(s.Number, "V-%-%")));
        var amounts = await sales.Where(s => s.CreatedAtUtc >= start && s.CreatedAtUtc < end)
            .Select(s => new { s.Cash, s.Wallet, s.WalletKind, s.Card, s.PaymentMethod, s.Total }).ToListAsync(ct);
        // A refund belongs to the shift in which money left the original till, even after a previous close.
        var refunds = await sales.Where(s => s.Cancellation != null && s.Cancellation.CreatedAtUtc >= start &&
            s.Cancellation.CreatedAtUtc < end)
            .Select(s => new { s.Cash, s.Wallet, s.WalletKind, s.Card, s.PaymentMethod, s.Total }).ToListAsync(ct);
        // Sale totals are now net. Reconstruct the original tender in its shift and debit
        // each partial refund only in the shift in which it was made.
        var partials = await (from r in db.SaleRefunds.AsNoTracking()
                              join s in sales on r.SaleId equals s.Id
                              where (s.CreatedAtUtc >= start && s.CreatedAtUtc < end) ||
                                  (r.CreatedUtc >= start && r.CreatedUtc < end)
                              select new { Issued = s.CreatedAtUtc >= start && s.CreatedAtUtc < end,
                                  Refunded = r.CreatedUtc >= start && r.CreatedUtc < end, s.WalletKind,
                                  r.CashCents, r.WalletCents, r.CardCents, r.CreditCents }).ToListAsync(ct);
        var issued = partials.Where(p => p.Issued).ToArray();
        var returned = partials.Where(p => p.Refunded).ToArray();
        var payments = await db.Collections.Where(c => c.Station == shift.Station && c.PaidUtc >= start && c.PaidUtc < end)
            .Select(c => c.Amount).ToListAsync(ct);
        var expenses = await db.Expenses.Where(e => e.Station == shift.Station && e.PaymentMethod == PaymentMethod.Cash &&
            e.CreatedAtUtc >= start && e.CreatedAtUtc < end).Select(e => e.Amount).ToListAsync(ct);
        var changes = await db.CashMovements.Where(m => m.ShiftId == shift.Id)
            .Select(m => new { m.Kind, m.AmountCents }).ToListAsync(ct);
        var balance = new RegisterBalance(Cents(shift.Opening), amounts.Sum(s => Cents(s.Cash)) + issued.Sum(p => p.CashCents), payments.Sum(Cents),
            changes.Where(m => m.Kind == "income").Sum(m => m.AmountCents), expenses.Sum(Cents),
            changes.Where(m => m.Kind == "withdrawal").Sum(m => m.AmountCents), refunds.Sum(s => Cents(s.Cash)) + returned.Sum(p => p.CashCents));
        decimal Wallet(string? kind) => amounts.Where(s => s.WalletKind == kind).Sum(s => s.Wallet)
            - refunds.Where(s => s.WalletKind == kind).Sum(s => s.Wallet)
            + Amount(issued.Where(p => p.WalletKind == kind).Sum(p => p.WalletCents)
                - returned.Where(p => p.WalletKind == kind).Sum(p => p.WalletCents));
        var methods = new DigitalBreakdown(Wallet("Yape"), Wallet("Plin"), Wallet(null),
            amounts.Sum(s => s.Card) - refunds.Sum(s => s.Card) + Amount(issued.Sum(p => p.CardCents) - returned.Sum(p => p.CardCents)),
            amounts.Where(s => s.PaymentMethod == PaymentMethod.Credit).Sum(s => s.Total)
            - refunds.Where(s => s.PaymentMethod == PaymentMethod.Credit).Sum(s => s.Total)
            + Amount(issued.Sum(p => p.CreditCents) - returned.Sum(p => p.CreditCents)));
        return new(balance, methods);
    }
}
