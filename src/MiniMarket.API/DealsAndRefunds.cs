using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Application.Sales;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Products;
using MiniMarket.Domain.Sales;
using MiniMarket.Infrastructure.Persistence;
using static MiniMarket.API.StoreAccess;

namespace MiniMarket.API;

internal static class DealsAndRefunds
{
    internal sealed record DealInput(string Name, decimal Price, ComboPart[] Parts, bool Confirmed);
    internal sealed record Confirm(bool Confirmed);
    internal sealed record Request(int LineId, decimal Quantity, string? Reason = null, Guid? RequestId = null,
        RefundPlan? Expected = null, bool Confirmed = false);

    public static async Task<List<object>> Catalog(MiniMarketDbContext db, CancellationToken ct)
    {
        var combos = await db.Combos.AsNoTracking().Where(c => c.DisabledUtc == null).OrderBy(c => c.Name).ToListAsync(ct);
        var result = new List<object>();
        if (combos.Count == 0) return result;
        var ids = combos.SelectMany(c => c.Parts.Select(p => p.ProductId)).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var c in combos)
        {
            string? issue = null;
            try { c.Expand(products, 1); }
            catch (ArgumentException e) { issue = e.Message; }
            var price = StoreMoney.Amount(c.PriceCents);
            result.Add(new { id = -c.Id, comboId = c.Id, c.Name, isActive = issue == null,
                category = "Combos", salePrice = price, effectivePrice = price, byWeight = false,
                stock = issue == null ? c.Available(products) : 0, issue,
                parts = c.Parts.Select(x => new { x.ProductId, x.Quantity, name = products.GetValueOrDefault(x.ProductId)?.Name ?? "Producto retirado",
                    byWeight = products.GetValueOrDefault(x.ProductId)?.ByWeight ?? false }) });
        }
        return result;
    }

    public static void MapDealsAndRefunds(this WebApplication app)
    {
        app.MapGet("/api/combos", Catalog);
        app.MapPost("/api/combos", async (DealInput input, HttpContext ctx, MiniMarketDbContext db, CancellationToken ct) =>
        {
            if (!input.Confirmed) throw new ArgumentException("Confirma el combo.");
            var deal = new Combo(input.Name, input.Price, input.Parts, Cashier(ctx));
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var names = await db.Combos.Where(c => c.DisabledUtc == null).Select(c => c.Name).ToListAsync(ct);
            if (names.Contains(deal.Name, StringComparer.OrdinalIgnoreCase))
                throw new OperationConflictException("Ya existe un combo activo con este nombre.");
            var ids = deal.Parts.Select(p => p.ProductId).ToArray();
            var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
            deal.Expand(products, 1);
            db.Combos.Add(deal);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { deal.Id });
        });
        app.MapPost("/api/combos/{id:int}/disable", async (int id, Confirm input, MiniMarketDbContext db, HttpContext ctx, CancellationToken ct) =>
        {
            if (!input.Confirmed) throw new ArgumentException("Confirma la desactivación.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var combo = await db.Combos.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (combo == null) return Results.NotFound();
            combo.Disable(Cashier(ctx));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { combo.Id });
        });
        app.MapPost("/api/sales/{id:int}/refund-preview", async (int id, Request input, MiniMarketDbContext db, CancellationToken ct) =>
        {
            var (_, plan) = await Quote(db, id, input, ct);
            return Results.Ok(plan);
        });
        app.MapGet("/api/sales/{id:int}/refunds", async (int id, MiniMarketDbContext db, CancellationToken ct) =>
            await db.SaleRefunds.Where(r => r.SaleId == id).OrderByDescending(r => r.CreatedUtc)
                .Select(r => new { r.Product, r.QuantityMilli, r.AmountCents, r.CashCents, r.CardCents, r.WalletCents,
                    r.CreditCents, r.CreatedUtc, r.Reason, r.Operator, r.Station }).ToListAsync(ct));
        app.MapPost("/api/sales/{id:int}/refund", Refund);
    }

    private static async Task<(Sale, RefundPlan)> Quote(MiniMarketDbContext db, int id, Request input, CancellationToken ct)
    {
        var sale = await db.Sales.Include(s => s.Items).Include(s => s.Cancellation).SingleOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ArgumentException("No se encontró el recibo.");
        var paid = await db.Collections.Where(c => c.SaleId == id).Select(c => c.Amount).ToListAsync(ct);
        var plan = sale.QuoteRefund(input.LineId, input.Quantity, paid.Sum());
        if (plan.CashCents > 0 && !await db.Shifts.AnyAsync(s => s.Station == plan.Station && s.ClosedUtc == null, ct))
            throw new OperationConflictException($"Abre un turno en la caja {plan.Station} para devolver efectivo.");
        return (sale, plan);
    }

    private static async Task<IResult> Refund(int id, Request input, MiniMarketDbContext db, HttpContext ctx, CancellationToken ct)
    {
        if (!input.Confirmed || input.RequestId is not Guid key || key == Guid.Empty || input.Expected == null)
            throw new ArgumentException("Revisa y confirma la devolución.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await db.SaleRefunds.SingleOrDefaultAsync(r => r.Id == key, ct);
        if (prior != null)
        {
            if (prior.SaleId != id || prior.LineId != input.LineId || prior.QuantityMilli != input.Quantity * 1000 ||
                prior.Operator != Cashier(ctx) || prior.Reason != input.Reason?.Trim() || prior.AmountCents != input.Expected.AmountCents)
                throw new OperationConflictException("La operación ya fue registrada con otros datos.");
            return Results.Ok(new { prior.AmountCents, repeated = true });
        }
        var (sale, plan) = await Quote(db, id, input, ct);
        if (plan != input.Expected) throw new OperationConflictException("La venta cambió. Vuelve a calcular el importe.");
        var original = await db.SaleRefunds.AnyAsync(r => r.SaleId == id, ct)
            ? null : JsonSerializer.Serialize(SaleDto.From(sale));
        db.SaleRefunds.Add(new SaleRefund(key, id, plan, input.Reason ?? "", Cashier(ctx), original));
        var line = sale.Items.Single(i => i.Id == plan.LineId);
        var product = await db.Products.SingleAsync(p => p.Id == line.ProductId, ct);
        var restored = sale.Return(plan, product);
        db.StockMovements.Add(StockMovement.Record(product, plan.StockUnits, StockMovementType.Refund,
            "Devolución · " + input.Reason!.Trim(), sale.Number, StockMovement.Describe(restored),
            line.UnitCost / line.UnitsPerPresentation));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { plan.AmountCents, repeated = false });
    }
}
