using MiniMarket.Domain.Products;

namespace MiniMarket.Application.Products;

public sealed record ProductDto(
    int Id,
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    int Stock,
    int MinimumStock,
    bool IsActive)
{
    public static ProductDto From(Product product) => new(
        product.Id,
        product.Name,
        product.Code,
        product.SalePrice,
        product.PurchaseCost,
        product.Stock,
        product.MinimumStock,
        product.IsActive);
}

public sealed record CreateProductRequest(
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    int Stock,
    int MinimumStock);

public sealed record UpdateProductRequest(
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    int Stock,
    int MinimumStock);
