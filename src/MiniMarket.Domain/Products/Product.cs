namespace MiniMarket.Domain.Products;

public sealed class Product
{
    private Product() { }

    public Product(string name, string? code, decimal salePrice, decimal purchaseCost, int stock, int minimumStock)
    {
        Update(name, code, salePrice, purchaseCost, minimumStock);
        if (stock < 0) throw new ArgumentException("El stock inicial no puede ser negativo.");
        Stock = stock;
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Code { get; private set; }
    public decimal SalePrice { get; private set; }
    public decimal PurchaseCost { get; private set; }
    public int Stock { get; private set; }
    public int MinimumStock { get; private set; }
    public bool IsActive { get; private set; } = true;

    public void Update(string name, string? code, decimal salePrice, decimal purchaseCost, int minimumStock)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("El nombre es obligatorio.", nameof(name));
        if (salePrice < 0) throw new ArgumentOutOfRangeException(nameof(salePrice));
        if (purchaseCost < 0) throw new ArgumentOutOfRangeException(nameof(purchaseCost));
        if (minimumStock < 0) throw new ArgumentOutOfRangeException(nameof(minimumStock));

        Name = name.Trim();
        Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        SalePrice = salePrice;
        PurchaseCost = purchaseCost;
        MinimumStock = minimumStock;
    }

    public void ChangeStock(int newStock)
    {
        if (newStock < 0) throw new ArgumentException("El ajuste dejaría el stock por debajo de cero.");
        Stock = newStock;
    }

    public void Deactivate() => IsActive = false;
}
