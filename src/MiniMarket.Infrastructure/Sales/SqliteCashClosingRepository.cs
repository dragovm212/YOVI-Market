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
        if (closing == null) await RequireLegacyDay(from, to, cancellationToken);
        return closing is null
            ? new(date, await ExpectedAsync(from, to, cancellationToken), null, null, null)
            : ToDto(closing);
    }

    public async Task<CashClosingDto> CloseAsync(DateOnly date, DateTime from, DateTime to, decimal counted, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.CashClosings.AnyAsync(row => row.Date == date, cancellationToken))
            throw new OperationConflictException("Ya existe un cierre de caja para hoy.");

        await RequireLegacyDay(from, to, cancellationToken);
        var closing = new CashClosing(date, await ExpectedAsync(from, to, cancellationToken), counted);
        database.CashClosings.Add(closing);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(closing);
    }

    // Only retain the old daily endpoint for stores that have not started using shifts.
    private async Task RequireLegacyDay(DateTime from, DateTime to, CancellationToken ct)
    {
        if (await database.Shifts.AnyAsync(s => s.OpenedUtc < to && (s.ClosedUtc == null || s.ClosedUtc >= from), ct))
            throw new OperationConflictException("Hay turnos registrados. Usa Caja para consultar o cerrar cada turno.");
    }

    private async Task<decimal> ExpectedAsync(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var sales = await database.Sales.Where(sale => sale.CreatedAtUtc >= from && sale.CreatedAtUtc < to &&
            sale.Cancellation == null)
            .Select(sale => sale.Cash).ToListAsync(cancellationToken);
        var collections = await database.Collections.Where(c => c.PaidUtc >= from && c.PaidUtc < to)
            .Select(c => c.Amount).ToListAsync(cancellationToken);
        var spent = await database.Expenses.Where(e => e.CreatedAtUtc >= from && e.CreatedAtUtc < to &&
            e.PaymentMethod == PaymentMethod.Cash).Select(e => e.Amount).ToListAsync(cancellationToken);
        return sales.Sum() + collections.Sum() - spent.Sum();
    }

    private static CashClosingDto ToDto(CashClosing closing) =>
        new(closing.Date, closing.Expected, closing.Counted, closing.Counted - closing.Expected, closing.CreatedAtUtc);
}
