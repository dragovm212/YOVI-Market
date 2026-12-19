namespace MiniMarket.Domain.Sales;

public sealed class SaleItem
{
    private SaleItem() { }

    public SaleItem(int productId, string productName, string? productCode, decimal quantity, decimal unitPrice, decimal unitCost, bool byWeight = false)
    {
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (string.IsNullOrWhiteSpace(productName)) throw new ArgumentException("El nombre del producto es obligatorio.", nameof(productName));
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (unitCost < 0) throw new ArgumentOutOfRangeException(nameof(unitCost));

        ByWeight = byWeight;
        ProductId = productId;
        ProductName = productName.Trim();
        ProductCode = productCode;
        Quantity = quantity;
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        UnitCost = decimal.Round(unitCost, 2, MidpointRounding.AwayFromZero);
        LineTotal = decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
    }

    public bool ByWeight { get; private set; }
    public decimal Discount { get; private set; }

    public void ApplyDiscount(decimal amount)
    {
        if (amount < 0 || amount > LineTotal) throw new ArgumentException("Descuento inválido.");
        Discount += amount;
        LineTotal -= amount;
    }

    public int Id { get; private set; }
    public int SaleId { get; private set; }
    public int ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public string? ProductCode { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }
}
