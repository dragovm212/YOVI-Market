using MiniMarket.Application.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;
using MiniMarket.Domain.Products;
using System.Text.Json.Serialization;

namespace MiniMarket.Application.Sales;

// Omitting absent fields keeps request hashes stable when retrying a sale from an older checkout.
public sealed record SaleLineRequest(int ProductId, decimal Quantity, decimal? Price = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PresentationId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? UnitsPerPresentation = null);
public sealed record RegisterSaleRequest(IReadOnlyList<SaleLineRequest> Items, PaymentMethod PaymentMethod, decimal AmountReceived,
    decimal Discount = 0, decimal Card = 0, decimal Wallet = 0, string? Customer = null,
    Guid? RequestId = null, decimal? ExpectedTotal = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? WalletKind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HeldReference? Held = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequireOpenShift = false);
public sealed record SaleItemDto(int ProductId, string ProductName, string? ProductCode, decimal Quantity, decimal UnitPrice, decimal UnitCost, decimal LineTotal, bool ByWeight, decimal Discount,
    int? PresentationId, string? PresentationName, int UnitsPerPresentation, int LineId);
public sealed record CancelSaleRequest(string Reason, bool RequireOpenShift = false);
public sealed record SaleDto(int Id, string Number, DateTime CreatedAtUtc, decimal Subtotal, decimal Total, PaymentMethod PaymentMethod, decimal AmountReceived, decimal Change, IReadOnlyList<SaleItemDto> Items, DateTime? CancelledAtUtc, string? CancellationReason, decimal Cash, decimal Card, decimal Wallet, string? Customer, string? Cashier, string? WalletKind = null, long ReturnedCents = 0)
{
    public static SaleDto From(Sale sale) => new(
        sale.Id,
        sale.Number,
        DateTime.SpecifyKind(sale.CreatedAtUtc, DateTimeKind.Utc),
        sale.Subtotal,
        sale.Total,
        sale.PaymentMethod,
        sale.AmountReceived,
        sale.Change,
        sale.Items.Select(item => new SaleItemDto(item.ProductId, item.DisplayName, item.ProductCode, item.Quantity, item.UnitPrice, item.UnitCost, item.LineTotal, item.ByWeight, item.Discount,
            item.PresentationId, item.PresentationName, item.UnitsPerPresentation, item.Id)).ToList(),
        sale.Cancellation?.CreatedAtUtc,
        sale.Cancellation?.Reason, sale.Cash, sale.Card, sale.Wallet, sale.Customer, sale.Cashier, sale.WalletKind);
}

public interface IComboRepository
{
    Task<Combo?> ActiveAsync(int id, CancellationToken ct);
}

public sealed class SaleService(IProductRepository products, ISaleRepository sales, IComboRepository combos)
{
    public async Task<IReadOnlyList<SaleDto>> GetRecentAsync(CancellationToken cancellationToken = default) =>
        (await sales.GetRecentAsync(cancellationToken: cancellationToken)).Select(SaleDto.From).ToList();

    public async Task<IReadOnlyList<SaleDto>> GetBetweenAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("La fecha inicial debe ser anterior o igual a la fecha final.");

        var zone = TimeZoneInfo.Local;
        var startUtc = from.HasValue ? TimeZoneInfo.ConvertTimeToUtc(from.Value.ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        var endUtc = to.HasValue ? TimeZoneInfo.ConvertTimeToUtc(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        return (await sales.GetBetweenAsync(startUtc, endUtc, cancellationToken)).Select(SaleDto.From).ToList();
    }

    public async Task<SaleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var sale = await sales.GetByIdAsync(id, cancellationToken);
        return sale is null ? null : SaleDto.From(sale);
    }

    public async Task<SaleDto?> CancelAsync(int id, CancelSaleRequest request, CancellationToken cancellationToken, string? operatorName = null)
    {
        var sale = await sales.GetForCancellationAsync(id, cancellationToken);
        if (sale is null) return null;
        if (sale.Cancellation is not null)
            throw new OperationConflictException("La venta ya está anulada.");

        sale.Cancel(request.Reason, operatorName);
        foreach (var line in sale.Items.GroupBy(item => item.ProductId))
        {
            var product = await products.GetByIdAsync(line.Key, cancellationToken)
                ?? throw new OperationConflictException("Falta un producto de la venta.");
            var units = line.Sum(item => item.StockUnits);
            if (product.Stock + units > int.MaxValue)
                throw new OperationConflictException("El stock resultante excede el máximo permitido.");
            var restored = line.SelectMany(i => i.IssuedLots).ToArray();
            product.RestoreStock(units, restored);
            var original = line.First();
            await products.AddStockMovementAsync(StockMovement.Record(product, units, StockMovementType.Return,
                "Anulación de venta", sale.Number, StockMovement.Describe(restored),
                original.UnitCost / original.UnitsPerPresentation), cancellationToken);
        }

        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }

    // Price and validate both paths identically. Only RegisterAsync consumes the quoted stock.
    internal async Task<(List<SaleItem> Items, List<(Product Product, decimal Units)> Stock, HeldLine[]? Display)> QuoteAsync(
        IReadOnlyList<SaleLineRequest> items, CancellationToken cancellationToken)
    {
        if (items is null || items.Count == 0)
            throw new ArgumentException("Agrega al menos un producto a la venta.");
        if (items.Any(item => item is null || item.Quantity is <= 0 or > int.MaxValue))
            throw new ArgumentException("Revisa la cantidad de cada producto.");

        var saleItems = new List<SaleItem>();
        var used = new Dictionary<int, Product>();
        if (items.Any(i => i.ProductId is 0 or int.MinValue))
            throw new ArgumentException("Revisa los productos de la venta.");
        foreach (var group in items.Where(i => i.ProductId > 0).GroupBy(item => item.ProductId))
        {
            var product = await products.GetByIdAsync(group.Key, cancellationToken);
            if (product is null || !product.IsActive)
                throw new OperationConflictException($"El producto con código interno {group.Key} no está disponible.");
            decimal units = 0;
            foreach (var lines in group.GroupBy(row => row.PresentationId))
            {
                var presentation = lines.Key is null ? null : product.Presentations.SingleOrDefault(p => p.Id == lines.Key)
                    ?? throw new OperationConflictException($"La presentación de {product.Name} ya no está disponible.");
                var factor = presentation?.Units ?? 1;
                var price = product.PriceFor(presentation);
                foreach (var row in lines)
                {
                    product.ValidateQuantity(row.Quantity);
                    if (row.UnitsPerPresentation is { } expectedUnits && expectedUnits != factor)
                        throw new OperationConflictException($"Cambió la presentación de {product.Name}. Revisa el carrito.");
                    if (row.Price is { } expectedPrice && expectedPrice != price)
                        throw new OperationConflictException($"Cambió el precio de {product.Name}. Revisa el carrito.");
                }
                var quantity = lines.Sum(row => row.Quantity);
                units += quantity * factor;
                if (units > product.Stock)
                    throw new OperationConflictException($"Stock insuficiente para {product.Name}. Disponible: {product.Stock}.");
                saleItems.Add(new SaleItem(product.Id, product.Name, presentation?.Code ?? product.Code,
                    quantity, price, product.PurchaseCost * factor, product.ByWeight,
                    presentation?.Id, presentation?.Name, factor));
            }
            used.Add(product.Id, product);
        }

        // Negative catalog ids refer only to immutable combos. The client cannot choose their contents.
        List<HeldLine>? display = null;
        foreach (var group in items.Where(i => i.ProductId < 0).GroupBy(i => i.ProductId))
        {
            display ??= saleItems.Select(i => new HeldLine(i.ProductId, i.DisplayName, i.ProductCode, i.Quantity,
                StoreMoney.Cents(i.UnitPrice), i.ByWeight, i.PresentationId, i.UnitsPerPresentation)).ToList();
            var combo = await combos.ActiveAsync(-group.Key, cancellationToken)
                ?? throw new OperationConflictException("El combo ya no está disponible. Revisa el carrito.");
            if (group.Any(i => i.Price != StoreMoney.Amount(combo.PriceCents) || i.PresentationId != null ||
                i.UnitsPerPresentation is not (null or 1) || decimal.Truncate(i.Quantity) != i.Quantity))
                throw new OperationConflictException("Revisa el precio y la cantidad del combo.");
            foreach (var part in combo.Parts)
                if (!used.ContainsKey(part.ProductId))
                    used[part.ProductId] = await products.GetByIdAsync(part.ProductId, cancellationToken)
                        ?? throw new OperationConflictException("Falta un producto del combo.");
            var count = group.Sum(i => i.Quantity);
            saleItems.AddRange(combo.Expand(used, count));
            display.Add(new(group.Key, combo.Name, null, count, combo.PriceCents, false, null, 1));
        }
        var stock = new List<(Product, decimal)>();
        foreach (var group in saleItems.GroupBy(i => i.ProductId))
        {
            var p = used[group.Key];
            var qty = group.Sum(i => i.StockUnits);
            if (qty > p.Stock)
                throw new OperationConflictException($"Stock insuficiente para {p.Name}. Disponible: {p.Stock}.");
            stock.Add((p, qty));
        }
        return (saleItems, stock, display?.ToArray());
    }

    public static string SaleNumber(string station, Guid requestId) => $"V-{station}-{requestId:N}".ToUpperInvariant();

    public async Task<SaleDto> RegisterAsync(RegisterSaleRequest request, CancellationToken cancellationToken = default, string station = "P0001",
        string? cashier = null, string? requestHash = null)
    {
        var (saleItems, stock, _) = await QuoteAsync(request.Items, cancellationToken);
        var number = SaleNumber(station, request.RequestId ?? Guid.NewGuid());
        var sale = new Sale(number, saleItems, request.PaymentMethod, request.AmountReceived,
            request.Discount, request.Card, request.Wallet, request.Customer, cashier, request.WalletKind);
        if (requestHash is not null) sale.IdentifyRequest(requestHash);
        if (request.ExpectedTotal is { } total && total != sale.Total)
            throw new OperationConflictException("Cambió el total de la venta. Comprueba precios y promociones.");
        var byProduct = saleItems.ToLookup(i => i.ProductId);
        foreach (var (product, units) in stock)
        {
            var lines = byProduct[product.Id];
            foreach (var item in lines) item.Issue(product);
            await products.AddStockMovementAsync(StockMovement.Record(product, -units, StockMovementType.Sale,
                "Venta", number, StockMovement.Describe(lines.SelectMany(i => i.IssuedLots))), cancellationToken);
        }
        await sales.AddAsync(sale, cancellationToken);
        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }
}
