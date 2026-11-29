using MiniMarket.Domain.Expenses;

namespace MiniMarket.Application.Expenses;

public interface IExpenseRepository
{
    Task AddAsync(Expense expense, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Expense>> GetBetweenAsync(DateTime? startUtc, DateTime? endUtcExclusive, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
