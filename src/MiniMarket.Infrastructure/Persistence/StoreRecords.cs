namespace MiniMarket.Infrastructure.Persistence;

public sealed record Supplier(int Id, string Name, string? Phone);
public sealed record Purchase(int Id, int SupplierId, int ProductId, decimal Quantity, decimal Cost, DateTime ReceivedUtc, DateOnly? ExpiresOn);
public sealed record PriceChange(int Id, int ProductId, decimal OldPrice, decimal NewPrice, DateTime ChangedUtc);
public sealed record CollectionPayment(int Id, int SaleId, decimal Amount, string Station, DateTime PaidUtc);
public sealed record OperatorAccount(int Id, string Name, string PasswordHash, bool Admin);

public sealed class RegisterShift
{
    public int Id { get; set; }
    public required string Station { get; init; }
    public required string Cashier { get; init; }
    public decimal Opening { get; init; }
    public DateTime OpenedUtc { get; init; }
    public DateTime? ClosedUtc { get; set; }
    public decimal? Counted { get; set; }
    public decimal? Expected { get; set; }
}
