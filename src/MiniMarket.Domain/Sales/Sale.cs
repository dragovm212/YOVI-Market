namespace MiniMarket.Domain.Sales;

public sealed partial class Sale
{
    private Sale() { }

    public Sale(string number, IEnumerable<SaleItem> items, PaymentMethod paymentMethod, decimal amountReceived,
        decimal discount = 0, decimal card = 0, decimal wallet = 0, string? customer = null, string? cashier = null, string? walletKind = null)
    {
        if (string.IsNullOrWhiteSpace(number)) throw new ArgumentException("El número de venta es obligatorio.", nameof(number));
        var saleItems = items.ToList();
        if (saleItems.Count == 0) throw new ArgumentException("Agrega al menos un producto a la venta.", nameof(items));
        if (!Enum.IsDefined(paymentMethod)) throw new ArgumentOutOfRangeException(nameof(paymentMethod));

        Number = number.Trim();
        Items = saleItems;
        PaymentMethod = paymentMethod;
        var priced = saleItems.Sum(item => item.LineTotal);
        Subtotal = priced + saleItems.Sum(item => item.Discount);
        ValidateDiscount(priced, discount);
        if (discount > 0)
        {
            decimal allocated = 0, running = 0;
            foreach (var item in saleItems)
            {
                running += item.LineTotal;
                var target = decimal.Round(running * discount / priced, 2, MidpointRounding.AwayFromZero);
                item.ApplyDiscount(target - allocated);
                allocated = target;
            }
        }
        Total = priced - discount;
        Cashier = cashier;
        PaymentMethod = paymentMethod;
        if (new[] { card, wallet, amountReceived }.Any(x => x < 0 || decimal.Round(x, 2) != x || x > 9999999999m))
            throw new ArgumentException("Revisa los importes de pago.");
        if (paymentMethod == PaymentMethod.Credit)
        {
            if (string.IsNullOrWhiteSpace(customer) || customer.Trim().Length > 100 || Total <= 0)
                throw new ArgumentException("Ingresa el nombre del cliente y un importe positivo.");
            Customer = customer.Trim();
        }
        else
        {
            Card = paymentMethod switch { PaymentMethod.Card => Total, PaymentMethod.Mixed => card, _ => 0 };
            Wallet = paymentMethod switch { PaymentMethod.DigitalWallet => Total, PaymentMethod.Mixed => wallet, _ => 0 };
            Cash = Total - Card - Wallet;
            if (walletKind is not (null or "Yape" or "Plin")) throw new ArgumentException("Billetera no válida.");
            WalletKind = Wallet > 0 ? walletKind : null;
            if (Cash < 0 || paymentMethod == PaymentMethod.Mixed && new[] { Cash, Card, Wallet }.Count(x => x > 0) < 2)
                throw new ArgumentException("Combina al menos dos medios sin exceder el total.");
            if (paymentMethod == PaymentMethod.Mixed && Cash == 0 && amountReceived != 0)
                throw new ArgumentException("El pago digital ya cubre la venta. Ingresa cero en efectivo.");
            var receivedCash = Cash > 0 || paymentMethod == PaymentMethod.Cash ? amountReceived : 0;
            if (receivedCash < Cash) throw new ArgumentException("Falta efectivo para cubrir la venta.");
            AmountReceived = receivedCash + Card + Wallet;
            Change = receivedCash - Cash;
        }
        CreatedAtUtc = DateTime.UtcNow;
    }

    internal static void ValidateDiscount(decimal subtotal, decimal discount)
    {
        if (discount < 0 || (discount > 0 && discount >= subtotal) || decimal.Round(discount, 2) != discount)
            throw new ArgumentException("El descuento debe ser menor que el importe de los productos.");
    }

    public int Id { get; private set; }
    public string Number { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Total { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public decimal AmountReceived { get; private set; }
    public decimal Cash { get; private set; }
    public decimal Card { get; private set; }
    public decimal Wallet { get; private set; }
    public string? Customer { get; private set; }
    public string? WalletKind { get; private set; }
    public string? Cashier { get; private set; }
    public string? RequestHash { get; private set; }
    public void IdentifyRequest(string hash) => RequestHash = hash;
    public decimal Change { get; private set; }
    public ICollection<SaleItem> Items { get; private set; } = new List<SaleItem>();
    public SaleCancellation? Cancellation { get; private set; }

    public void Cancel(string reason, string? operatorName = null) => Cancellation = new SaleCancellation(Id, reason, operatorName);
}
