using MiniMarket.Domain.Sales;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.Application.Reports;

public sealed record ReportSummary(int SalesCount, decimal Revenue, decimal ExpensesTotal, decimal NetProfit,
    decimal Cost, decimal GrossProfit, decimal Waste, int LinesWithoutCost, decimal Yape, decimal Plin,
    decimal Cash, decimal Card, decimal OtherWallet, decimal Credit);

public sealed record ProfitData(int Count, ProfitTotals Totals, int LinesWithoutCost, decimal Yape,
    decimal Plin, decimal Cash, decimal Card, decimal OtherWallet, decimal Credit);

public interface IProfitRepository
{
    Task<ProfitData> ReadAsync(DateTime? startUtc, DateTime? endUtc, CancellationToken ct);
}

public sealed class ReportSummaryService(IProfitRepository repository)
{
    public async Task<ReportSummary> GetAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (from > to || to == DateOnly.MaxValue) throw new ArgumentException("Revisa el rango de fechas.");
        var data = await repository.ReadAsync(from?.ToDateTime(TimeOnly.MinValue).ToUniversalTime(),
            to?.AddDays(1).ToDateTime(TimeOnly.MinValue).ToUniversalTime(), ct);
        var totals = data.Totals;
        return new(data.Count, Amount(totals.Sales), Amount(totals.Expenses), Amount(totals.Net),
            Amount(totals.Cost), Amount(totals.Gross), Amount(totals.Waste), data.LinesWithoutCost,
            data.Yape, data.Plin, data.Cash, data.Card, data.OtherWallet, data.Credit);
    }
}
