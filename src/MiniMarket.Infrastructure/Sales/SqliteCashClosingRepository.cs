using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Application.Sales;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Sales;

public sealed class SqliteCashClosingRepository(MiniMarketDbContext database) : ICashClosingRepository
{
    public async Task<CashClosingDto> ReadAsync(DateOnly date, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var closing = await database.CashClosings.AsNoTracking().SingleOrDefaultAsync(row => row.Date == date, cancellationToken);
        return closing is null
            ? new(date, await ExpectedAsync(from, to, cancellationToken), null, null, null)
            : ToDto(closing);
    }

    public async Task<CashClosingDto> CloseAsync(DateOnly date, DateTime from, DateTime to, decimal counted, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.CashClosings.AnyAsync(row => row.Date == date, cancellationToken))
            throw new OperationConflictException("Ya existe un cierre de caja para hoy.");

        var closing = new CashClosing(date, await ExpectedAsync(from, to, cancellationToken), counted);
        database.CashClosings.Add(closing);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(closing);
    }

    private async Task<decimal> ExpectedAsync(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var sales = await database.Sales.Where(sale => sale.CreatedAtUtc >= from && sale.CreatedAtUtc < to &&
            sale.Cancellation == null)
            .Select(sale => sale.Cash).ToListAsync(cancellationToken);
        var collections = await database.Collections.Where(c => c.PaidUtc >= from && c.PaidUtc < to)
            .Select(c => c.Amount).ToListAsync(cancellationToken);
        return sales.Sum() + collections.Sum();
    }

    private static CashClosingDto ToDto(CashClosing closing) =>
        new(closing.Date, closing.Expected, closing.Counted, closing.Counted - closing.Expected, closing.CreatedAtUtc);
}
