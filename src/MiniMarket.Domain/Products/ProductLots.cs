using MiniMarket.Domain.Sales;

namespace MiniMarket.Domain.Products;

// Only live quantities belong on the product. A sale stores the portions it consumed for exact returns.
public sealed record StockLot(Guid Id, string? Code, DateOnly? ExpiresOn, decimal Quantity);

public sealed partial class Product
{
    public StockLot[] Lots { get; private set; } = [];

    public StockLot[] ActiveLots() => Lots.Length == 0 && Stock > 0
        ? [new(Guid.Empty, null, ExpiresOn, Stock)] : Lots;

    private void ApplyLots(IEnumerable<StockLot> lots, decimal target)
    {
        ValidateQuantity(target);
        var next = lots.Where(l => l.Quantity > 0).OrderBy(l => l.ExpiresOn == null).ThenBy(l => l.ExpiresOn).ToArray();
        if (target < 0 || next.Sum(l => l.Quantity) != target)
            throw new ArgumentException("Revisa las cantidades de los lotes del producto.");
        Lots = next;
        Stock = target;
        ExpiresOn = next.FirstOrDefault()?.ExpiresOn;
    }

    public void SetExpiry(DateOnly? date)
    {
        if (date == ExpiresOn) return;
        if (Stock == 0) { ExpiresOn = date; return; }
        var current = ActiveLots();
        if (current.Length > 1)
            throw new ArgumentException("Hay varios lotes. Corrige la fecha de cada lote desde el kardex.");
        ApplyLots([current[0] with { ExpiresOn = date }], Stock);
    }

    public void CorrectLotDate(Guid id, DateOnly? previous, DateOnly? date)
    {
        var current = ActiveLots();
        if (!current.Any(l => l.Id == id && l.ExpiresOn == previous))
            throw new ArgumentException("El lote cambió. Actualiza el kardex.");
        ApplyLots(current.Select(l => l.Id == id ? l with { ExpiresOn = date } : l), Stock);
    }

    public void ChangeStock(decimal newStock)
    {
        if (newStock < 0) throw new ArgumentException("El ajuste dejaría el stock por debajo de cero.");
        ValidateQuantity(newStock);
        if (newStock < Stock) ConsumeStock(Stock - newStock);
        else if (newStock > Stock)
        {
            var current = ActiveLots().ToList();
            var index = current.FindIndex(l => l.Id == Guid.Empty);
            if (index < 0) current.Add(new(Guid.Empty, null, Stock == 0 ? ExpiresOn : null, newStock - Stock));
            else current[index] = current[index] with { Quantity = current[index].Quantity + newStock - Stock };
            ApplyLots(current, newStock);
        }
    }

    public StockLot Receive(decimal quantity, decimal cost, string? lot, DateOnly? expiresOn)
    {
        if (quantity is <= 0 or > int.MaxValue || lot?.Trim().Length > 50)
            throw new ArgumentException("Revisa la cantidad y el lote de " + Name + ".");
        ValidateQuantity(quantity);
        StoreMoney.Input(cost, true);
        var received = new StockLot(Guid.NewGuid(), string.IsNullOrWhiteSpace(lot) ? null : lot.Trim(), expiresOn, quantity);
        ApplyLots(ActiveLots().Append(received), Stock + quantity);
        PurchaseCost = cost;
        return received;
    }

    public StockLot[] ConsumeStock(decimal units, Guid? selectedLot = null)
    {
        ValidateQuantity(units);
        if (units <= 0 || units > Stock)
            throw new ArgumentException($"Revisa el stock de {Name}. Disponible: {Stock}.");
        var consumed = new List<StockLot>();
        var left = new List<StockLot>();
        decimal pending = units;
        foreach (var lot in ActiveLots())
        {
            var take = selectedLot == null || selectedLot == lot.Id ? Math.Min(pending, lot.Quantity) : 0;
            if (take > 0) consumed.Add(lot with { Quantity = take });
            if (take < lot.Quantity) left.Add(lot with { Quantity = lot.Quantity - take });
            pending -= take;
        }
        if (pending != 0) throw new ArgumentException("La cantidad supera el saldo del lote seleccionado.");
        ApplyLots(left, Stock - units);
        return consumed.ToArray();
    }

    public void RestoreStock(decimal units, IEnumerable<StockLot> returned)
    {
        var portions = returned.ToList();
        if (portions.Count == 0) { ChangeStock(Stock + units); return; }
        var current = ActiveLots().ToList();
        foreach (var portion in portions)
        {
            var i = current.FindIndex(l => l.Id == portion.Id);
            if (i < 0) current.Add(portion);
            else current[i] = current[i] with { Quantity = current[i].Quantity + portion.Quantity };
        }
        ApplyLots(current, Stock + units);
    }
}
