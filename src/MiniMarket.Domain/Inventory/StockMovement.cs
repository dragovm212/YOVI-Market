using MiniMarket.Domain.Products;

namespace MiniMarket.Domain.Inventory;

public sealed class StockMovement
{
    private StockMovement() { }

    public StockMovement(int productId, decimal quantityChange, StockMovementType type, string reason)
    {
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (quantityChange == 0) throw new ArgumentOutOfRangeException(nameof(quantityChange), "El movimiento debe cambiar el stock.");
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Escribe el motivo del movimiento.", nameof(reason));
        if (reason.Trim().Length > 240) throw new ArgumentException("El motivo no puede superar 240 caracteres.", nameof(reason));

        ProductId = productId;
        QuantityChange = quantityChange;
        Type = type;
        Reason = reason.Trim();
        CreatedAtUtc = DateTime.UtcNow;
    }

    public long? BalanceMilli { get; private set; }
    public long? UnitCostCents { get; private set; }
    public string? Reference { get; private set; }
    public string? LotCode { get; private set; }
    public string? RecordedBy { get; private set; }
    public string? Station { get; private set; }
    public void Identify(string? recordedBy, string? station)
    {
        RecordedBy = recordedBy;
        Station = station;
    }

    public static StockMovement Record(Product product, decimal delta, StockMovementType type, string reason,
        string? reference = null, string? lotCode = null, decimal? cost = null) =>
        new(product.Id, delta, type, reason)
        {
            BalanceMilli = checked((long)(product.Stock * 1000)),
            UnitCostCents = Sales.StoreMoney.Cents(cost ?? product.PurchaseCost),
            Reference = reference, LotCode = lotCode
        };

    public static StockMovement Waste(Product product, decimal change, string reason, Guid? lotId = null)
    {
        if (change >= 0) throw new ArgumentException("La merma debe descontar existencias.");
        var lots = product.ConsumeStock(-change, lotId);
        var movement = Record(product, change, StockMovementType.Waste, reason,
            lotCode: Describe(lots));
        movement.WasteCents = Sales.StoreMoney.Cents(-change * product.PurchaseCost);
        return movement;
    }

    public static string? Describe(IEnumerable<StockLot> lots)
    {
        var codes = lots.Select(l => l.Code ?? l.ExpiresOn?.ToString("yyyy-MM-dd")).OfType<string>().Distinct().ToArray();
        return codes.Length == 0 ? null : string.Join(", ", codes);
    }

    public long WasteCents { get; private set; }
    public int Id { get; private set; }
    public int ProductId { get; private set; }
    public Product? Product { get; private set; }
    public decimal QuantityChange { get; private set; }
    public StockMovementType Type { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
}
