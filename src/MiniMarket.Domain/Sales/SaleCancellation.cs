namespace MiniMarket.Domain.Sales;

public sealed class SaleCancellation
{
    private SaleCancellation() { }

    public SaleCancellation(int saleId, string reason, string? operatorName = null)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 240)
            throw new ArgumentException("Escribe un motivo de hasta 240 caracteres.");
        SaleId = saleId;
        CancelledBy = operatorName;
        Reason = reason.Trim();
        CreatedAtUtc = DateTime.UtcNow;
    }

    public string? CancelledBy { get; private set; }
    public int SaleId { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }
}
