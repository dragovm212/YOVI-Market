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

    public int Id { get; private set; }
    public int ProductId { get; private set; }
    public Product? Product { get; private set; }
    public decimal QuantityChange { get; private set; }
    public StockMovementType Type { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
}
