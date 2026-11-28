namespace MiniMarket.Application.Devices;

public sealed record PrinterStatusDto(string Name, bool IsDefault, bool IsAvailable, string Status, string State = "unknown");
public sealed record PrinterStatusResult(bool IsWindows, string Message, IReadOnlyList<PrinterStatusDto> Printers, bool QuerySucceeded = true);

public interface IPrinterStatusService
{
    Task<PrinterStatusResult> GetPrintersAsync(CancellationToken cancellationToken = default);
}
