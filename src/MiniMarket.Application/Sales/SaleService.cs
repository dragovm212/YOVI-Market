using MiniMarket.Application.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;

namespace MiniMarket.Application.Sales;

public sealed record SaleLineRequest(int ProductId, int Quantity);
public sealed record RegisterSaleRequest(IReadOnlyList<SaleLineRequest> Items, PaymentMethod PaymentMethod, decimal AmountReceived);
public sealed record SaleItemDto(int ProductId, string ProductName, string? ProductCode, int Quantity, decimal UnitPrice, decimal UnitCost, decimal LineTotal);
public sealed record CancelSaleRequest(string Reason);
public sealed record SaleDto(int Id, string Number, DateTime CreatedAtUtc, decimal Subtotal, decimal Total, PaymentMethod PaymentMethod, decimal AmountReceived, decimal Change, IReadOnlyList<SaleItemDto> Items, DateTime? CancelledAtUtc, string? CancellationReason)
{
    public static SaleDto From(Sale sale) => new(
        sale.Id,
        sale.Number,
        sale.CreatedAtUtc,
        sale.Subtotal,
        sale.Total,
        sale.PaymentMethod,
        sale.AmountReceived,
        sale.Change,
        sale.Items.Select(item => new SaleItemDto(item.ProductId, item.ProductName, item.ProductCode, item.Quantity, item.UnitPrice, item.UnitCost, item.LineTotal)).ToList(),
        sale.Cancellation?.CreatedAtUtc,
        sale.Cancellation?.Reason);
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
            var units = line.Sum(item => (long)item.Quantity);
            if (product.Stock + units > int.MaxValue)
                throw new OperationConflictException("El stock resultante excede el máximo permitido.");
            product.ChangeStock(product.Stock + (int)units);
            await products.AddStockMovementAsync(new StockMovement(product.Id, (int)units,
                StockMovementType.Return, $"Anulación de {sale.Number}"), cancellationToken);
        }

        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }

    public async Task<SaleDto> RegisterAsync(RegisterSaleRequest request, CancellationToken cancellationToken = default, string station = "P0001")
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("Agrega al menos un producto a la venta.");
        if (request.Items.Any(item => item.Quantity <= 0))
            throw new ArgumentException("La cantidad debe ser mayor que cero.");

        var saleItems = new List<SaleItem>();
        var stockMovements = new List<StockMovement>();
        foreach (var group in request.Items.GroupBy(item => item.ProductId))
        {
            var quantity = group.Sum(item => (long)item.Quantity);
            var product = await products.GetByIdAsync(group.Key, cancellationToken);
            if (product is null || !product.IsActive)
                throw new OperationConflictException($"El producto con código interno {group.Key} no está disponible.");
            if (product.Stock < quantity)
                throw new OperationConflictException($"Stock insuficiente para {product.Name}. Disponible: {product.Stock}.");

            var units = (int)quantity;
            product.ChangeStock(product.Stock - units);
            saleItems.Add(new SaleItem(product.Id, product.Name, product.Code, units, product.SalePrice, product.PurchaseCost));
            stockMovements.Add(new StockMovement(product.Id, -units, StockMovementType.Sale, "Venta"));
        }

        var number = $"V-{station}-{Guid.NewGuid():N}".ToUpperInvariant();
        var sale = new Sale(number, saleItems, request.PaymentMethod, request.AmountReceived);
        foreach (var movement in stockMovements)
            await products.AddStockMovementAsync(movement, cancellationToken);
        await sales.AddAsync(sale, cancellationToken);
        await sales.SaveChangesAsync(cancellationToken);
        return SaleDto.From(sale);
    }
}
