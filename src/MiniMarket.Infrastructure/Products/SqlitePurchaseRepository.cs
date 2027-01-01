using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Inventory;
using MiniMarket.Domain.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Products;

public sealed class SqlitePurchaseRepository(MiniMarketDbContext db) : IPurchaseRepository
{
    public async Task<(string Fingerprint, long TotalCents)?> PreviousAsync(Guid requestId, CancellationToken ct)
    {
        var header = await db.PurchaseReceipts.FindAsync([requestId], ct);
        return header == null ? null : (header.Fingerprint, header.TotalCents);
    }

    public Task<bool> ExistsAsync(int supplierId, string document, CancellationToken ct) =>
        db.PurchaseReceipts.AnyAsync(p => p.SupplierId == supplierId && p.Document == document, ct);
    public Task<string?> SupplierNameAsync(int id, CancellationToken ct) =>
        db.Suppliers.Where(s => s.Id == id).Select(s => s.Name).SingleOrDefaultAsync(ct);
    public Task<Dictionary<int,Product>> LoadAsync(int[] ids, CancellationToken ct) =>
        db.Products.Where(p => p.IsActive && ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
    public void AddMovement(StockMovement movement) => db.StockMovements.Add(movement);

    public async Task SaveAsync(Guid id, int supplierId, string? document, string user, string fingerprint,
        long totalCents, List<ReceiptLine> lines, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        db.PurchaseReceipts.Add(new(id, supplierId, document, user, now, fingerprint, totalCents));
        foreach (var line in lines)
            db.Purchases.Add(new(0, supplierId, line.ProductId, line.Quantity, line.Cost, now, line.ExpiresOn,
                id, line.LotCode, line.LineCents));
        await db.SaveChangesAsync(ct);
    }
}
