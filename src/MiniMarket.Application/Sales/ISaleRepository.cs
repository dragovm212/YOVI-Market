using MiniMarket.Domain.Sales;

namespace MiniMarket.Application.Sales;

public interface ISaleRepository
{
    Task AddAsync(Sale sale, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Sale>> GetRecentAsync(int limit = 100, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Sale>> GetBetweenAsync(DateTime? startUtc, DateTime? endUtcExclusive, CancellationToken cancellationToken = default);
    Task<Sale?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Sale?> GetForCancellationAsync(int id, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
