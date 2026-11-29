using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Sales;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Sales;

public sealed class SqliteSaleRepository(MiniMarketDbContext dbContext) : ISaleRepository
{
    public async Task AddAsync(Sale sale, CancellationToken cancellationToken = default) =>
        await dbContext.Sales.AddAsync(sale, cancellationToken);

    public async Task<IReadOnlyList<Sale>> GetRecentAsync(int limit = 100, CancellationToken cancellationToken = default) =>
        await dbContext.Sales.AsNoTracking().Include(sale => sale.Items).Include(sale => sale.Cancellation)
            .OrderByDescending(sale => sale.CreatedAtUtc).Take(Math.Clamp(limit, 1, 500)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Sale>> GetBetweenAsync(DateTime? startUtc, DateTime? endUtcExclusive, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Sales.AsNoTracking().Include(sale => sale.Items).Where(sale => sale.Cancellation == null);
        if (startUtc.HasValue) query = query.Where(sale => sale.CreatedAtUtc >= startUtc.Value);
        if (endUtcExclusive.HasValue) query = query.Where(sale => sale.CreatedAtUtc < endUtcExclusive.Value);
        return await query.OrderBy(sale => sale.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public Task<Sale?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Sales.AsNoTracking().Include(sale => sale.Items).Include(sale => sale.Cancellation)
            .FirstOrDefaultAsync(sale => sale.Id == id, cancellationToken);

    public Task<Sale?> GetForCancellationAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Sales.Include(sale => sale.Items).Include(sale => sale.Cancellation)
            .FirstOrDefaultAsync(sale => sale.Id == id, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
