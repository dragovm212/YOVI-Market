using MiniMarket.Domain.Products;
using MiniMarket.Domain.Inventory;

namespace MiniMarket.Application.Products;

public sealed class ProductService(IProductRepository repository)
{
    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAllAsync(cancellationToken)).Select(ProductDto.From).ToList();

    public async Task<ProductDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken);
        return product is null ? null : ProductDto.From(product);
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureCodeIsAvailableAsync(request.Code, null, cancellationToken);
        var product = new Product(request.Name, request.Code, request.SalePrice, request.PurchaseCost, request.Stock, request.MinimumStock);
        await repository.AddAsync(product, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        if (product.Stock > 0)
        {
            await repository.AddStockMovementAsync(new StockMovement(product.Id, product.Stock, StockMovementType.InitialStock, "Stock inicial"), cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }
        return ProductDto.From(product);
    }

    public async Task<ProductDto?> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken);
        if (product is null) return null;

        await EnsureCodeIsAvailableAsync(request.Code, id, cancellationToken);
        var stockChange = request.Stock - product.Stock;
        product.Update(request.Name, request.Code, request.SalePrice, request.PurchaseCost, request.MinimumStock);
        product.ChangeStock(request.Stock);
        if (stockChange != 0)
        {
            await repository.AddStockMovementAsync(new StockMovement(id, stockChange, StockMovementType.Adjustment, "Ajuste realizado al editar el producto"), cancellationToken);
        }
        await repository.SaveChangesAsync(cancellationToken);
        return ProductDto.From(product);
    }

    public async Task<bool> DeactivateAsync(int id, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken);
        if (product is null) return false;

        product.Deactivate();
        await repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureCodeIsAvailableAsync(string? code, int? currentProductId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code)) return;

        var existing = await repository.GetByCodeAsync(code.Trim(), cancellationToken);
        if (existing is not null && existing.Id != currentProductId)
            throw new OperationConflictException("Ese código ya está registrado en otro producto.");
    }
}
