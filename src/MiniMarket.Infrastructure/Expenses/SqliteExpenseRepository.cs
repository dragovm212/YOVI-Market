using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Expenses;
using MiniMarket.Domain.Expenses;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Expenses;

public sealed class SqliteExpenseRepository(MiniMarketDbContext dbContext) : IExpenseRepository
{
    public async Task AddAsync(Expense expense, CancellationToken cancellationToken = default) =>
        await dbContext.Expenses.AddAsync(expense, cancellationToken);

    public async Task<IReadOnlyList<Expense>> GetBetweenAsync(DateTime? startUtc, DateTime? endUtcExclusive, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Expenses.AsNoTracking().AsQueryable();
        if (startUtc.HasValue) query = query.Where(expense => expense.CreatedAtUtc >= startUtc.Value);
        if (endUtcExclusive.HasValue) query = query.Where(expense => expense.CreatedAtUtc < endUtcExclusive.Value);
        return await query.OrderByDescending(expense => expense.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => dbContext.SaveChangesAsync(cancellationToken);
}
