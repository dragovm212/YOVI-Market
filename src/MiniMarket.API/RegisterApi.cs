using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Sales;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

internal static class RegisterApi
{
    internal const int Version = 1;
    internal const string Sales = "/api/v1/sales";
    private const string Register = "/api/v1/register";
    private const string Requests = Sales + "/requests/";

    internal static bool IsReadRoute(string? path) => path == Register ||
        path is not null && path.StartsWith(Requests, StringComparison.Ordinal) &&
        path.Length == Requests.Length + 36 && Guid.TryParseExact(path.AsSpan(Requests.Length), "D", out _);

    internal static void MapRegisterApi(this WebApplication app)
    {
        app.MapGet(Register, (HttpContext context) => Results.Ok(new
        {
            version = Version,
            station = StoreAccess.Station(context),
            role = StoreAccess.IsCashier(context) ? "cashier" : StoreAccess.IsOwner(context) ? "owner" : "admin",
            serverUtc = DateTimeOffset.UtcNow,
            catalog = "/api/products?includeCombos=true",
            shifts = "/api/shifts",
            checkout = Sales,
            status = Requests + "{requestId}"
        }));

        // The versioned contract always requires an open shift and an idempotency key.
        app.MapPost(Sales, async (RegisterSaleRequest request, SaleService service, HeldSaleService holds,
            HttpContext ctx, MiniMarketDbContext db, CancellationToken ct) =>
        {
            if (request.RequestId is not { } id || id == Guid.Empty || request.ExpectedTotal is null)
                return Results.BadRequest(new { message = "Falta el identificador del cobro o el total esperado." });
            return await StoreOperations.Checkout(request with { RequireOpenShift = true }, service, holds, ctx, db, ct);
        });
        app.MapGet(Requests + "{requestId:guid}", Lookup);
    }

    private static async Task<IResult> Lookup(Guid requestId, MiniMarketDbContext db, HttpContext ctx, CancellationToken ct)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        var number = SaleService.SaleNumber(StoreAccess.Station(ctx), requestId);
        var cashier = StoreAccess.Cashier(ctx);
        var record = await db.Sales.AsNoTracking().Where(s => s.Number == number && s.Cashier == cashier)
            .Include(s => s.Items).Include(s => s.Cancellation)
            .Select(s => new { Sale = s, Refunded = db.SaleRefunds.Any(r => r.SaleId == s.Id) })
            .SingleOrDefaultAsync(ct);
        if (record == null) return Results.Ok(new { status = "missing" });
        if (record.Sale.Cancellation != null || record.Refunded)
            return Results.Ok(new { status = record.Sale.Cancellation != null ? "cancelled" : "refunded", id = record.Sale.Id });
        var receipt = StoreOperations.VisibleSale(ctx, SaleDto.From(record.Sale));
        return Results.Ok(new { status = "confirmed", receipt });
    }
}
