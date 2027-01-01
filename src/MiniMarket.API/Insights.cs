using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

public static partial class Insights
{
    public sealed record Question(string? Topic, string? Preview, bool Consent);
    public sealed record Conversation(string? Snapshot, bool Consent);
    private sealed record Plan(string Name, string? Code, int Id, decimal Stock, decimal MinimumStock, bool ByWeight,
        string? Category, DateOnly? ExpiresOn, int History, string Status, int? ExpiresIn, decimal Sold,
        decimal SoldToday, decimal Daily, decimal? Cover, decimal Order, decimal PurchaseCost, decimal SalePrice,
        decimal EffectivePrice, DateOnly? PromoEnd, string? LastSupplier);
    private sealed record Dashboard(decimal Value, decimal Prior, int? Peak, int Observed,
        List<Plan> Plans, decimal? Margin, bool Enabled, string Preview);
    private static readonly Dictionary<string,string> Topics = new()
    {
        ["ventas"] = "Explica la tendencia de ventas.",
        ["horas"] = "Sugiere cómo organizar la atención por horario.",
        ["stock"] = "Explica cómo priorizar las reposiciones.",
        ["promociones"] = "Propón una promoción prudente para productos de baja rotación.",
        ["margen"] = "Explica cómo cuidar el margen bruto."
    };

    public static void MapInsights(this WebApplication app)
    {
        app.MapGet("/api/statistics", Statistics);
        app.MapGet("/api/insights", Summary);
        app.MapGet("/api/alerts", Alerts);
        app.MapPost("/api/alerts/advice", AlertAdvice);
        app.MapGet("/api/insights/order.xlsx", OrderSheet);
        app.MapPost("/api/insights/ask", Ask);
        app.MapPost("/api/insights/context", Prepare);
        app.MapPost("/api/insights/chat", Chat);
    }

    // La hora de la PC principal define el día de negocio de todas las cajas.
    private static async Task<IResult> Statistics(MiniMarketDbContext db, CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = now.Date.ToUniversalTime();
        var yesterday = now.Date.AddDays(-1).ToUniversalTime();
        var until = now.AddDays(-1).ToUniversalTime();
        var end = now.ToUniversalTime();
        var rows = await db.Sales.AsNoTracking().Where(s => s.Cancellation == null &&
            ((s.CreatedAtUtc >= yesterday && s.CreatedAtUtc <= until) ||
             (s.CreatedAtUtc >= today && s.CreatedAtUtc <= end)))
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => new { s.Id, s.Number, s.CreatedAtUtc, s.Total, s.PaymentMethod, s.Cash, s.Card, s.Wallet,
                s.WalletKind, s.Cashier }).ToListAsync(ct);
        var stations = rows.GroupBy(s => s.Number.Split('-') is [_, var station, ..] && s.Number.Count(c => c == '-') >= 2
                ? station : "P0001").Select(group =>
        {
            var sales = group.Where(s => s.CreatedAtUtc >= today).ToList();
            decimal[] Hourly(bool current)
            {
                var hours = new decimal[now.Hour + 1];
                foreach (var sale in group.Where(s => (s.CreatedAtUtc >= today) == current))
                {
                    var h = DateTime.SpecifyKind(sale.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime().Hour;
                    if (h < hours.Length) hours[h] += sale.Total;
                }
                return hours;
            }
            return new
            {
                station = group.Key, count = sales.Count, today = Hourly(true), yesterday = Hourly(false),
                payments = new[] { sales.Sum(x => x.Cash), sales.Where(x => x.WalletKind == "Yape").Sum(x => x.Wallet),
                    sales.Where(x => x.WalletKind == "Plin").Sum(x => x.Wallet), sales.Sum(x => x.Card),
                    sales.Where(x => x.WalletKind == null).Sum(x => x.Wallet), sales.Where(x => (int)x.PaymentMethod == 5).Sum(x => x.Total) },
                recent = sales.Take(5).Select(x => new { x.Id, x.Total, x.PaymentMethod, x.WalletKind, x.Cashier,
                    time = DateTime.SpecifyKind(x.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss") })
            };
        });
        return Results.Ok(new { hour = now.Hour, time = now.ToString("HH:mm:ss"), stations });
    }

    private static async Task<IResult> Summary(MiniMarketDbContext db, GeminiClient gemini, int? lead, CancellationToken ct)
        => Results.Ok(await Calculate(db, gemini, lead, ct));

    private static async Task<Dashboard> Calculate(MiniMarketDbContext db, GeminiClient gemini, int? lead, CancellationToken ct)
    {
        int days = Math.Clamp(lead ?? 3, 1, 60);
        var now = DateTime.Now;
        var start = now.Date.AddDays(-28).ToUniversalTime();
        var today = now.Date.ToUniversalTime();
        var previous = now.Date.AddDays(-1).ToUniversalTime();
        var until = now.AddDays(-1).ToUniversalTime();
        var rows = await db.Sales.AsNoTracking().Where(s => s.Cancellation == null && s.CreatedAtUtc >= start)
            .Select(s => new { s.CreatedAtUtc, s.Total }).ToListAsync(ct);
        var lines = await (from item in db.SaleItems.AsNoTracking()
                           join sale in db.Sales on item.SaleId equals sale.Id
                           where sale.Cancellation == null && sale.CreatedAtUtc >= start && sale.CreatedAtUtc < today
                           select new { item.ProductId, item.Quantity, item.UnitsPerPresentation, item.LineTotal, item.UnitCost }).ToListAsync(ct);
        var quantities = lines.GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity * x.UnitsPerPresentation));
        var soldToday = (await (from item in db.SaleItems.AsNoTracking()
                                join sale in db.Sales on item.SaleId equals sale.Id
                                where sale.Cancellation == null && sale.CreatedAtUtc >= today
                                select new { item.ProductId, item.Quantity, item.UnitsPerPresentation }).ToListAsync(ct))
            .GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity * x.UnitsPerPresentation));
        var gross = lines.Sum(x => x.LineTotal);
        var cost = lines.Sum(x => x.UnitCost * x.Quantity);
        var value = rows.Where(x => x.CreatedAtUtc >= today).Sum(x => x.Total);
        var prior = rows.Where(x => x.CreatedAtUtc >= previous && x.CreatedAtUtc <= until).Sum(x => x.Total);
        var past = rows.Where(x => x.CreatedAtUtc < today).Select(x =>
            DateTime.SpecifyKind(x.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime()).ToList();
        var peak = past.GroupBy(t => t.Hour).OrderByDescending(g => g.Count()).Select(g => (int?)g.Key).FirstOrDefault();
        var observed = past.Count == 0 ? 0 : (now.Date - past.Min().Date).Days;
        var newest = db.Purchases.GroupBy(x => x.ProductId).Select(g => g.Max(x => x.Id));
        var suppliers = await (from purchase in db.Purchases.AsNoTracking()
            join supplier in db.Suppliers on purchase.SupplierId equals supplier.Id
            where newest.Contains(purchase.Id)
            select new { purchase.ProductId, supplier.Name }).ToDictionaryAsync(x => x.ProductId, x => x.Name, ct);
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);
        var firstMoves = (await db.StockMovements.AsNoTracking().GroupBy(x => x.ProductId)
            .Select(g => new { Id = g.Key, Date = g.Min(x => x.CreatedAtUtc) }).ToListAsync(ct))
            .ToDictionary(x => x.Id, x => DateTime.SpecifyKind(x.Date, DateTimeKind.Utc).ToLocalTime().Date);
        var plans = products.Select(p =>
        {
            var sold = quantities.GetValueOrDefault(p.Id);
            var history = firstMoves.TryGetValue(p.Id, out var first) ? Math.Clamp((now.Date - first).Days, 0, observed) : observed;
            decimal rate = history < 7 ? 0 : sold / history;
            var restock = Math.Max(0, p.MinimumStock + days * rate - p.Stock);
            int? expiresIn = p.ExpiresOn?.DayNumber - DateOnly.FromDateTime(now).DayNumber;
            var status = p.Stock == 0 ? "out" : restock > 0 || p.Stock <= p.MinimumStock ? "low"
                : history < 7 || rate == 0 ? "unknown" : "ok";
            return new Plan(p.Name, p.Code, p.Id, p.Stock, p.MinimumStock, p.ByWeight, p.Category, p.ExpiresOn,
                history, status, expiresIn, sold, soldToday.GetValueOrDefault(p.Id), decimal.Round(rate, 3),
                rate > 0 ? decimal.Round(p.Stock / rate, 1) : null,
                p.ByWeight ? Math.Ceiling(restock * 1000)/1000 : Math.Ceiling(restock),
                p.PurchaseCost, p.SalePrice, p.EffectivePrice, p.PromoEnd, suppliers.GetValueOrDefault(p.Id));
        }).OrderByDescending(x => x.Status == "out").ThenByDescending(x => x.Order > 0)
          .ThenBy(x => x.Cover ?? decimal.MaxValue).ToList();
        var anonymous = new {
            tendencia = prior <= 0 ? "sin comparación" : value > prior ? "sube" : value < prior ? "baja" : "estable",
            horaPico = peak == null ? "sin datos" : peak < 12 ? "mañana" : peak < 18 ? "tarde" : "noche",
            margen = gross == 0 ? "sin datos" : gross > cost ? "positivo" : "no positivo",
            historialSuficiente = observed >= 7, requiereReposicion = plans.Any(x => x.Order > 0),
            existenProductosSinVentas = plans.Any(x => x.History >= 7 && x.Sold == 0 && x.SoldToday == 0 && x.Stock > 0)
        };
        return new Dashboard(value, prior, peak, observed, plans, gross == 0 ? null : decimal.Round((gross-cost)*100/gross,1),
            gemini.Enabled, JsonSerializer.Serialize(anonymous));
    }

    private static async Task<IResult> Ask(Question input, MiniMarketDbContext db, GeminiClient gemini, CancellationToken ct)
    {
        if (!input.Consent || input.Topic == null || !Topics.TryGetValue(input.Topic, out var question))
            return Results.BadRequest(new { message = "Revisa y autoriza el resumen antes de enviarlo." });
        if (!gemini.Enabled) return Results.BadRequest(new { message = "Gemini no está activado en esta PC." });
        var result = (IValueHttpResult)await Summary(db, gemini, 3, ct);
        var preview = JsonSerializer.SerializeToElement(result.Value).GetProperty("preview").GetString();
        if (preview != input.Preview) return Results.Conflict(new { message = "Los datos cambiaron. Actualiza y revisa el resumen." });
        var prompt = "Para un minimarket peruano. Responde en español en máximo 100 palabras, sin inventar cifras ni causas. " +
            question + " Da dos sugerencias sujetas a revisión del administrador. Datos agregados: " + preview;
        var answer = await gemini.Generate([new { text = prompt }], ct);
        return answer.Error ?? Results.Ok(new { advice = answer.Text });
    }
}
