namespace MiniMarket.Domain.Sales;

public sealed class CashClosing
{
    private CashClosing() { }

    public CashClosing(DateOnly date, decimal expected, decimal counted)
    {
        if (counted < 0 || counted > 1_000_000 || decimal.Round(counted, 2) != counted)
            throw new ArgumentException("Ingresa un importe entre S/ 0 y S/ 1 000 000 con hasta dos decimales.");
        Date = date;
        Expected = expected;
        Counted = counted;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public DateOnly Date { get; private set; }
    public decimal Expected { get; private set; }
    public decimal Counted { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
}
