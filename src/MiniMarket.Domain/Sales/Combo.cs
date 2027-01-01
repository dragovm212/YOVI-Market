using MiniMarket.Domain.Products;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.Domain.Sales;

public sealed record ComboPart(int ProductId, decimal Quantity);

// The definition is immutable. Replacing a deal creates a new id so saved carts never change composition.
public sealed class Combo
{
    private Combo() { }
    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public long PriceCents { get; private set; }
    public ComboPart[] Parts { get; private set; } = [];
    public string CreatedBy { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public string? DisabledBy { get; private set; }
    public DateTime? DisabledUtc { get; private set; }

    public Combo(string name, decimal price, ComboPart[] parts, string cashier)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 55)
            throw new ArgumentException("Escribe un nombre para el combo de hasta 55 caracteres.");
        if (parts is not { Length: >= 2 and <= 20 } ||
            parts.Any(p => p is null || p.ProductId <= 0 || p.Quantity is <= 0 or > 9999) ||
            parts.Select(p => p.ProductId).Distinct().Count() != parts.Length)
            throw new ArgumentException("Elige de 2 a 20 productos distintos con cantidades positivas.");
        Name = name.Trim();
        PriceCents = Input(price);
        Parts = parts.ToArray();
        CreatedUtc = DateTime.UtcNow;
        CreatedBy = cashier;
    }

    public void Disable(string cashier)
    {
        if (DisabledUtc != null) return;
        DisabledUtc = DateTime.UtcNow;
        DisabledBy = cashier;
    }

    public int Available(IReadOnlyDictionary<int, Product> products)
    {
        if (DisabledUtc.HasValue) return 0;
        int count = int.MaxValue;
        foreach (var part in Parts)
        {
            if (!products.TryGetValue(part.ProductId, out var p) || !p.IsActive) return 0;
            p.ValidateQuantity(part.Quantity);
            count = (int)Math.Min(count, decimal.Floor(p.Stock / part.Quantity));
        }
        return count;
    }

    public List<SaleItem> Expand(IReadOnlyDictionary<int, Product> products, decimal count)
    {
        if (count <= 0 || count > 9999 || count != decimal.Truncate(count))
            throw new ArgumentException("Vende el combo por unidades completas.");
        var lines = new List<SaleItem>();
        foreach (var part in Parts)
        {
            if (!products.TryGetValue(part.ProductId, out var p) || !p.IsActive || DisabledUtc.HasValue)
                throw new ArgumentException("Un producto del combo ya no está disponible.");
            p.ValidateQuantity(part.Quantity);
            lines.Add(new SaleItem(p.Id, p.Name, p.Code, count * part.Quantity, p.EffectivePrice,
                p.PurchaseCost, p.ByWeight, presentationName: "Combo " + Name));
        }
        var regular = lines.Sum(i => i.LineTotal);
        var target = Amount(PriceCents) * count;
        if (target > regular)
            throw new ArgumentException("Los productos de " + Name + " cuestan menos por separado. Revisa las promociones.");
        // Cumulative allocation keeps the sum exact, even for kilos and fractional cents.
        decimal accumulated = 0, allocated = 0;
        foreach (var item in lines)
        {
            accumulated += item.LineTotal;
            var net = decimal.Round(accumulated / regular * target, 2, MidpointRounding.AwayFromZero);
            item.ApplyDiscount(item.LineTotal - (net - allocated));
            allocated = net;
        }
        return lines;
    }
}
