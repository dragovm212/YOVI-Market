using MiniMarket.Domain.Sales;
using System.Security.Cryptography;
using System.Text.Json;

namespace MiniMarket.Application.Sales;

public sealed record HeldReference(Guid Id, Guid Revision);
public sealed record HoldRequest(Guid RequestId, IReadOnlyList<SaleLineRequest> Items,
    decimal Discount = 0, decimal? ExpectedTotal = null, HeldReference? Previous = null);
public sealed record HeldCart(Guid Id, Guid Revision, DateTime SavedUtc,
    long TotalCents, long DiscountCents, IReadOnlyList<HeldLine> Lines)
{
    public static HeldCart From(HeldSale hold) => new(hold.Id, hold.Revision, hold.SavedUtc,
        hold.TotalCents, hold.DiscountCents, hold.Lines);
}

public interface IHeldSaleRepository
{
    Task<IReadOnlyList<HeldSale>> ListAsync(string station, string cashier, CancellationToken ct);
    Task<HeldSale?> FindAsync(Guid id, string station, string cashier, CancellationToken ct);
    void Add(HeldSale hold);
}

public sealed class HeldSaleService(IHeldSaleRepository holds, SaleService sales)
{
    private const string Stale = "La venta en espera cambió o ya se cerró. Revisa la lista y el historial antes de cobrar.";

    public async Task<IReadOnlyList<HeldCart>> ListAsync(string station, string cashier, CancellationToken ct) =>
        (await holds.ListAsync(station, cashier, ct)).Select(HeldCart.From).ToArray();

    public async Task<HeldCart> SaveAsync(HoldRequest request, string station, string cashier, CancellationToken ct)
    {
        if (request.RequestId == Guid.Empty) throw new ArgumentException("Falta identificar la operación.");
        var id = request.Previous?.Id ?? request.RequestId;
        var current = await holds.FindAsync(id, station, cashier, ct);
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        if (current is { Closed: false } && current.Revision == request.RequestId && current.RequestHash == hash)
            return HeldCart.From(current);
        if (current?.Closed == true || current?.Revision != request.Previous?.Revision ||
            current?.Revision == request.RequestId || current != null && request.RequestId == id)
            throw new OperationConflictException(Stale);
        var hold = current ?? new HeldSale(id, station, cashier);
        var (items, _, display) = await sales.QuoteAsync(request.Items, ct);
        hold.Save(request.RequestId, hash, items, request.Discount, display);
        if (request.ExpectedTotal is { } total && total != hold.TotalCents / 100m)
            throw new OperationConflictException("El importe cambió. Revisa los precios antes de guardar.");
        if (current is null) holds.Add(hold);
        return HeldCart.From(hold);
    }

    // Persisted by the caller's transaction, together with the completed sale or an explicit discard.
    public async Task CloseAsync(HeldReference reference, string station, string cashier, CancellationToken ct)
    {
        var hold = await holds.FindAsync(reference.Id, station, cashier, ct);
        if (hold is null || hold.Closed || hold.Revision != reference.Revision)
            throw new OperationConflictException(Stale);
        hold.Close();
    }
}
