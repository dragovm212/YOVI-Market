using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Application.Sales;
using MiniMarket.Infrastructure.Persistence;
using System.Security.Cryptography;
using System.Text.Json;
using static MiniMarket.API.StoreAccess;

namespace MiniMarket.API;

internal static class StoreOperations
{
    internal sealed record Delivery(int ProductId, int SupplierId, decimal Quantity, decimal Cost, DateOnly? ExpiresOn);
    internal sealed record SupplierInput(string Name, string? Phone);
    internal sealed record AmountInput(decimal? Amount);

    public static SaleDto VisibleSale(HttpContext ctx, SaleDto sale) => IsCashier(ctx)
        ? sale with { Items = sale.Items.Select(i => i with { UnitCost = 0 }).ToArray() }
        : sale;

    public static async Task<IResult> Checkout(RegisterSaleRequest request, SaleService service, HttpContext ctx,
        MiniMarketDbContext db, CancellationToken ct)
    {
        var station = Station(ctx);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        string? hash = null;
        if (request.RequestId is { } key)
        {
            var number = $"V-{station}-{key:N}".ToUpperInvariant();
            hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
            var saved = await db.Sales.Include(s => s.Items).Include(s => s.Cancellation)
                .SingleOrDefaultAsync(s => s.Number == number, ct);
            if (saved is not null)
            {
                if (hash != saved.RequestHash || saved.Cancellation is not null)
                    throw new OperationConflictException("La operación ya se registró o fue anulada. Revisa Historial.");
                return Results.Ok(VisibleSale(ctx, SaleDto.From(saved)));
            }
        }
        var sale = await service.RegisterAsync(request, ct, station, Cashier(ctx), hash);
        await transaction.CommitAsync(ct);
        return Results.Created($"/api/sales/{sale.Id}", VisibleSale(ctx, sale));
    }

    public static void MapStoreOperations(this WebApplication app)
    {
        app.MapGet("/api/suppliers", (MiniMarketDbContext db) => db.Suppliers.OrderBy(s => s.Name).ToListAsync());
        app.MapPost("/api/suppliers", async (SupplierInput input, MiniMarketDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 100 || input.Phone?.Length > 30)
                throw new ArgumentException("Revisa el nombre y el teléfono.");
            var name = input.Name.Trim();
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (await db.Suppliers.AnyAsync(s => s.Name == name)) throw new ArgumentException("Este proveedor ya existe.");
            var supplier = new Supplier(0, name, input.Phone?.Trim());
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return supplier;
        });
        app.MapGet("/api/purchases", (MiniMarketDbContext db) =>
            (from order in db.Purchases
             join product in db.Products on order.ProductId equals product.Id
             join supplier in db.Suppliers on order.SupplierId equals supplier.Id
             orderby order.Id descending
             select new { order.Id, order.ReceivedUtc, order.ExpiresOn, order.Quantity, order.Cost, product.Name, product.ByWeight, supplier = supplier.Name })
            .Take(200).ToListAsync());
        app.MapPost("/api/purchases", Receive);
        app.MapGet("/api/prices", (MiniMarketDbContext db) =>
            (from price in db.PriceChanges
             join product in db.Products on price.ProductId equals product.Id
             orderby price.Id descending
             select new { price.ChangedUtc, product.Name, price.OldPrice, price.NewPrice })
            .Take(200).ToListAsync());
        app.MapGet("/api/debts", async (MiniMarketDbContext db) =>
        {
            var rows = await db.Sales.Where(s => s.Customer != null && s.Cancellation == null)
                .OrderByDescending(s => s.Id).Select(s => new { s.Id, s.Customer, s.Total, s.CreatedAtUtc, s.Number,
                    receipts = db.Collections.Where(c => c.SaleId == s.Id).OrderBy(c => c.Id).ToList() }).ToListAsync();
            return rows.Select(s => new { s.Id, s.Customer, s.Total, s.CreatedAtUtc, s.Number, s.receipts,
                balance = s.Total - s.receipts.Sum(c => c.Amount) });
        });
        app.MapPost("/api/debts/{id:int}/collect", Collect);
        app.MapGet("/api/shifts", ShiftSummary);
        app.MapPost("/api/shifts/open", (AmountInput input, MiniMarketDbContext db, HttpContext ctx) =>
            ChangeShift(input, db, ctx, false));
        app.MapPost("/api/shifts/close", (AmountInput input, MiniMarketDbContext db, HttpContext ctx) =>
            ChangeShift(input, db, ctx, true));
    }

    private static decimal Money(decimal? value)
    {
        if (value is not { } amount || amount < 0 || amount > 999999999m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Escribe un monto positivo o cero, con hasta dos decimales.");
        return amount;
    }

    private static async Task<IResult> Receive(Delivery input, MiniMarketDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var supplier = await db.Suppliers.FindAsync(input.SupplierId);
        var product = await db.Products.FindAsync(input.ProductId);
        if (product is not { IsActive: true } || supplier is null || input.Quantity is <= 0 or > int.MaxValue)
            throw new ArgumentException("Verifica el producto, el proveedor y la cantidad.");
        var cost = Money(input.Cost);
        product.ChangeStock(product.Stock + input.Quantity);
        product.Update(product.Name, product.Code, product.SalePrice, cost, product.MinimumStock);
        if (input.ExpiresOn is { } date && (product.ExpiresOn is null || date < product.ExpiresOn || product.Stock == input.Quantity))
            product.SetExpiry(date);
        db.Purchases.Add(new(0, supplier.Id, product.Id, input.Quantity, cost, DateTime.UtcNow, input.ExpiresOn));
        db.StockMovements.Add(new(product.Id, input.Quantity, Domain.Inventory.StockMovementType.Adjustment, $"Compra a {supplier.Name}"));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(new { product.Stock });
    }

    private static async Task<IResult> Collect(int id, AmountInput input, MiniMarketDbContext db, HttpContext ctx)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var sale = await db.Sales.SingleOrDefaultAsync(s => s.Id == id && s.Customer != null && s.Cancellation == null)
            ?? throw new ArgumentException("Venta fiada no disponible.");
        var paid = await db.Collections.Where(c => c.SaleId == id).Select(c => c.Amount).ToListAsync();
        var amount = Money(input.Amount);
        var balance = sale.Total - paid.Sum();
        if (amount <= 0 || amount > balance) throw new ArgumentException("El abono debe ser positivo y no superar el saldo.");
        db.Collections.Add(new(0, id, amount, Station(ctx), DateTime.UtcNow));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(new { balance = balance - amount });
    }

    private static async Task<decimal> Expected(MiniMarketDbContext db, RegisterShift shift)
    {
        var prefix = $"V-{shift.Station}-";
        var sales = await db.Sales.Where(s => s.Number.StartsWith(prefix) && s.CreatedAtUtc >= shift.OpenedUtc &&
            s.Cancellation == null).Select(s => s.Cash).ToListAsync();
        var payments = await db.Collections.Where(c => c.Station == shift.Station && c.PaidUtc >= shift.OpenedUtc)
            .Select(c => c.Amount).ToListAsync();
        return shift.Opening + sales.Sum() + payments.Sum();
    }

    private static async Task<IResult> ShiftSummary(MiniMarketDbContext db, HttpContext ctx)
    {
        var station = Station(ctx);
        var shift = await db.Shifts.SingleOrDefaultAsync(s => s.Station == station && s.ClosedUtc == null);
        var cashier = IsCashier(ctx);
        var history = await db.Shifts.Where(s => s.ClosedUtc != null && (!cashier || s.Station == station))
            .OrderByDescending(s => s.Id).Take(50).ToListAsync();
        var start = shift?.OpenedUtc ?? DateTime.MaxValue;
        var prefix = $"V-{station}-";
        var amounts = await db.Sales.Where(s => s.CreatedAtUtc >= start && s.Number.StartsWith(prefix) && s.Cancellation == null)
            .Select(s => new { s.Wallet, s.WalletKind, s.Card, s.Customer, s.Total }).ToListAsync();
        var methods = new {
            yape = amounts.Where(s => s.WalletKind == "Yape").Sum(s => s.Wallet),
            plin = amounts.Where(s => s.WalletKind == "Plin").Sum(s => s.Wallet),
            legacy = amounts.Where(s => s.WalletKind == null).Sum(s => s.Wallet),
            card = amounts.Sum(s => s.Card), credit = amounts.Where(s => s.Customer != null).Sum(s => s.Total)
        };
        return Results.Ok(new { station, shift, methods, expected = shift == null ? 0 : await Expected(db, shift), history });
    }

    private static async Task<IResult> ChangeShift(AmountInput input, MiniMarketDbContext db, HttpContext ctx, bool closing)
    {
        var amount = Money(input.Amount);
        var station = Station(ctx);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var shift = await db.Shifts.SingleOrDefaultAsync(s => s.Station == station && s.ClosedUtc == null);
        if (closing)
        {
            if (shift == null) throw new OperationConflictException("Esta caja no tiene un turno abierto.");
            shift.Expected = await Expected(db, shift);
            shift.Counted = amount;
            shift.ClosedUtc = DateTime.UtcNow;
        }
        else
        {
            if (shift != null) throw new OperationConflictException("Ya hay un turno abierto en esta caja.");
            shift = new() { Opening = amount, Station = station, Cashier = Cashier(ctx), OpenedUtc = DateTime.UtcNow };
            db.Shifts.Add(shift);
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(shift);
    }
}
