using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Products;
using MiniMarket.Domain.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Products;

public sealed class SqliteProductRepository(MiniMarketDbContext dbContext) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Products.AsNoTracking().Include(x => x.Presentations).Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(cancellationToken);

    public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Products.Include(x => x.Presentations).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Product?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        dbContext.Products.FirstOrDefaultAsync(x => EF.Functions.Collate(x.Code!, "NOCASE") == code ||
            x.Presentations.Any(p => EF.Functions.Collate(p.Code!, "NOCASE") == code), cancellationToken);

    public async Task AddAsync(Product product, CancellationToken cancellationToken = default) =>
        await dbContext.Products.AddAsync(product, cancellationToken);

    public async Task AddStockMovementAsync(StockMovement movement, CancellationToken cancellationToken = default) =>
        await dbContext.StockMovements.AddAsync(movement, cancellationToken);

    public async Task<IReadOnlyList<StockMovement>> GetStockMovementsAsync(int? productId = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.StockMovements.AsNoTracking().Include(x => x.Product).AsQueryable();
        if (productId.HasValue) query = query.Where(x => x.ProductId == productId.Value);
        return await query.OrderByDescending(x => x.CreatedAtUtc).Take(500).ToListAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => dbContext.SaveChangesAsync(cancellationToken);
}
