namespace MiniMarket.Domain.Sales;

public sealed partial class SaleItem
{
    private SaleItem() { }

    public SaleItem(int productId, string productName, string? productCode, decimal quantity, decimal unitPrice, decimal unitCost, bool byWeight = false,
        int? presentationId = null, string? presentationName = null, int unitsPerPresentation = 1)
    {
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (string.IsNullOrWhiteSpace(productName)) throw new ArgumentException("El nombre del producto es obligatorio.", nameof(productName));
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (unitCost < 0) throw new ArgumentOutOfRangeException(nameof(unitCost));

        if (unitsPerPresentation < 1 || byWeight && unitsPerPresentation != 1)
            throw new ArgumentException("Revisa las unidades de la presentación.");
        PresentationId = presentationId;
        PresentationName = presentationName;
        UnitsPerPresentation = unitsPerPresentation;
        ByWeight = byWeight;
        ProductId = productId;
        ProductName = productName.Trim();
        ProductCode = productCode;
        Quantity = quantity;
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        UnitCost = decimal.Round(unitCost, 2, MidpointRounding.AwayFromZero);
        LineTotal = decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
    }

    public Products.StockLot[] IssuedLots { get; private set; } = [];
    public void Issue(Products.Product product)
    {
        if (ProductId != product.Id || IssuedLots.Length != 0) throw new InvalidOperationException();
        IssuedLots = product.ConsumeStock(StockUnits);
    }

    public bool ByWeight { get; private set; }
    // Historical snapshot survives renaming, removing or changing the pack size.
    public int? PresentationId { get; private set; }
    public string? PresentationName { get; private set; }
    public int UnitsPerPresentation { get; private set; } = 1;
    public decimal StockUnits => Quantity * UnitsPerPresentation;
    public string DisplayName => PresentationName is null ? ProductName : $"{ProductName} · {PresentationName}";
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
