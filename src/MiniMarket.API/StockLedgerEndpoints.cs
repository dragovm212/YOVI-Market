using Microsoft.EntityFrameworkCore;
using MiniMarket.Application;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Reports;

namespace MiniMarket.API;

internal static class StockLedgerEndpoints
{
    internal sealed record LotCorrection(Guid Id, DateOnly? Previous, DateOnly? ExpiresOn, bool Confirmed);

    public static void MapStockLedger(this WebApplication app)
    {
        app.MapGet("/api/inventory/kardex", async (int productId, DateOnly? from, DateOnly? to, string? kind,
            StockLedgerReport report, CancellationToken ct, int page = 1, bool excel = false) =>
        {
            var data = await report.ReadAsync(productId, from, to, kind, page, excel, ct);
            if (data == null) return Results.NotFound(new { message = "Elige un producto del catálogo." });
            if (!excel) return Results.Ok(data);
            return Results.File(StockLedgerReport.Excel(data, from, to),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"kardex-{productId}-{data.Today:yyyyMMdd}.xlsx");
        });
        app.MapPost("/api/inventory/products/{id:int}/expiry", async (int id, LotCorrection input,
            MiniMarketDbContext db, CancellationToken ct) =>
        {
            if (!input.Confirmed) throw new ArgumentException("Confirma el cambio de fecha.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id && p.IsActive, ct)
                ?? throw new OperationConflictException("El producto no está disponible.");
            product.CorrectLotDate(input.Id, input.Previous, input.ExpiresOn);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { product.ExpiresOn });
        });
    }
}
