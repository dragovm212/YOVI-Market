namespace MiniMarket.Domain.Sales;

public static class StoreMoney
{
    public static long Cents(decimal amount) =>
        checked((long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    public static decimal Amount(long cents) => cents / 100m;

    public static long Input(decimal amount, bool allowZero = false)
    {
        if (amount < 0 || (!allowZero && amount == 0) || amount > 999999999m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException(allowZero ? "Ingresa cero o más con hasta dos decimales." :
                "Ingresa un monto mayor a cero con hasta dos decimales.");
        return Cents(amount);
    }

    public static int BasisPoints(decimal percent)
    {
        if (percent < 0 || percent > 100 || decimal.Round(percent, 2) != percent)
            throw new ArgumentException("El porcentaje debe estar entre 0 y 100 con hasta dos decimales.");
        return (int)(percent * 100);
    }
}

public sealed record ProfitTotals(long Sales, long Cost, long Expenses, long Waste)
{
    public long Gross => checked(Sales - Cost);
    public long Net => checked(Gross - Expenses - Waste);
    public static long Estimate(long sales, int basisPoints) =>
        checked((long)decimal.Round(sales * (decimal)basisPoints / 10000, 0, MidpointRounding.AwayFromZero));
}

public sealed record RegisterBalance(long Opening, long CashSales, long Collections, long Income,
    long CashExpenses, long Withdrawals, long Refunds)
{
    public long Expected => checked(Opening + CashSales + Collections + Income - CashExpenses - Withdrawals - Refunds);
    public long Difference(long counted) => checked(counted - Expected);
}

public sealed class CashMovement
{
    private CashMovement() { }
    public CashMovement(Guid requestId, int shiftId, string station, string cashier, string kind,
        decimal amount, string reason)
    {
        if (requestId == Guid.Empty || shiftId <= 0 || kind is not ("income" or "withdrawal"))
            throw new ArgumentException("Revisa el tipo de movimiento y el turno.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 160)
            throw new ArgumentException("Escribe un motivo de hasta 160 caracteres.");
        Id = requestId;
        ShiftId = shiftId;
        Station = station;
        Cashier = cashier;
        Kind = kind;
        AmountCents = StoreMoney.Input(amount);
        Reason = reason.Trim();
        CreatedUtc = DateTime.UtcNow;
    }
    public Guid Id { get; private set; }
    public int ShiftId { get; private set; }
    public string Station { get; private set; } = "";
    public string Cashier { get; private set; } = "";
    public string Kind { get; private set; } = "";
    public long AmountCents { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
}
