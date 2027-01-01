using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Reports;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.Infrastructure.Reports;

public sealed class SqliteProfitRepository(MiniMarketDbContext db) : IProfitRepository
{
    public async Task<ProfitData> ReadAsync(DateTime? startUtc, DateTime? endUtc, CancellationToken ct)
    {
        var sales = db.Sales.AsNoTracking().Where(s => s.Cancellation == null);
        var expenses = db.Expenses.AsNoTracking();
        var waste = db.StockMovements.Where(m => m.Type == StockMovementType.Waste);
        if (startUtc.HasValue)
        {
            sales = sales.Where(s => s.CreatedAtUtc >= startUtc);
            expenses = expenses.Where(e => e.CreatedAtUtc >= startUtc);
            waste = waste.Where(m => m.CreatedAtUtc >= startUtc);
        }
        if (endUtc.HasValue)
        {
            sales = sales.Where(s => s.CreatedAtUtc < endUtc);
            expenses = expenses.Where(e => e.CreatedAtUtc < endUtc);
            waste = waste.Where(m => m.CreatedAtUtc < endUtc);
        }
        var payments = await sales.Select(s => new { s.Total, s.Cash, s.Card, s.Wallet, s.WalletKind, s.PaymentMethod }).ToListAsync(ct);
        var items = await (from item in db.SaleItems join sale in sales on item.SaleId equals sale.Id
                           select new { item.Quantity, item.UnitCost }).ToListAsync(ct);
        var spent = await expenses.Select(e => e.Amount).ToListAsync(ct);
        var losses = await waste.SumAsync(m => m.WasteCents, ct);
        var totals = new ProfitTotals(payments.Sum(s => Cents(s.Total)),
            items.Sum(i => Cents(i.Quantity * i.UnitCost)), spent.Sum(Cents), losses);
        return new(payments.Count, totals, items.Count(i => i.UnitCost == 0),
            payments.Where(s => s.WalletKind == "Yape").Sum(s => s.Wallet),
            payments.Where(s => s.WalletKind == "Plin").Sum(s => s.Wallet),
            payments.Sum(s => s.Cash), payments.Sum(s => s.Card),
            payments.Where(s => s.WalletKind == null).Sum(s => s.Wallet),
            payments.Where(s => s.PaymentMethod == PaymentMethod.Credit).Sum(s => s.Total));
    }
}
