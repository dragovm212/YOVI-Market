using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Sales;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Sales;

public sealed class SqliteComboRepository(MiniMarketDbContext db) : IComboRepository
{
    public Task<Combo?> ActiveAsync(int id, CancellationToken ct) =>
        db.Combos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.DisabledUtc == null, ct);
}
