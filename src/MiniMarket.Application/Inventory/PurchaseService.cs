using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Products;
using static MiniMarket.Domain.Sales.StoreMoney;
using System.Security.Cryptography;
using System.Text.Json;

namespace MiniMarket.Application.Inventory;

public sealed record PurchaseLine(int ProductId, decimal Quantity, decimal? Cost, DateOnly? ExpiresOn = null, string? Lot = null);
public sealed record PurchaseRequest(Guid RequestId, int SupplierId, string? Document, PurchaseLine[] Lines, bool Confirmed);
public sealed record PurchaseResult(Guid Id, long TotalCents, bool Repeated);
public sealed record ReceiptLine(int ProductId, decimal Quantity, decimal Cost, DateOnly? ExpiresOn, string? LotCode, long LineCents);

public interface IPurchaseRepository
{
    Task<(string Fingerprint, long TotalCents)?> PreviousAsync(Guid requestId, CancellationToken ct);
    Task<bool> ExistsAsync(int supplierId, string document, CancellationToken ct);
    Task<string?> SupplierNameAsync(int id, CancellationToken ct);
    Task<Dictionary<int,Product>> LoadAsync(int[] ids, CancellationToken ct);
    void AddMovement(StockMovement movement);
    Task SaveAsync(Guid id, int supplierId, string? document, string user, string fingerprint,
        long totalCents, List<ReceiptLine> lines, CancellationToken ct);
}

public sealed class PurchaseService(IPurchaseRepository repository)
{
    // The caller opens a write transaction before looking up the receipt or reading stock.
    public async Task<PurchaseResult> ReceiveAsync(PurchaseRequest request, string user, CancellationToken ct)
    {
        if (!request.Confirmed || request.RequestId == Guid.Empty || request.Lines is not { Length: > 0 and <= 100 }
            || request.Lines.Any(l => l == null || l.ProductId <= 0))
            throw new ArgumentException("Revisa y confirma una compra de 1 a 100 líneas.");
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        if (await repository.PreviousAsync(request.RequestId, ct) is { } prior)
        {
            if (prior.Fingerprint != hash)
                throw new OperationConflictException("Esta operación ya se registró con otros datos. Revisa las compras.");
            return new(request.RequestId, prior.TotalCents, true);
        }
        var supplier = await repository.SupplierNameAsync(request.SupplierId, ct)
            ?? throw new ArgumentException("Selecciona un proveedor registrado.");
        var document = string.IsNullOrWhiteSpace(request.Document) ? null : request.Document.Trim().ToUpperInvariant();
        if (document?.Length > 60) throw new ArgumentException("El número de documento admite hasta 60 caracteres.");
        if (document != null && await repository.ExistsAsync(request.SupplierId, document, ct))
            throw new OperationConflictException("Este documento ya fue registrado para el proveedor. Revisa el historial.");
        var products = await repository.LoadAsync(request.Lines.Select(l => l.ProductId).Distinct().ToArray(), ct);
        var lines = new List<ReceiptLine>();
        long total = 0;
        foreach (var row in request.Lines)
        {
            if (!products.TryGetValue(row.ProductId, out var product))
                throw new OperationConflictException("Hay un producto inactivo o eliminado. Revisa la compra.");
            var cost = row.Cost ?? throw new ArgumentException("Completa el costo de " + product.Name + ".");
            var lot = product.Receive(row.Quantity, cost, row.Lot, row.ExpiresOn);
            if (row.Quantity * cost > 999999999m) throw new ArgumentException("Revisa el importe de " + product.Name + ".");
            var cents = Cents(row.Quantity * cost);
            total = checked(total + cents);
            lines.Add(new(product.Id, row.Quantity, cost, lot.ExpiresOn, lot.Code, cents));
            repository.AddMovement(StockMovement.Record(product, row.Quantity, StockMovementType.Purchase,
                "Compra a " + supplier, document ?? "C-" + request.RequestId.ToString("N")[..10].ToUpperInvariant(), lot.Code));
        }
        await repository.SaveAsync(request.RequestId, request.SupplierId, document, user, hash, total, lines, ct);
        return new(request.RequestId, total, false);
    }
}
