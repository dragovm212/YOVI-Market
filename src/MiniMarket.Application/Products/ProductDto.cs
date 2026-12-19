using MiniMarket.Domain.Products;

namespace MiniMarket.Application.Products;

public sealed record ProductDto(
    int Id,
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    decimal Stock,
    decimal MinimumStock,
    bool IsActive, bool ByWeight, DateOnly? ExpiresOn, decimal PromoPercent, DateOnly? PromoEnd, decimal EffectivePrice, string? Category = null)
{
    public static ProductDto From(Product product) => new(
        product.Id,
        product.Name,
        product.Code,
        product.SalePrice,
        product.PurchaseCost,
        product.Stock,
        product.MinimumStock,
        product.IsActive, product.ByWeight, product.ExpiresOn, product.PromoPercent, product.PromoEnd, product.EffectivePrice, product.Category);
}

public sealed record CreateProductRequest(
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    decimal Stock,
    decimal MinimumStock, bool? ByWeight = null, DateOnly? ExpiresOn = null, decimal? PreviousStock = null,
    decimal? PromoPercent = null, DateOnly? PromoEnd = null, string? Category = null);

public sealed record UpdateProductRequest(
    string Name,
    string? Code,
    decimal SalePrice,
    decimal PurchaseCost,
    decimal Stock,
    decimal MinimumStock, bool? ByWeight = null, DateOnly? ExpiresOn = null, decimal? PreviousStock = null,
    decimal? PromoPercent = null, DateOnly? PromoEnd = null, string? Category = null);
