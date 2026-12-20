using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace MiniMarket.API;

public interface IGeminiVault
{
    string? Read();
    void Save(string? value);
}

public sealed class GeminiClient(IGeminiVault? vault = null, HttpClient? transport = null)
{
    private const string Model = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.1-flash-lite";
    private readonly HttpClient http = transport ?? new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(35) };
    public bool CanStore => vault != null;
    private string? Saved
    {
        get
        {
            try { return vault?.Read(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { return null; }
        }
    }
    private string? ApiKey => Saved ?? Environment.GetEnvironmentVariable("YOVI_GEMINI_API_KEY")?.Trim();
    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
    public object State() => new { enabled = Enabled, saved = Saved != null, canStore = CanStore };
    public IResult Store(string? key)
    {
        if (vault == null) return Results.BadRequest(new { message = "Guarda la clave desde el programa de Windows." });
        if (key != null && (key.Length is < 16 or > 512 || !key.All(c => c > 32 && c < 127)))
            return Results.BadRequest(new { message = "Pega la clave completa de Google AI Studio sin espacios." });
        try { vault.Save(key); return Results.Ok(State()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        { return Results.BadRequest(new { message = "No se pudo guardar la clave en el perfil de Windows." }); }
    }

    public async Task<(string? Text, IResult? Error)> Generate(object[] parts, CancellationToken ct, object? config = null)
    {
        var key = ApiKey;
        if (string.IsNullOrWhiteSpace(key)) return (null, Results.BadRequest(new { message = "Abre Configuración y elige Gemini en la PC principal." }));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Model + ":generateContent");
            request.Headers.Add("x-goog-api-key", key);
            request.Content = JsonContent.Create(new { contents = new[] { new { parts } }, generationConfig = config ?? new { } });
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Google rechazó el acceso. Revisa la clave y los permisos del proyecto.",
                    HttpStatusCode.TooManyRequests => "Google indica que se alcanzó el límite de uso. Revisa la cuota o inténtalo más tarde.",
                    HttpStatusCode.BadRequest => "Google rechazó la solicitud. Revisa la clave y los datos enviados.",
                    HttpStatusCode.NotFound => "El modelo de Gemini no está disponible para tu proyecto.",
                    _ => "Google no pudo responder. Vuelve a intentarlo más tarde."
                };
                return (null, Results.Json(new { message }, statusCode: 502));
            }
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var answer = json.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(p => !p.TryGetProperty("thought", out var isThought) || isThought.ValueKind != JsonValueKind.True)
                .Select(p => p.TryGetProperty("text", out var text) ? text.GetString() : null).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            if (string.IsNullOrWhiteSpace(answer)) throw new JsonException();
            return (answer, null);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException
            or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException or ArgumentException)
        {
            return (null, Results.Json(new { message = "No se recibió una respuesta válida de Gemini. Comprueba internet y vuelve a intentar. El inventario local sigue disponible." }, statusCode: 503));
        }
    }
}

public static class GeminiEndpoints
{
    public sealed record KeyInput(string? Key, bool Remove = false);
    public static void MapGemini(this WebApplication app)
    {
        app.MapGet("/api/gemini", (GeminiClient client) => Results.Ok(client.State()));
        app.MapPost("/api/gemini/key", (KeyInput data, GeminiClient client, HttpContext ctx) =>
        {
            if (ctx.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))
                return Results.StatusCode(403);
            return client.Store(data.Remove ? null : data.Key?.Trim() ?? "");
        });
        app.MapPost("/api/gemini/test", async (GeminiClient client, CancellationToken ct) =>
        {
            var result = await client.Generate([new { text = "Responde solo OK." }], ct);
            return result.Error ?? Results.Ok(new { message = "Conexión correcta. Gemini está listo." });
        });
    }
}
