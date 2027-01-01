using MiniMarket.Domain.Products;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.Domain.Sales;

public sealed record RefundPlan(int LineId, string Product, decimal Quantity, decimal StockUnits,
    long AmountCents, long CashCents, long WalletCents, long CardCents, long CreditCents,
    string? WalletKind, string Station, long RemainingCents, long BeforeCents);

public sealed partial class Sale
{
    public RefundPlan QuoteRefund(int lineId, decimal quantity, decimal collected)
    {
        if (Cancellation != null) throw new ArgumentException("La venta ya está anulada.");
        var line = Items.SingleOrDefault(i => i.Id == lineId)
            ?? throw new ArgumentException("La línea ya no está disponible. Abre de nuevo la venta.");
        if (quantity <= 0 || quantity > line.Quantity || decimal.Round(quantity, line.ByWeight ? 3 : 0) != quantity)
            throw new ArgumentException("Revisa la cantidad que devuelve el cliente.");
        var before = Cents(Total);
        var amount = Cents(line.LineTotal * quantity / line.Quantity);
        if (amount >= before || (Items.Count == 1 && quantity == line.Quantity))
            throw new ArgumentException("Para devolver toda la venta usa Anular.");
        if (amount <= 0) throw new ArgumentException("La devolución debe valer por lo menos un céntimo.");
        var credit = PaymentMethod == PaymentMethod.Credit ? amount : 0;
        if (before - amount < Cents(collected))
            throw new ArgumentException("La devolución supera la deuda pendiente. Revisa los abonos del cliente.");
        if (credit == 0 && Cents(Cash + Wallet + Card) != before)
            throw new ArgumentException("Este recibo antiguo no detalla los pagos. Revisa el cobro original.");
        long Part(decimal value) => (long)decimal.Round(amount * value / Total, 0, MidpointRounding.AwayFromZero);
        var cash = Part(Cash);
        var wallet = Part(Cash + Wallet) - cash;
        var station = Number.Split('-') is ["V", var box, _, ..] ? box : "P0001";
        return new(line.Id, line.DisplayName, quantity, quantity * line.UnitsPerPresentation, amount, cash,
            wallet, amount - credit - cash - wallet, credit, WalletKind, station, before - amount, before);
    }

    public StockLot[] Return(RefundPlan plan, Product product)
    {
        var line = Items.Single(i => i.Id == plan.LineId);
        if (line.ProductId != product.Id || plan.BeforeCents != Cents(Total))
            throw new ArgumentException("Vuelve a revisar el recibo.");
        var restored = line.Return(plan);
        product.RestoreStock(plan.StockUnits, restored);
        Total = Amount(plan.RemainingCents);
        Subtotal = Items.Sum(i => i.LineTotal + i.Discount);
        Cash -= Amount(plan.CashCents);
        Wallet -= Amount(plan.WalletCents);
        Card -= Amount(plan.CardCents);
        AmountReceived = Cash + Wallet + Card + Change;
        return restored;
    }
}

public sealed partial class SaleItem
{
    internal StockLot[] Return(RefundPlan plan)
    {
        var remaining = IssuedLots.ToList();
        var restored = new List<StockLot>();
        decimal pending = plan.StockUnits;
        // Reverse the last units issued. Legacy sales have no lot breakdown.
        for (var i = remaining.Count - 1; i >= 0 && pending > 0; i--)
        {
            var lot = remaining[i];
            var take = Math.Min(lot.Quantity, pending);
            restored.Add(lot with { Quantity = take });
            if (take == lot.Quantity) remaining.RemoveAt(i);
            else remaining[i] = lot with { Quantity = lot.Quantity - take };
            pending -= take;
        }
        if (IssuedLots.Length > 0 && pending != 0) throw new ArgumentException("Revisa los lotes de la venta.");
        IssuedLots = remaining.ToArray();
        Quantity -= plan.Quantity;
        LineTotal -= Amount(plan.AmountCents);
        Discount = Math.Max(0, Amount(Cents(Quantity * UnitPrice)) - LineTotal);
        return restored.ToArray();
    }
}

// The first record archives the original receipt. Net lines feed the existing inventory and profit reports.
public sealed class SaleRefund
{
    private SaleRefund() { }
    public SaleRefund(Guid id, int saleId, RefundPlan plan, string reason, string user, string? original)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 160)
            throw new ArgumentException("Indica el motivo de la devolución en hasta 160 caracteres.");
        Id = id;
        SaleId = saleId;
        LineId = plan.LineId;
        Product = plan.Product;
        QuantityMilli = checked((long)(plan.Quantity * 1000));
        AmountCents = plan.AmountCents;
        CashCents = plan.CashCents;
        CardCents = plan.CardCents;
        WalletCents = plan.WalletCents;
        CreditCents = plan.CreditCents;
        Station = plan.Station;
        Reason = reason.Trim();
        Operator = user;
        CreatedUtc = DateTime.UtcNow;
        OriginalJson = original;
    }
    public Guid Id { get; private set; }
    public int SaleId { get; private set; }
    public int LineId { get; private set; }
    public string Product { get; private set; } = "";
    public long QuantityMilli { get; private set; }
    public long AmountCents { get; private set; }
    public long CashCents { get; private set; }
    public long CardCents { get; private set; }
    public long WalletCents { get; private set; }
    public long CreditCents { get; private set; }
    public string Station { get; private set; } = "";
    public string Reason { get; private set; } = "";
    public string Operator { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public string? OriginalJson { get; private set; }
}
