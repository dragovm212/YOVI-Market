using MiniMarket.Domain.Sales;

namespace MiniMarket.Application.Sales;

public sealed record CashClosingDto(DateOnly Date, decimal Expected, decimal? Counted, decimal? Difference, DateTime? CreatedAtUtc);

public interface ICashClosingRepository
{
    Task<CashClosingDto> ReadAsync(DateOnly date, DateTime from, DateTime to, CancellationToken cancellationToken);
    Task<CashClosingDto> CloseAsync(DateOnly date, DateTime from, DateTime to, decimal counted, CancellationToken cancellationToken);
}

public sealed class CashClosingService(ICashClosingRepository repository)
{
    private static readonly TimeSpan LimaOffset = TimeSpan.FromHours(-5);

    public Task<CashClosingDto> ReadAsync(CancellationToken cancellationToken)
    {
        var (date, from, to) = CurrentDay();
        return repository.ReadAsync(date, from, to, cancellationToken);
    }

    public Task<CashClosingDto> CloseAsync(decimal counted, CancellationToken cancellationToken)
    {
        var (date, from, to) = CurrentDay();
        return repository.CloseAsync(date, from, to, counted, cancellationToken);
    }

    private static (DateOnly Date, DateTime From, DateTime To) CurrentDay()
    {
        var date = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(LimaOffset).Date);
        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), LimaOffset).UtcDateTime;
        return (date, start, start.AddDays(1));
    }
}
