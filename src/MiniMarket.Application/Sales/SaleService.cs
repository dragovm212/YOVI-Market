using MiniMarket.Application.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;

namespace MiniMarket.Application.Sales;

public sealed record SaleLineRequest(int ProductId, decimal Quantity, decimal? Price = null);
public sealed record RegisterSaleRequest(IReadOnlyList<SaleLineRequest> Items, PaymentMethod PaymentMethod, decimal AmountReceived,
    decimal Discount = 0, decimal Card = 0, decimal Wallet = 0, string? Customer = null,
    Guid? RequestId = null, decimal? ExpectedTotal = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? WalletKind = null);
public sealed record SaleItemDto(int ProductId, string ProductName, string? ProductCode, decimal Quantity, decimal UnitPrice, decimal UnitCost, decimal LineTotal, bool ByWeight, decimal Discount);
public sealed record CancelSaleRequest(string Reason);
public sealed record SaleDto(int Id, string Number, DateTime CreatedAtUtc, decimal Subtotal, decimal Total, PaymentMethod PaymentMethod, decimal AmountReceived, decimal Change, IReadOnlyList<SaleItemDto> Items, DateTime? CancelledAtUtc, string? CancellationReason, decimal Cash, decimal Card, decimal Wallet, string? Customer, string? Cashier, string? WalletKind = null)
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
        sale.Items.Select(item => new SaleItemDto(item.ProductId, item.ProductName, item.ProductCode, item.Quantity, item.UnitPrice, item.UnitCost, item.LineTotal, item.ByWeight, item.Discount)).ToList(),
        sale.Cancellation?.CreatedAtUtc,
        sale.Cancellation?.Reason, sale.Cash, sale.Card, sale.Wallet, sale.Customer, sale.Cashier, sale.WalletKind);
}

public sealed class SaleService(IProductRepository products, ISaleRepository sales)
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

    public async Task<SaleDto?> CancelAsync(int id, CancelSaleRequest request, CancellationToken cancellationToken)
    {
        var sale = await sales.GetForCancellationAsync(id, cancellationToken);
        if (sale is null) return null;
        if (sale.Cancellation is not null)
            throw new OperationConflictException("La venta ya está anulada.");

        sale.Cancel(request.Reason);
        foreach (var line in sale.Items.GroupBy(item => item.ProductId))
        {
            var product = await products.GetByIdAsync(line.Key, cancellationToken)
                ?? throw new OperationConflictException("Falta un producto de la venta.");
            var units = line.Sum(item => item.Quantity);
            if (product.Stock + units > int.MaxValue)
                throw new OperationConflictException("El stock resultante excede el máximo permitido.");
            product.ChangeStock(product.Stock + units);
            await products.AddStockMovementAsync(new StockMovement(product.Id, units,
                StockMovementType.Return, $"Anulación de {sale.Number}"), cancellationToken);
        }

        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }

    public async Task<SaleDto> RegisterAsync(RegisterSaleRequest request, CancellationToken cancellationToken = default, string station = "P0001",
        string? cashier = null, string? requestHash = null)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("Agrega al menos un producto a la venta.");
        if (request.Items.Any(item => item.Quantity <= 0))
            throw new ArgumentException("La cantidad debe ser mayor que cero.");

        var saleItems = new List<SaleItem>();
        var stockMovements = new List<StockMovement>();
        foreach (var group in request.Items.GroupBy(item => item.ProductId))
        {
            var quantity = group.Sum(item => item.Quantity);
            var product = await products.GetByIdAsync(group.Key, cancellationToken);
            if (product is null || !product.IsActive)
                throw new OperationConflictException($"El producto con código interno {group.Key} no está disponible.");
            if (product.Stock < quantity)
                throw new OperationConflictException($"Stock insuficiente para {product.Name}. Disponible: {product.Stock}.");

            product.ValidateQuantity(quantity);
            if (group.Any(row => row.Price is { } price && product.EffectivePrice != price))
                throw new OperationConflictException($"Cambió el precio de {product.Name}. Revisa el carrito.");
            var units = quantity;
            product.ChangeStock(product.Stock - units);
            saleItems.Add(new SaleItem(product.Id, product.Name, product.Code, units, product.EffectivePrice, product.PurchaseCost, product.ByWeight));
            stockMovements.Add(new StockMovement(product.Id, -units, StockMovementType.Sale, "Venta"));
        }

        var number = $"V-{station}-{request.RequestId ?? Guid.NewGuid():N}".ToUpperInvariant();
        var sale = new Sale(number, saleItems, request.PaymentMethod, request.AmountReceived,
            request.Discount, request.Card, request.Wallet, request.Customer, cashier, request.WalletKind);
        if (requestHash is not null) sale.IdentifyRequest(requestHash);
        if (request.ExpectedTotal is { } total && total != sale.Total)
            throw new OperationConflictException("Cambió el total de la venta. Comprueba precios y promociones.");
        foreach (var movement in stockMovements)
            await products.AddStockMovementAsync(movement, cancellationToken);
        await sales.AddAsync(sale, cancellationToken);
        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }
}
