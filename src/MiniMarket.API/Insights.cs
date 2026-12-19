using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

public static class Insights
{
    public sealed record Question(string Topic, string Preview, bool Consent);
    private static readonly HttpClient Gemini = new() { Timeout = TimeSpan.FromSeconds(25) };
    private static string? ApiKey => Environment.GetEnvironmentVariable("YOVI_GEMINI_API_KEY");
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
        app.MapPost("/api/insights/ask", Ask);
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

    private static async Task<IResult> Summary(MiniMarketDbContext db, int? lead, CancellationToken ct)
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
                           select new { item.ProductId, item.Quantity, item.LineTotal, item.UnitCost }).ToListAsync(ct);
        var quantities = lines.GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        var gross = lines.Sum(x => x.LineTotal);
        var cost = lines.Sum(x => x.UnitCost * x.Quantity);
        var value = rows.Where(x => x.CreatedAtUtc >= today).Sum(x => x.Total);
        var prior = rows.Where(x => x.CreatedAtUtc >= previous && x.CreatedAtUtc <= until).Sum(x => x.Total);
        var past = rows.Where(x => x.CreatedAtUtc < today).Select(x =>
            DateTime.SpecifyKind(x.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime()).ToList();
        var peak = past.GroupBy(t => t.Hour).OrderByDescending(g => g.Count()).Select(g => (int?)g.Key).FirstOrDefault();
        var observed = past.Count == 0 ? 0 : (now.Date - past.Min().Date).Days;
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);
        var plans = products.Select(p =>
        {
            var sold = quantities.GetValueOrDefault(p.Id);
            decimal rate = observed < 7 ? 0 : sold / observed;
            var restock = Math.Max(0, p.MinimumStock + days * rate - p.Stock);
            return new { p.Name, p.Stock, p.MinimumStock, p.ByWeight, sold,
                cover = rate > 0 ? (decimal?)decimal.Round(p.Stock/rate, 1) : null,
                order = p.ByWeight ? Math.Ceiling(restock * 1000)/1000 : Math.Ceiling(restock) };
        }).OrderByDescending(x => x.order > 0).ThenBy(x => x.cover ?? decimal.MaxValue).ToList();
        var anonymous = new {
            tendencia = prior <= 0 ? "sin comparación" : value > prior ? "sube" : value < prior ? "baja" : "estable",
            horaPico = peak == null ? "sin datos" : peak < 12 ? "mañana" : peak < 18 ? "tarde" : "noche",
            margen = gross == 0 ? "sin datos" : gross > cost ? "positivo" : "no positivo",
            historialSuficiente = observed >= 7, requiereReposicion = plans.Any(x => x.order > 0),
            existenProductosSinVentas = observed >= 7 && plans.Any(x => x.sold == 0 && x.Stock > 0)
        };
        return Results.Ok(new { value, prior, peak, observed, plans, margin = gross == 0 ? (decimal?)null : decimal.Round((gross-cost)*100/gross,1),
            enabled = !string.IsNullOrWhiteSpace(ApiKey), preview = JsonSerializer.Serialize(anonymous) });
    }

    private static async Task<IResult> Ask(Question input, MiniMarketDbContext db, CancellationToken ct)
    {
        if (!input.Consent || input.Topic == null || !Topics.TryGetValue(input.Topic, out var question))
            return Results.BadRequest(new { message = "Revisa y autoriza el resumen antes de enviarlo." });
        if (string.IsNullOrWhiteSpace(ApiKey)) return Results.BadRequest(new { message = "Gemini no está activado en esta PC." });
        var result = (IValueHttpResult)await Summary(db, 3, ct);
        var preview = JsonSerializer.SerializeToElement(result.Value).GetProperty("preview").GetString();
        if (preview != input.Preview) return Results.Conflict(new { message = "Los datos cambiaron. Actualiza y revisa el resumen." });
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.1-flash-lite:generateContent");
            request.Headers.Add("x-goog-api-key", ApiKey);
            var text = "Para un minimarket peruano. Responde en español en máximo 100 palabras, sin inventar cifras ni causas. " +
                question + " Da dos sugerencias sujetas a revisión del administrador. Datos agregados: " + preview;
            request.Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text } } } } });
            using var response = await Gemini.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var advice = json.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
            return Results.Ok(new { advice });
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException
            or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            return Results.Json(new { message = "Gemini no está disponible. Revisa internet, la clave y la cuota. El análisis local sigue activo." }, statusCode: 503);
        }
    }
}
