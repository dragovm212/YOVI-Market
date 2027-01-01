using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Sales;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Sales;

public sealed class SqliteHeldSaleRepository(MiniMarketDbContext db) : IHeldSaleRepository
{
    public async Task<IReadOnlyList<HeldSale>> ListAsync(string station, string cashier, CancellationToken ct) =>
        await db.HeldSales.AsNoTracking()
            .Where(h => h.Station == station && h.Cashier == cashier && !h.Closed)
            .OrderByDescending(h => h.SavedUtc).ToListAsync(ct);

    public Task<HeldSale?> FindAsync(Guid id, string station, string cashier, CancellationToken ct) =>
        db.HeldSales.SingleOrDefaultAsync(h => h.Id == id && h.Station == station && h.Cashier == cashier, ct);

    public void Add(HeldSale hold) => db.HeldSales.Add(hold);
}
