namespace MiniMarket.Domain.Sales;

public sealed class Sale
{
    private Sale() { }

    public Sale(string number, IEnumerable<SaleItem> items, PaymentMethod paymentMethod, decimal amountReceived)
    {
        if (string.IsNullOrWhiteSpace(number)) throw new ArgumentException("El número de venta es obligatorio.", nameof(number));
        var saleItems = items.ToList();
        if (saleItems.Count == 0) throw new ArgumentException("Agrega al menos un producto a la venta.", nameof(items));
        if (!Enum.IsDefined(paymentMethod)) throw new ArgumentOutOfRangeException(nameof(paymentMethod));

        Number = number.Trim();
        Items = saleItems;
        PaymentMethod = paymentMethod;
        Subtotal = decimal.Round(saleItems.Sum(item => item.LineTotal), 2, MidpointRounding.AwayFromZero);
        Total = Subtotal;
        AmountReceived = paymentMethod == PaymentMethod.Cash ? amountReceived : Total;
        if (AmountReceived < Total) throw new ArgumentException("El monto recibido no cubre el total de la venta.", nameof(amountReceived));
        Change = paymentMethod == PaymentMethod.Cash ? decimal.Round(AmountReceived - Total, 2, MidpointRounding.AwayFromZero) : 0;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public string Number { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Total { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public decimal AmountReceived { get; private set; }
    public decimal Change { get; private set; }
    public ICollection<SaleItem> Items { get; private set; } = new List<SaleItem>();
    public SaleCancellation? Cancellation { get; private set; }

    public void Cancel(string reason) => Cancellation = new SaleCancellation(Id, reason);
}
