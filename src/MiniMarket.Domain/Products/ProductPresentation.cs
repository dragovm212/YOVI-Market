namespace MiniMarket.Domain.Products;

// The base product owns the stock. A presentation only defines how it is sold.
public sealed class ProductPresentation
{
    private ProductPresentation() { }

    internal ProductPresentation(PresentationSpec spec) => Update(spec);

    public int Id { get; private set; }
    public int ProductId { get; private set; }
    public string Name { get; private set; } = "";
    public string? Code { get; private set; }
    public int Units { get; private set; }
    public long PriceCents { get; private set; }
    public decimal SalePrice => PriceCents / 100m;

    internal void Update(PresentationSpec spec)
    {
        if (spec.Units is < 1 or > 99999)
            throw new ArgumentException("Indica de 1 a 99 999 unidades por presentación.");
        if (spec.Price is <= 0 or > 9999999.99m || decimal.Round(spec.Price, 2) != spec.Price)
            throw new ArgumentException("Indica un precio de presentación mayor a cero, con hasta dos decimales.");
        if (spec.Code?.Trim().Length > 80)
            throw new ArgumentException("El código admite hasta 80 caracteres.");
        Name = spec.Name.Trim();
        Code = string.IsNullOrWhiteSpace(spec.Code) ? null : spec.Code.Trim();
        Units = spec.Units;
        PriceCents = (long)(spec.Price * 100m);
    }
}

public sealed record PresentationSpec(string Name, int Units, decimal Price, string? Code = null, int? Id = null);
