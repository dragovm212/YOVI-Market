using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Application.Reports;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Sales;
using static MiniMarket.API.StoreAccess;
using static MiniMarket.Domain.Sales.StoreMoney;

namespace MiniMarket.API;

internal static class Registers
{
    internal sealed record ShiftRequest(decimal? Amount, int? ShiftId, decimal? Expected);
    internal sealed record MovementRequest(Guid RequestId, int ShiftId, string Kind, decimal Amount, string Reason);
    internal sealed record RateRequest(decimal? Percent);

    public static void MapRegisters(this WebApplication app)
    {
        app.MapGet("/api/shifts", ReadShift);
        app.MapPost("/api/shifts/open", (ShiftRequest input, MiniMarketDbContext db, SqliteRegisterReader reader,
            HttpContext ctx, CancellationToken ct) => ChangeShift(input, db, reader, ctx, false, ct));
        app.MapPost("/api/shifts/close", (ShiftRequest input, MiniMarketDbContext db, SqliteRegisterReader reader,
            HttpContext ctx, CancellationToken ct) => ChangeShift(input, db, reader, ctx, true, ct));
        app.MapPost("/api/shifts/movements", Move);
        app.MapGet("/api/owner/today", Today);
        app.MapGet("/api/v1/owner/today", Today);
        app.MapGet("/api/v1/owner/profit", MobileProfit);
        app.MapPost("/api/owner/rate", SetRate);
    }

    // Resolve the selected drawer within the same transaction as the expense or collection.
    internal static async Task<string> PaymentStation(HttpContext ctx, MiniMarketDbContext db, int? shiftId, CancellationToken ct)
    {
        if (shiftId is null) return Station(ctx); // Earlier releases only posted from the principal station.
        var target = await db.Shifts.AsNoTracking().SingleOrDefaultAsync(s => s.Id == shiftId &&
            s.ClosedUtc == null, ct);
        if (target == null || target.Station != Station(ctx) && !IsOwner(ctx))
            throw new OperationConflictException("Abre el turno de la caja correspondiente y vuelve a cargar esta pantalla.");
        return target.Station;
    }

    private static async Task<IResult> ReadShift(MiniMarketDbContext db, SqliteRegisterReader reader,
        HttpContext ctx, string? station, CancellationToken ct)
    {
        var local = Station(ctx);
        if (string.IsNullOrWhiteSpace(station)) station = local;
        if (station != local && !IsOwner(ctx)) return Results.StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (ctx.Request.Query.ContainsKey("active"))
        {
            var all = IsOwner(ctx);
            var open = await db.Shifts.AsNoTracking().Where(s => s.ClosedUtc == null && (all || s.Station == local))
                .OrderBy(s => s.Station).Select(s => new { s.Id, s.Station }).ToListAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { local, open });
        }
        var shift = await db.Shifts.AsNoTracking().SingleOrDefaultAsync(s => s.Station == station && s.ClosedUtc == null, ct);
        var history = await db.Shifts.AsNoTracking().Where(s => s.ClosedUtc != null && s.Station == station)
            .OrderByDescending(s => s.Id).Take(50).ToListAsync(ct);
        var movements = await db.CashMovements.AsNoTracking().Where(m => m.Station == station)
            .OrderByDescending(m => m.CreatedUtc).Take(60).ToListAsync(ct);
        var figures = shift is null ? null : await reader.ReadAsync(shift, ct);
        var boxes = IsOwner(ctx) ? await db.Shifts.Select(s => s.Station).Distinct().OrderBy(s => s).ToListAsync(ct) : [local];
        if (!boxes.Contains(local)) boxes.Insert(0, local);
        await tx.CommitAsync(ct);
        return Results.Ok(new { station, shift, history, movements, boxes, cash = figures?.Cash,
            methods = figures?.Methods ?? new DigitalBreakdown(0,0,0,0,0), expected = Amount(figures?.Cash.Expected ?? 0) });
    }

    private static async Task<IResult> ChangeShift(ShiftRequest input, MiniMarketDbContext db, SqliteRegisterReader reader,
        HttpContext ctx, bool closing, CancellationToken ct)
    {
        var cents = Input(input.Amount ?? throw new ArgumentException("Escribe el importe de caja."), true);
        var station = Station(ctx);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var shift = await db.Shifts.SingleOrDefaultAsync(s => s.Station == station && s.ClosedUtc == null, ct);
        if (closing)
        {
            if (shift == null) throw new OperationConflictException("Esta caja no tiene un turno abierto.");
            var balance = (await reader.ReadAsync(shift, ct)).Cash;
            if ((input.ShiftId is int id && id != shift.Id) ||
                (input.Expected is decimal expected && expected != Amount(balance.Expected)))
                throw new OperationConflictException("Cambió el turno o el efectivo. Actualiza y vuelve a contar antes de cerrar.");
            shift.Expected = Amount(balance.Expected);
            shift.Counted = Amount(cents);
            shift.ClosedBy = Cashier(ctx);
            shift.ClosedUtc = DateTime.UtcNow;
        }
        else
        {
            if (shift != null) throw new OperationConflictException("Ya hay un turno abierto en esta caja.");
            shift = new() { Opening = Amount(cents), Station = station, Cashier = Cashier(ctx), OpenedUtc = DateTime.UtcNow };
            db.Shifts.Add(shift);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(shift);
    }

    private static async Task<IResult> Move(MovementRequest input, MiniMarketDbContext db,
        SqliteRegisterReader reader, HttpContext ctx, CancellationToken ct)
    {
        if (IsCashier(ctx)) return Results.StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var shift = await db.Shifts.SingleOrDefaultAsync(s => s.Id == input.ShiftId, ct)
            ?? throw new OperationConflictException("Abre el turno antes de registrar un movimiento.");
        if (shift.Station != Station(ctx) && !IsOwner(ctx)) return Results.StatusCode(403);
        var movement = new CashMovement(input.RequestId, shift.Id, shift.Station, Cashier(ctx),
            input.Kind, input.Amount, input.Reason);
        var prior = await db.CashMovements.FindAsync([input.RequestId], ct);
        if (prior != null)
        {
            if (prior.ShiftId != shift.Id || prior.Kind != movement.Kind || prior.AmountCents != movement.AmountCents ||
                prior.Reason != movement.Reason || prior.Cashier != movement.Cashier)
                throw new OperationConflictException("Revisa el historial. Este movimiento ya fue procesado.");
            return Results.Ok(prior);
        }
        if (shift.ClosedUtc != null) throw new OperationConflictException("El turno ya cerró. Actualiza la caja.");
        if (movement.Kind == "withdrawal" && movement.AmountCents > (await reader.ReadAsync(shift, ct)).Cash.Expected)
            throw new ArgumentException("El retiro supera el efectivo esperado en esta caja.");
        db.CashMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(movement);
    }

    private static async Task<IResult> SetRate(RateRequest input, HttpContext ctx, MiniMarketDbContext db, CancellationToken ct)
    {
        if (!IsOwner(ctx)) return Results.StatusCode(403);
        var basis = BasisPoints(input.Percent ?? throw new ArgumentException("Escribe el porcentaje."));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (basis != await Rate(db, ct))
        {
            db.ProfitRates.Add(new(0, basis, Cashier(ctx), DateTime.UtcNow));
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { percent = basis / 100m });
    }

    private static async Task<int> Rate(MiniMarketDbContext db, CancellationToken ct) =>
        await db.ProfitRates.OrderByDescending(r => r.Id).Select(r => (int?)r.BasisPoints).FirstOrDefaultAsync(ct) ?? 2000;

    private static async Task<IResult> MobileProfit(string period, HttpContext ctx, MiniMarketDbContext db,
        ReportSummaryService reports, CancellationToken ct)
    {
        if (!IsOwner(ctx)) return Results.StatusCode(403);
        ctx.Response.Headers.CacheControl = "no-store";
        var day = DateOnly.FromDateTime(DateTime.Now);
        if (period is not ("yesterday" or "week" or "month"))
            return Results.BadRequest(new { message = "Elige ayer, esta semana o este mes." });
        var to = period == "yesterday" ? day.AddDays(-1) : day;
        var from = period switch
        {
            "month" => new DateOnly(day.Year, day.Month, 1),
            "week" => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
            _ => to
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var report = await reports.GetAsync(from, to, ct);
        var basis = await Rate(db, ct);
        var estimate = Amount(ProfitTotals.Estimate(Cents(report.Revenue), basis));
        await tx.CommitAsync(ct);
        return Results.Ok(new { from, to, report, percent = basis / 100m, estimate });
    }

    private static async Task<IResult> Today(HttpContext ctx, MiniMarketDbContext db, SqliteRegisterReader reader,
        ReportSummaryService reports, CancellationToken ct)
    {
        if (!IsOwner(ctx)) return Results.StatusCode(403);
        ctx.Response.Headers.CacheControl = "no-store";
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var day = DateOnly.FromDateTime(DateTime.Now);
        var report = await reports.GetAsync(day, day, ct);
        var basis = await Rate(db, ct);
        var estimate = Amount(ProfitTotals.Estimate(Cents(report.Revenue), basis));
        var shifts = await db.Shifts.AsNoTracking().Where(s => s.ClosedUtc == null).OrderBy(s => s.Station).ToListAsync(ct);
        var boxes = new List<object>();
        long expected = 0;
        foreach (var shift in shifts)
        {
            var cash = (await reader.ReadAsync(shift, ct)).Cash;
            boxes.Add(new { shift.Station, shift.Cashier, shift.OpenedUtc, expected = Amount(cash.Expected) });
            expected = checked(expected + cash.Expected);
        }
        var products = db.Products.AsNoTracking().Where(p => p.IsActive)
            .Select(p => new { p.Name, p.Stock, p.MinimumStock, p.ByWeight, p.ExpiresOn });
        var low = products.Where(p => p.Stock <= p.MinimumStock);
        var dated = products.Where(p => p.Stock > 0 && p.ExpiresOn <= day.AddDays(14));
        var holds = db.HeldSales.AsNoTracking().Where(h => !h.Closed);
        var data = new {
            day, report, boxes, expected = Amount(expected), estimate, percent = basis / 100m,
            lowCount = await low.CountAsync(ct),
            low = await low.OrderBy(p => p.Stock).ThenBy(p => p.Name).Take(6).ToListAsync(ct),
            datedCount = await dated.CountAsync(ct),
            dated = await dated.OrderBy(p => p.ExpiresOn).ThenBy(p => p.Name).Take(6).ToListAsync(ct),
            holdsCount = await holds.CountAsync(ct),
            holds = await holds.OrderBy(h => h.SavedUtc).Take(6).Select(h => new { h.Station, h.Cashier, h.SavedUtc, h.TotalCents }).ToListAsync(ct)
        };
        await tx.CommitAsync(ct);
        return Results.Ok(data);
    }
}
