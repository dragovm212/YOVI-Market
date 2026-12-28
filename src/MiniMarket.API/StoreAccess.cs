using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

public static class StoreAccess
{
    private static readonly string StoreZone = TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var iana)
        ? iana : TimeZoneInfo.Local.Id;
    public const string Cookie = "YoviOperator";
    public static string Station(HttpContext ctx) => ctx.Items[MiniMarketHost.SaleStationKey] as string ?? "P0001";
    public static string Cashier(HttpContext ctx) => ctx.Items["operator"] as string ?? "Local";
    public static bool IsCashier(HttpContext ctx) => ctx.Items["cashier"] is true;
    private sealed record Session(string Name, bool Admin, string Station);
    public sealed record ChangePassword(string Current, string Replacement);
    private static bool ValidPassword(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value.Length <= 256 && (value.Length >= 8 || (value.Length >= 6 && value.All(char.IsAsciiDigit)));
    public sealed record Credentials(string Name, string Password, bool Admin = false);

    public static void UseStoreAccess(this WebApplication app)
    {
        var hasher = new PasswordHasher<string>();
        var cache = app.Services.GetRequiredService<IMemoryCache>();
        app.Use(async (ctx, next) =>
        {
            var request = ctx.Request;
            var page = request.Path == "/" || (request.Path.Value!.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                && request.Path != "/login.html");
            if (!page && !request.Path.StartsWithSegments("/api") || request.Path == "/api/health")
            {
                await next();
                return;
            }
            var db = ctx.RequestServices.GetRequiredService<MiniMarketDbContext>();
            var configured = await db.Operators.AnyAsync(ctx.RequestAborted);
            var key = request.Cookies[Cookie];
            var session = key is null ? null : cache.Get<Session>("operator:" + key);
            if (session?.Station != Station(ctx)) session = null;
            if (page)
            {
                ctx.Response.Headers.CacheControl = "no-store";
                if (session is null) ctx.Response.Redirect("/login.html");
                else await next();
                return;
            }
            var remote = ctx.Items.ContainsKey(MiniMarketHost.SaleStationKey);
            var cashier = remote || session is { Admin: false };
            ctx.Items["cashier"] = cashier;
            ctx.Items["operator"] = session?.Name;
            if (request.Path == "/api/session" && HttpMethods.IsGet(request.Method))
            {
                await ctx.Response.WriteAsJsonAsync(new { configured, name = session?.Name, cashier, station = Station(ctx), timeZone = StoreZone });
                return;
            }
            var path = request.Path.Value!.TrimEnd('/').ToLowerInvariant();
            if (path is "/api/session/login" or "/api/session/logout")
            {
                await next();
                return;
            }
            if (session is null && (configured || remote || path != "/api/operators" || !HttpMethods.IsPost(request.Method)))
            {
                ctx.Response.StatusCode = 401;
                await ctx.Response.WriteAsJsonAsync(new { message = "Inicia sesión para continuar." });
                return;
            }
            if (cashier && !RegisterRoute(request))
            {
                ctx.Response.StatusCode = 403;
                await ctx.Response.WriteAsJsonAsync(new { message = "Se requiere acceso de administrador." });
                return;
            }
            await next();
        });

        app.MapPost("/api/session/login", async (Credentials data, MiniMarketDbContext db, HttpContext ctx) =>
        {
            var station = Station(ctx);
            var attemptsKey = "login:" + station;
            var attempts = cache.Get<int>(attemptsKey);
            if (attempts >= 8) return Results.Json(new { message = "Espera un minuto antes de volver a intentar." }, statusCode: 429);
            var user = await db.Operators.SingleOrDefaultAsync(x => x.Name == (data.Name ?? "").Trim());
            if (user is null || data.Password is not { Length: > 0 and <= 256 } ||
                hasher.VerifyHashedPassword(user.Name, user.PasswordHash, data.Password) == PasswordVerificationResult.Failed)
            {
                cache.Set(attemptsKey, attempts + 1, TimeSpan.FromMinutes(1));
                return Results.BadRequest(new { message = "Usuario o contraseña incorrectos." });
            }
            cache.Remove(attemptsKey);
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            cache.Set("operator:" + id, new Session(user.Name, user.Admin, station), TimeSpan.FromHours(12));
            ctx.Response.Cookies.Append(Cookie, id, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/" });
            return Results.Ok(new { user.Name });
        });
        app.MapPost("/api/session/password", async (ChangePassword input, MiniMarketDbContext db, HttpContext ctx) =>
        {
            var name = Cashier(ctx);
            var key = "password:" + name;
            var attempts = cache.Get<int>(key);
            if (attempts >= 8) return Results.Json(new { message = "Espera un minuto antes de volver a intentar." }, statusCode: 429);
            var user = await db.Operators.SingleAsync(x => x.Name == name);
            if (input.Current is not { Length: > 0 and <= 256 } ||
                hasher.VerifyHashedPassword(name, user.PasswordHash, input.Current) == PasswordVerificationResult.Failed)
            {
                cache.Set(key, attempts + 1, TimeSpan.FromMinutes(1));
                return Results.BadRequest(new { message = "La clave actual no coincide." });
            }
            if (!ValidPassword(input.Replacement)) return Results.BadRequest(new { message = "Elige un PIN de 6 dígitos como mínimo o una clave de 8 a 256 caracteres." });
            var hash = hasher.HashPassword(name, input.Replacement);
            await db.Operators.Where(x => x.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.PasswordHash, hash));
            cache.Remove(key);
            return Results.NoContent();
        });
        app.MapPost("/api/session/logout", (HttpContext ctx) =>
        {
            cache.Remove("operator:" + ctx.Request.Cookies[Cookie]);
            ctx.Response.Cookies.Delete(Cookie);
            return Results.NoContent();
        });
        app.MapGet("/api/operators", (MiniMarketDbContext db) => db.Operators.Select(x => new { x.Name, x.Admin }).ToListAsync());
        app.MapPost("/api/operators", async (Credentials data, MiniMarketDbContext db, HttpContext ctx) =>
        {
            var name = data.Name?.Trim();
            if (name is not { Length: >= 2 and <= 48 } || !ValidPassword(data.Password))
                throw new ArgumentException("Ingresa un usuario de 2 a 48 caracteres y un PIN de al menos 6 dígitos o una contraseña de 8 a 256 caracteres.");
            await using var transaction = await db.Database.BeginTransactionAsync();
            var first = !await db.Operators.AnyAsync();
            if (!first && ctx.Items["operator"] is null) return Results.StatusCode(403);
            if (await db.Operators.AnyAsync(x => x.Name == name)) throw new ArgumentException("El usuario ya existe.");
            db.Operators.Add(new(0, name, hasher.HashPassword(name, data.Password), first || data.Admin));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return Results.Ok(new { first });
        });
    }

    public static bool RegisterRoute(HttpRequest request)
    {
        var path = request.Path.Value;
        if (HttpMethods.IsPost(request.Method))
            return path is "/api/sales" or "/api/session/password" or "/api/session/login" or "/api/session/logout" or "/api/shifts/open" or "/api/shifts/close";
        if (!HttpMethods.IsGet(request.Method)) return false;
        if (path is "/api/health" or "/api/products" or "/api/sales" or "/api/sales/period" or "/api/sales/history" or "/api/alerts" or "/api/session" or "/api/shifts") return true;
        return path is not null && path.StartsWith("/api/sales/", StringComparison.Ordinal) &&
            int.TryParse(path.AsSpan("/api/sales/".Length), out _);
    }
}
