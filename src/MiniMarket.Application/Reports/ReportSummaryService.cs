using MiniMarket.Application.Expenses;
using MiniMarket.Application.Sales;

namespace MiniMarket.Application.Reports;

public sealed record ReportSummary(int SalesCount, decimal Revenue, decimal ExpensesTotal, decimal NetProfit);

public sealed class ReportSummaryService(SaleService sales, ExpenseService expenses)
{
    public async Task<ReportSummary> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var salesInPeriod = await sales.GetBetweenAsync(from, to, cancellationToken);
        var expensesInPeriod = await expenses.GetBetweenAsync(from, to, cancellationToken);
        var revenue = salesInPeriod.Sum(sale => sale.Total);
        var cost = salesInPeriod.Sum(sale => sale.Items.Sum(item => item.UnitCost * item.Quantity));
        var expensesTotal = expensesInPeriod.Sum(expense => expense.Amount);
        return new ReportSummary(salesInPeriod.Count, revenue, expensesTotal, revenue - cost - expensesTotal);
    }
}
