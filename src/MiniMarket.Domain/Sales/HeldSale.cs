namespace MiniMarket.Domain.Sales;

// A suspended cart is a quote, never a payment or a stock reservation.
public sealed record HeldLine(int ProductId, string Name, string? Code, decimal Quantity, long PriceCents,
    bool ByWeight, int? PresentationId, int UnitsPerPresentation);

public sealed class HeldSale
{
    private HeldSale() { }

    public HeldSale(Guid id, string station, string cashier)
    {
        Id = id;
        Station = station;
        Cashier = cashier;
    }

    public Guid Id { get; private set; }
    public string Station { get; private set; } = "";
    public string Cashier { get; private set; } = "";
    public Guid Revision { get; private set; }
    public string RequestHash { get; private set; } = "";
    public DateTime SavedUtc { get; private set; }
    public HeldLine[] Lines { get; private set; } = [];
    public long DiscountCents { get; private set; }
    public long TotalCents { get; private set; }
    public bool Closed { get; private set; }

    public void Save(Guid revision, string requestHash, IReadOnlyList<SaleItem> items, decimal discount, HeldLine[]? display = null)
    {
        if (Closed || items.Count == 0 || revision == Guid.Empty)
            throw new ArgumentException("Revisa la venta antes de ponerla en espera.");
        var subtotal = items.Sum(i => i.LineTotal);
        Sale.ValidateDiscount(subtotal, discount);
        if (subtotal > long.MaxValue / 100m) throw new ArgumentException("Revisa el importe de la venta.");
        Lines = display ?? items.Select(i => new HeldLine(i.ProductId, i.DisplayName, i.ProductCode, i.Quantity,
            (long)(i.UnitPrice * 100), i.ByWeight, i.PresentationId, i.UnitsPerPresentation)).ToArray();
        DiscountCents = (long)(discount * 100);
        TotalCents = (long)((subtotal - discount) * 100);
        Revision = revision;
        RequestHash = requestHash;
        SavedUtc = DateTime.UtcNow;
    }

    public void Close()
    {
        // Keep the operation identifiers so delayed retries cannot recreate a paid or discarded cart.
        Closed = true;
        Lines = [];
        TotalCents = DiscountCents = 0;
    }
}
