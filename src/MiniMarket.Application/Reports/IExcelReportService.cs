namespace MiniMarket.Application.Reports;

public interface IExcelReportService
{
    Task<byte[]> ExportSalesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);
    Task<byte[]> ExportInventoryAsync(CancellationToken cancellationToken = default);
    Task<byte[]> ExportExpensesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);
}
