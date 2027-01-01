namespace MiniMarket.Domain.Products;

public sealed partial class Product
{
    private Product() { }

    public Product(string name, string? code, decimal salePrice, decimal purchaseCost, decimal stock, decimal minimumStock, bool byWeight = false, DateOnly? expiresOn = null)
    {
        ByWeight = byWeight;
        ExpiresOn = expiresOn;
        Update(name, code, salePrice, purchaseCost, minimumStock);
        if (stock < 0) throw new ArgumentException("El stock inicial no puede ser negativo.");
        ChangeStock(stock);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Code { get; private set; }
    public decimal SalePrice { get; private set; }
    public decimal PurchaseCost { get; private set; }
    public decimal Stock { get; private set; }
    public decimal MinimumStock { get; private set; }
    public bool IsActive { get; private set; } = true;

    public decimal PromoPercent { get; private set; }
    public DateOnly? PromoEnd { get; private set; }
    public decimal EffectivePrice => PriceFor(null);
    private readonly List<ProductPresentation> _presentations = [];
    public IReadOnlyCollection<ProductPresentation> Presentations => _presentations;

    public decimal PriceFor(ProductPresentation? presentation)
    {
        var price = presentation?.SalePrice ?? SalePrice;
        return PromoPercent > 0 && PromoEnd >= DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5))
            ? decimal.Round(price * (100 - PromoPercent) / 100, 2, MidpointRounding.AwayFromZero)
            : price;
    }

    public void SetPresentations(IReadOnlyList<PresentationSpec> specs)
    {
        if (ByWeight && specs.Count > 0)
            throw new ArgumentException("Las presentaciones por unidad no aplican a productos por kilo.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Normal" };
        var retained = new HashSet<int>();
        foreach (var spec in specs)
        {
            if (spec is null || string.IsNullOrWhiteSpace(spec.Name) || spec.Name.Trim().Length > 40)
                throw new ArgumentException("Escribe un nombre de hasta 40 caracteres para cada presentación.");
            if (!names.Add(spec.Name.Trim()))
                throw new ArgumentException("Usa nombres distintos. Normal ya corresponde a la unidad.");
            if (spec.Id is not { } id)
                _presentations.Add(new ProductPresentation(spec));
            else
            {
                var existing = _presentations.SingleOrDefault(p => p.Id == id && id > 0);
                if (existing is null || !retained.Add(id))
                    throw new ArgumentException("Revisa las presentaciones. Vuelve a abrir el producto.");
                existing.Update(spec);
            }
        }
        _presentations.RemoveAll(p => p.Id != 0 && !retained.Contains(p.Id));
    }

    public void SetPromotion(decimal percent, DateOnly? end)
    {
        if (percent < 0 || percent >= 100 || decimal.Round(percent, 2) != percent || percent > 0 && end is null)
            throw new ArgumentException("Indica un porcentaje menor de 100 y una fecha de fin.");
        PromoPercent = percent;
        PromoEnd = percent > 0 ? end : null;
    }

    public string? Category { get; private set; }
    public void SetCategory(string? category)
    {
        if (category?.Trim().Length > 40) throw new ArgumentException("La categoría admite hasta 40 caracteres.");
        Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
    }

    public bool ByWeight { get; private set; }
    public DateOnly? ExpiresOn { get; private set; }


    public void ValidateQuantity(decimal value)
    {
        if (value > int.MaxValue || decimal.Round(value, ByWeight ? 3 : 0) != value)
            throw new ArgumentException(ByWeight ? "Ingresa un peso válido con hasta tres decimales." : "Ingresa una cantidad entera de unidades.");
    }

    public void Update(string name, string? code, decimal salePrice, decimal purchaseCost, decimal minimumStock)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("El nombre es obligatorio.", nameof(name));
        if (salePrice < 0) throw new ArgumentOutOfRangeException(nameof(salePrice));
        if (purchaseCost < 0) throw new ArgumentOutOfRangeException(nameof(purchaseCost));
        if (minimumStock < 0) throw new ArgumentOutOfRangeException(nameof(minimumStock));

        ValidateQuantity(minimumStock);
        if (decimal.Round(salePrice, 2) != salePrice || decimal.Round(purchaseCost, 2) != purchaseCost)
            throw new ArgumentException("Usa hasta dos decimales en precios y costos.");
        Name = name.Trim();
        Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        SalePrice = salePrice;
        PurchaseCost = purchaseCost;
        MinimumStock = minimumStock;
    }

    public void Deactivate() => IsActive = false;
}
