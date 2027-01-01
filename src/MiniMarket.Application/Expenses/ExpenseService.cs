using MiniMarket.Domain.Expenses;
using MiniMarket.Domain.Sales;

namespace MiniMarket.Application.Expenses;

public sealed record CreateExpenseRequest(string Description, string Category, decimal Amount, PaymentMethod PaymentMethod, string? Note, int? ShiftId = null);
public sealed record ExpenseDto(int Id, string Description, string Category, decimal Amount, PaymentMethod PaymentMethod, string? Note, DateTime CreatedAtUtc, string Station)
{
    public static ExpenseDto From(Expense expense) => new(expense.Id, expense.Description, expense.Category, expense.Amount, expense.PaymentMethod, expense.Note, expense.CreatedAtUtc, expense.Station);
}

public sealed class ExpenseService(IExpenseRepository repository)
{
    public async Task<ExpenseDto> CreateAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default, string station = "P0001")
    {
        var expense = new Expense(request.Description, request.Category, request.Amount, request.PaymentMethod, request.Note, station);
        await repository.AddAsync(expense, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return ExpenseDto.From(expense);
    }

    public async Task<IReadOnlyList<ExpenseDto>> GetBetweenAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("La fecha inicial debe ser anterior o igual a la fecha final.");
        var zone = TimeZoneInfo.Local;
        var startUtc = from.HasValue ? TimeZoneInfo.ConvertTimeToUtc(from.Value.ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        var endUtc = to.HasValue ? TimeZoneInfo.ConvertTimeToUtc(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        var expenses = await repository.GetBetweenAsync(startUtc, endUtc, cancellationToken);
        return expenses.Select(ExpenseDto.From).ToList();
    }
}
