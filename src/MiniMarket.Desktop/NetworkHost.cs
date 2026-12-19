using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MiniMarket.API;

namespace MiniMarket.Desktop;

internal static class NetworkHost
{
    public static void Protect(WebApplication app, MarketNetwork network, string session)
    {
        app.Use(async (HttpContext context, RequestDelegate next) =>
        {
            var request = context.Request;
            context.Response.Headers.CacheControl = "no-store";
            if (context.Connection.LocalPort == MarketNetwork.Port)
            {
                await HandleLanAsync(context, next, network);
                return;
            }

            if (request.Host.Value != Program.Address.Authority ||
                !request.Cookies.TryGetValue(Program.SessionCookie, out var cookie) ||
                !MarketNetwork.EqualsSecret(session, cookie))
            {
                context.Response.StatusCode = 403;
                return;
            }
            if (!HttpMethods.IsGet(request.Method) && request.Headers.TryGetValue("Origin", out var origin) &&
                !string.Equals(origin, Program.Address.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal))
            {
                context.Response.StatusCode = 403;
                return;
            }
            await next(context);
        });
    }

    private static async Task HandleLanAsync(HttpContext context, RequestDelegate next, MarketNetwork network)
    {
        var request = context.Request;
        if (!request.IsHttps || network.Options.Role != "principal" ||
            !MarketNetwork.IsPrivate(context.Connection.RemoteIpAddress))
        {
            context.Response.StatusCode = 403;
            return;
        }

        if (request.Path == "/api/lan/pair" && HttpMethods.IsPost(request.Method))
        {
            if (!request.HasJsonContentType() || request.ContentLength is null or > 512)
            {
                context.Response.StatusCode = 400;
                return;
            }

            PairRequest? payload;
            try { payload = await request.ReadFromJsonAsync<PairRequest>(context.RequestAborted); }
            catch (System.Text.Json.JsonException) { payload = null; }
            var paired = payload?.Code is { Length: 32 } code ? network.Pair(code) : null;
            if (paired is null) context.Response.StatusCode = 403;
            else await context.Response.WriteAsJsonAsync(paired, context.RequestAborted);
            return;
        }

        var authorization = request.Headers.Authorization.ToString();
        if (!IsRegisterRoute(request) || !authorization.StartsWith("Bearer ", StringComparison.Ordinal) ||
            network.Identify(authorization[7..]) is not { } station)
        {
            context.Response.StatusCode = 403;
            return;
        }
        context.Items[MiniMarketHost.SaleStationKey] = station;
        context.Response.Headers["Yovi-Server"] = Environment.MachineName;
        await next(context);
    }

    private static bool IsRegisterRoute(HttpRequest request) => StoreAccess.RegisterRoute(request);

    public static WebApplication CreateRegister(WebApplicationOptions options, MarketNetwork network,
        string session, DesktopErrorLog log, int? loopbackPort = null)
    {
        var builder = WebApplication.CreateBuilder(options);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, loopbackPort ?? Program.Address.Port));
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(log);
        if (network.Options is { Address: { } address, Fingerprint: { } fingerprint, Token: { } token })
        {
            var client = MarketNetwork.CreateClient(MarketNetwork.ParseAddress(address), fingerprint);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            builder.Services.AddSingleton(_ => client);
        }

        var app = builder.Build();
        Protect(app, network, session);
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (IsRegisterRoute(request))
            {
                await ForwardAsync(context, network);
                return;
            }

            if (request.Path.Value?.EndsWith(".html", StringComparison.OrdinalIgnoreCase) == true &&
                request.Path.Value is not ("/login.html" or "/pos.html" or "/sales.html" or "/settings.html") || request.Path == "/")
            {
                context.Response.Redirect("/pos.html");
                return;
            }
            await next(context);
        });
        app.UseStaticFiles();
        ConfigureLocalEndpoints(app, network);
        return app;
    }

    private static async Task ForwardAsync(HttpContext context, MarketNetwork network)
    {
        var request = context.Request;
        var client = context.RequestServices.GetService<HttpClient>();
        if (client is null)
        {
            await Unavailable(context, "Empareja esta caja con la PC principal en Configuración.");
            return;
        }
        var address = MarketNetwork.ParseAddress(network.ActiveAddress!);
        var url = new Uri(address, request.Path + request.QueryString);
        using var message = new HttpRequestMessage(new HttpMethod(request.Method), url);
        if (request.Cookies.TryGetValue(StoreAccess.Cookie, out var sessionId) &&
            sessionId.Length == 64 && sessionId.All(Uri.IsHexDigit))
            message.Headers.Add("Cookie", StoreAccess.Cookie + "=" + sessionId);
        if (HttpMethods.IsPost(request.Method))
        {
            if (!request.HasJsonContentType() || request.ContentLength is null or > 131072)
            {
                context.Response.StatusCode = 400;
                return;
            }
            message.Content = new StreamContent(request.Body);
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        try
        {
            using var upstream = await client.SendAsync(message, context.RequestAborted);
            if (upstream.IsSuccessStatusCode && upstream.Headers.TryGetValues("Yovi-Server", out var names) &&
                names.FirstOrDefault() is { } server)
                network.RememberServer(address.Host, server);
            if (upstream.StatusCode == HttpStatusCode.Forbidden)
            {
                await Unavailable(context, "La PC principal rechazó la caja. Vuelve a emparejarla.");
                return;
            }
            if (upstream.Headers.TryGetValues("Set-Cookie", out var cookies))
                foreach (var value in cookies.Where(v => v.StartsWith(StoreAccess.Cookie + "=", StringComparison.Ordinal)))
                    context.Response.Headers.Append("Set-Cookie", value);
            context.Response.StatusCode = (int)upstream.StatusCode;
            context.Response.ContentType = upstream.Content.Headers.ContentType?.ToString() ?? "application/json";
            await upstream.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
        }
        catch (Exception error) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested &&
            error is HttpRequestException or TaskCanceledException)
        {
            if (HttpMethods.IsGet(request.Method) && network.ServerName is { } server)
                await FindPairedServer(client, network, server, context.RequestAborted);
            await Unavailable(context, HttpMethods.IsPost(request.Method)
                ? "Se perdió la conexión al guardar. Revisa el Historial antes de intentar cobrar de nuevo."
                : "Sin conexión con la PC principal.");
        }
    }

    // Resolve only the paired computer. The existing client verifies its pinned TLS certificate.
    private static async Task FindPairedServer(HttpClient client, MarketNetwork network, string server, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(4));
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(server, System.Net.Sockets.AddressFamily.InterNetwork, deadline.Token);
            foreach (var ip in addresses.Where(ip => MarketNetwork.IsPrivate(ip) && !IPAddress.IsLoopback(ip)))
            {
                if (ip.ToString() == network.ActiveAddress) continue;
                var endpoint = new Uri(MarketNetwork.ParseAddress(ip.ToString()), "/api/health");
                using var reply = await client.GetAsync(endpoint, deadline.Token);
                if (!reply.IsSuccessStatusCode) continue;
                network.RememberServer(ip.ToString(), server);
                return;
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Net.Sockets.SocketException)
        {
            // The next catalog refresh can retry after the LAN recovers.
        }
    }

    private static async Task Unavailable(HttpContext context, string message)
    {
        context.Response.StatusCode = 503;
        await context.Response.WriteAsJsonAsync(new { message }, context.RequestAborted);
    }

    public static void ConfigureLocalEndpoints(WebApplication app, MarketNetwork network)
    {
        var settings = app.MapGroup("/api/settings/network");
        settings.MapGet("", () => Results.Ok(new
        {
            network.Options.Role,
            Address = network.ActiveAddress,
            network.Options.Station,
            Addresses = network.Options.Role == "principal" ? MarketNetwork.LocalAddresses() : [],
            MarketNetwork.Port
        }));
        settings.MapPost("/role", (NetworkOptions request) =>
        {
            try { network.SetRole(request.Role); return Results.Accepted(); }
            catch (ArgumentException error) { return Results.BadRequest(new { message = error.Message }); }
        });
        settings.MapPost("/code", () =>
        {
            try { return Results.Ok(new { code = network.GeneratePairingCode() }); }
            catch (ArgumentException error) { return Results.BadRequest(new { message = error.Message }); }
        });
        settings.MapPost("/connect", async (ConnectRequest request, CancellationToken cancellationToken) =>
        {
            if (network.Options.Role != "caja") return Results.BadRequest(new { message = "Activa el modo Caja adicional." });
            try
            {
                var uri = MarketNetwork.ParseAddress(request.Address ?? "");
                var parts = (request.Code ?? "").Trim().ToUpperInvariant().Split('.');
                if (parts is not [ { Length: 64 }, { Length: 32 } ] ||
                    parts.Any(part => !part.All(Uri.IsHexDigit)))
                    return Results.BadRequest(new { message = "Copia el código completo de la PC principal." });
                using var client = MarketNetwork.CreateClient(uri, parts[0]);
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { code = parts[1] });
                using var body = new ByteArrayContent(bytes);
                body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                using var response = await client.PostAsync("/api/lan/pair", body, cancellationToken);
                if (!response.IsSuccessStatusCode) return Results.BadRequest(new { message = "Código inválido, expirado o ya utilizado." });
                var credentials = await response.Content.ReadFromJsonAsync<MarketNetwork.StationCredentials>(cancellationToken);
                if (credentials is null) return Results.BadRequest(new { message = "Respuesta de emparejamiento inválida." });
                network.SaveConnection(uri.Host, parts[0], credentials.Token, credentials.Station, credentials.ServerName);
                return Results.Ok(new { credentials.Station });
            }
            catch (ArgumentException error) { return Results.BadRequest(new { message = error.Message }); }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is HttpRequestException or TaskCanceledException)
            {
                return Results.BadRequest(new { message = "No se pudo verificar la PC principal. Revisa la dirección, la red y el código." });
            }
        });
    }
}
