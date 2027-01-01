using MiniMarket.Application.Products;
using MiniMarket.Domain.Inventory;

namespace MiniMarket.Application.Inventory;

public sealed record StockMovementDto(
    int Id,
    int ProductId,
    string ProductName,
    decimal QuantityChange,
    string Type,
    string Reason,
    DateTime CreatedAtUtc);

public sealed record AdjustStockRequest(decimal QuantityChange, string Reason, bool Waste = false, Guid? LotId = null, decimal? ExpectedLotQuantity = null);

public sealed class InventoryService(IProductRepository repository)
{
    public async Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(int? productId = null, CancellationToken cancellationToken = default)
    {
        var movements = await repository.GetStockMovementsAsync(productId, cancellationToken);
        return movements.Select(movement => new StockMovementDto(
            movement.Id,
            movement.ProductId,
            movement.Product?.Name ?? "Producto",
            movement.QuantityChange,
            movement.Type.ToString(),
            movement.Reason,
            movement.CreatedAtUtc)).ToList();
    }

    public async Task<StockMovementDto?> AdjustAsync(int productId, AdjustStockRequest request, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(productId, cancellationToken);
        if (product is null || !product.IsActive) return null;

        if (request.Waste && request.ExpectedLotQuantity.HasValue &&
            product.ActiveLots().SingleOrDefault(l => l.Id == request.LotId)?.Quantity != request.ExpectedLotQuantity)
            throw new OperationConflictException("El saldo del lote cambió. Consulta el kardex antes de registrar la merma.");

        StockMovement movement;
        if (request.Waste) movement = StockMovement.Waste(product, request.QuantityChange, request.Reason, request.LotId);
        else
        {
            product.ChangeStock(product.Stock + request.QuantityChange);
            movement = StockMovement.Record(product, request.QuantityChange, StockMovementType.Adjustment, request.Reason);
        }
        await repository.AddStockMovementAsync(movement, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return new StockMovementDto(movement.Id, productId, product.Name, movement.QuantityChange, movement.Type.ToString(), movement.Reason, movement.CreatedAtUtc);
    }
}
