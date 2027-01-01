using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Application.Sales;
using MiniMarket.Application.Inventory;
using MiniMarket.Infrastructure.Persistence;
using System.Security.Cryptography;
using System.Text.Json;
using static MiniMarket.API.StoreAccess;

namespace MiniMarket.API;

internal static class StoreOperations
{
    internal sealed record Delivery(int ProductId, int SupplierId, decimal Quantity, decimal Cost, DateOnly? ExpiresOn);
    internal sealed record SupplierInput(string Name, string? Phone);
    internal sealed record AmountInput(decimal? Amount, int? ShiftId = null);

    public static SaleDto VisibleSale(HttpContext ctx, SaleDto sale) => IsCashier(ctx)
        ? sale with { Items = sale.Items.Select(i => i with { UnitCost = 0 }).ToArray() }
        : sale;

    public static async Task<IResult> Checkout(RegisterSaleRequest request, SaleService service, HeldSaleService holds, HttpContext ctx,
        MiniMarketDbContext db, CancellationToken ct)
    {
        var station = Station(ctx);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        string? hash = null;
        if (request.RequestId is { } key)
        {
            var number = SaleService.SaleNumber(station, key);
            hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
            var saved = await db.Sales.Include(s => s.Items).Include(s => s.Cancellation)
                .SingleOrDefaultAsync(s => s.Number == number, ct);
            if (saved is not null)
            {
                if (saved.Cashier != Cashier(ctx) || hash != saved.RequestHash || saved.Cancellation is not null || await db.SaleRefunds.AnyAsync(r => r.SaleId == saved.Id, ct))
                    throw new OperationConflictException("La operación ya se registró o fue anulada. Revisa Historial.");
                return Results.Ok(VisibleSale(ctx, SaleDto.From(saved)));
            }
        }
        // Check the receipt first: a retry after a lost response refers to an already closed hold.
        if (request.RequireOpenShift && !await db.Shifts.AnyAsync(s => s.Station == station && s.ClosedUtc == null, ct))
            throw new OperationConflictException("Abre el turno en Caja antes de cobrar. El carrito sigue guardado.");
        if (request.Held is { } reference)
            await holds.CloseAsync(reference, station, Cashier(ctx), ct);
        var sale = await service.RegisterAsync(request, ct, station, Cashier(ctx), hash);
        await transaction.CommitAsync(ct);
        return Results.Created($"/api/sales/{sale.Id}", VisibleSale(ctx, sale));
    }

    public static void MapStoreOperations(this WebApplication app)
    {
        app.MapGet("/api/holds", (HeldSaleService holds, HttpContext ctx, CancellationToken ct) =>
            holds.ListAsync(Station(ctx), Cashier(ctx), ct));
        app.MapPost("/api/holds", async (HoldRequest request, HeldSaleService holds, HttpContext ctx,
            MiniMarketDbContext db, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await holds.SaveAsync(request, Station(ctx), Cashier(ctx), ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(result);
        });
        app.MapPost("/api/holds/discard", async (HeldReference reference, HeldSaleService holds, HttpContext ctx,
            MiniMarketDbContext db, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await holds.CloseAsync(reference, Station(ctx), Cashier(ctx), ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new { discarded = true });
        });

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
        app.MapGet("/api/purchases", async (MiniMarketDbContext db, CancellationToken ct, int page = 1,
            int? supplierId = null, string? document = null, bool paged = false) =>
        {
            if (page is < 1 or > 1000000 || document?.Length > 60)
                throw new ArgumentException("Revisa los filtros de compras.");
            var query = from order in db.Purchases
                join product in db.Products on order.ProductId equals product.Id
                join supplier in db.Suppliers on order.SupplierId equals supplier.Id
                join header in db.PurchaseReceipts on order.ReceiptId equals header.Id into receipts
                from receipt in receipts.DefaultIfEmpty()
                where (supplierId == null || supplier.Id == supplierId)
                select new { order.Id, order.ProductId, order.ReceivedUtc, order.ExpiresOn, order.Quantity,
                    order.Cost, order.LineCents, order.LotCode, order.ReceiptId, product.Name, product.ByWeight,
                    supplier = supplier.Name, receipt.Document, receipt.RecordedBy, totalCents = (long?)receipt.TotalCents };
            if (!string.IsNullOrWhiteSpace(document))
                query = query.Where(p => p.Document != null && p.Document.Contains(document.Trim().ToUpper()));
            var size = paged ? 30 : 200;
            var data = await query.OrderByDescending(x => x.Id).Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
            return paged ? Results.Ok(new { rows = data.Take(size), page, more = data.Count > size }) :
                Results.Ok(data.Take(size));
        });
        app.MapPost("/api/purchases", Receive);
        app.MapPost("/api/purchases/receive", async (PurchaseRequest input, PurchaseService purchases,
            MiniMarketDbContext db, HttpContext ctx, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await purchases.ReceiveAsync(input, Cashier(ctx), ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(result);
        });
        app.MapGet("/api/prices", (MiniMarketDbContext db) =>
            (from price in db.PriceChanges
             join product in db.Products on price.ProductId equals product.Id
             orderby price.Id descending
             select new { price.ChangedUtc, Name = price.PresentationName == null ? product.Name :
                 product.Name + " · " + price.PresentationName, price.OldPrice, price.NewPrice })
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
    }

    private static decimal Money(decimal? value)
    {
        if (value is not { } amount || amount < 0 || amount > 999999999m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Escribe un monto positivo o cero, con hasta dos decimales.");
        return amount;
    }

    private static async Task<IResult> Receive(Delivery input, MiniMarketDbContext db, PurchaseService purchases,
        HttpContext ctx, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await purchases.ReceiveAsync(new PurchaseRequest(Guid.NewGuid(), input.SupplierId, null,
            [new(input.ProductId, input.Quantity, input.Cost, input.ExpiresOn)], true), Cashier(ctx), ct);
        var product = await db.Products.FindAsync([input.ProductId], ct);
        await transaction.CommitAsync(ct);
        return Results.Ok(new { product!.Stock });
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
        var station = await Registers.PaymentStation(ctx, db, input.ShiftId, ctx.RequestAborted);
        db.Collections.Add(new(0, id, amount, station, DateTime.UtcNow));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(new { balance = balance - amount });
    }

}
