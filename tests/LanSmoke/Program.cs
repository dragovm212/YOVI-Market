using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using MiniMarket.API;
using MiniMarket.Desktop;

var defaultQueue = ReceiptPrinter.SelectPrinter("", "POS-80-Series", ["EPSON TM-T20II Receipt", "POS-80-Series"]);
Require(ReceiptPrinter.UseRaster("windows","80",defaultQueue) &&
        ReceiptPrinter.UseRaster("windows","80","pos-80-series"), "POS-80-Series predeterminada o elegida");
Require(!ReceiptPrinter.UseRaster("windows","80","POS-80-Series PDF") &&
        !ReceiptPrinter.UseRaster("windows","80","EPSON TM-T20II Receipt") &&
        !ReceiptPrinter.UseRaster("windows","58",defaultQueue) &&
        !ReceiptPrinter.UseRaster("windows","sheet",defaultQueue) &&
        !ReceiptPrinter.UseRaster("driver","80",defaultQueue) &&
        ReceiptPrinter.UseRaster("thermal","58","Ticketera"), "No cambiar otras colas, formatos ni el controlador manual");

const string epson = "EPSON TM-T20III Receipt";
Require(ReceiptPrinter.UseRaster("windows","80",epson) &&
        ReceiptPrinter.UseRaster("windows","80",ReceiptPrinter.SelectPrinter("",epson,[defaultQueue,epson])) &&
        ReceiptPrinter.UseRaster("windows","80",epson.ToLowerInvariant()) &&
        !ReceiptPrinter.UseRaster("windows","80",epson+" PDF") &&
        !ReceiptPrinter.UseRaster("windows","58",epson) &&
        !ReceiptPrinter.UseRaster("windows","sheet",epson) &&
        !ReceiptPrinter.UseRaster("driver","80",epson), "Epson automática solo en su cola y rollo de 80 mm");

var emptyJob = JsonSerializer.SerializeToElement(new {});
var customJob = JsonSerializer.SerializeToElement(new {pos80MarginMm=16});
Require(ReceiptPrinter.FixedMarginMm("80",epson,customJob) is null &&
        ReceiptPrinter.FixedMarginMm("80",epson,emptyJob) is null,"Corte Epson independiente de POS-80-Series");
Require(ReceiptPrinter.FixedMarginMm("80",defaultQueue,emptyJob) is null &&
        ReceiptPrinter.FixedMarginMm("80","pos-80-series",customJob)==16 &&
        ReceiptPrinter.FixedMarginMm("80",defaultQueue,JsonSerializer.SerializeToElement(new {pos80MarginMm=0}))==0 &&
        ReceiptPrinter.FixedMarginMm("58",defaultQueue,customJob)==0 &&
        ReceiptPrinter.FixedMarginMm("80","Otra",customJob)==0,"Margen solo en la POS-80-Series a 80 mm");

static void CheckRaster(byte[] pixels, int width, int rows, int? extraMm=0)
{
    var encoded = ReceiptPrinter.Encode(pixels,width,rows,extraMm);
    // Reconstruct all bands independently and compare the original, including its last row.
    int expectedRows = rows + extraMm.GetValueOrDefault() * 8;
    var received = new byte[expectedRows*(width/8)];
    using var spool = new MemoryStream();
    ReceiptPrinter.WriteAll(encoded, part =>
    {
        Require(part.Length <= 4096, "Escritura acotada");
        int accepted = Math.Min(739,part.Length);
        spool.Write(part,0,accepted);
        return accepted;
    });
    var bytes = spool.ToArray();
    Require(bytes.SequenceEqual(encoded), "Continuar tras una escritura parcial sin perder ni duplicar datos");
    Require(bytes[0]==27 && bytes[1]==64, "Inicializar una sola vez");
    int offset=2, line=0;
    while (line < expectedRows)
    {
        int count = bytes[offset+6];
        Require(count is > 0 and <= 24 &&
            bytes.AsSpan(offset,8).SequenceEqual(new byte[]{29,118,48,0,(byte)(width/8),0,(byte)count,0}), "Banda ESC/POS válida");
        offset += 8;
        int size = count*(width/8);
        bytes.AsSpan(offset,size).CopyTo(received.AsSpan(line*(width/8),size));
        offset += size;
        line += count;
    }
    Require(received.AsSpan(0,pixels.Length).SequenceEqual(pixels), "No recortar ni mover el código o número");
    Require(!received.AsSpan(pixels.Length).ContainsAnyExcept((byte)0), "El margen solo contiene filas blancas");
    byte[] cut = extraMm is null ? [29,86,66,32] : [27,100,3,29,86,0];
    Require(line==expectedRows && bytes.AsSpan(offset).SequenceEqual(cut),
        "Avance y corte solo tras la última fila");
}
foreach (var (dots, rows) in new[]{(384,135),(576,928),(576,2801)})
{
    var pixels = new byte[dots/8*rows];
    new Random(152).NextBytes(pixels);
    CheckRaster(pixels,dots,rows);
    if (dots==576)
        foreach (int? mm in new int?[]{null,4,8,12,16,20}) CheckRaster(pixels,dots,rows,mm);
}
foreach (Action invalid in new Action[]{
    () => ReceiptPrinter.FixedMarginMm("80",defaultQueue,JsonSerializer.SerializeToElement(new {pos80MarginMm=40})),
    () => ReceiptPrinter.Encode(new byte[72],576,1,-1),
    () => ReceiptPrinter.Encode(new byte[72],576,1,21),
    () => ReceiptPrinter.Encode(new byte[72*300],576,928),
    () => ReceiptPrinter.Encode(new byte[72],576,30001),
    () => ReceiptPrinter.Encode(new byte[48],380,1),
    () => ReceiptPrinter.WriteAll(new byte[9000], _=>0),
    () => ReceiptPrinter.WriteAll(new byte[100], _=>101),
    () => ReceiptPrinter.WriteAll(new byte[100], _=>-1)
})
{
    bool rejected=false;
    try { invalid(); } catch(InvalidOperationException) { rejected=true; }
    Require(rejected,"Rechazar imágenes truncadas o escrituras inválidas");
}
Require(ReceiptPrinter.SelectPrinter("Ticket", "Default", ["Default","Ticket"])=="Ticket","Ticketera configurada");
Require(ReceiptPrinter.SelectPrinter("", "Default", ["Default","Ticket"])=="Default","Impresora predeterminada");
foreach (var missing in new[]{"Desconectada","Microsoft Print to PDF"})
{
    bool blocked = false;
    try { ReceiptPrinter.SelectPrinter(missing, "Default", ["Default","Microsoft Print to PDF"]); }
    catch (InvalidOperationException) { blocked=true; }
    Require(blocked,"No reenviar a otra impresora o PDF al cobrar");
}
Console.WriteLine("OK: ESC/POS 58 y 80 mm, Epson TM-T20III y POS-80-Series, corte en posición de cuchilla, márgenes de 0 a 20 mm y escrituras parciales");
if (args.SequenceEqual(new[]{"--receipts-only"})) return;
if (args.SequenceEqual(new[]{"--check-raster"}))
{
    var sample = JsonSerializer.Deserialize<JsonElement>(Console.ReadLine()!);
    var selected = ReceiptPrinter.SelectPrinter(sample.GetProperty("printer").GetString(),defaultQueue,[defaultQueue,"Ticketera",epson]);
    Require(ReceiptPrinter.UseRaster(sample.GetProperty("mode").GetString()!,sample.GetProperty("paper").GetString()!,selected),
        "La impresión directa debe coincidir con la impresora real");
    int? mm = ReceiptPrinter.FixedMarginMm(sample.GetProperty("paper").GetString()!,selected,sample);
    CheckRaster(sample.GetProperty("raster").GetBytesFromBase64(),sample.GetProperty("paper").GetString()=="58"?384:576,
        sample.GetProperty("rows").GetInt32(),mm);
    Console.WriteLine("OK: Recibo del navegador validado hasta el corte");
    return;
}
const string session = "test-only-session";
var folder = Path.Combine(Path.GetTempPath(), "minimarket-lan-" + Guid.NewGuid().ToString("N"));
var primaryFolder = Directory.CreateDirectory(Path.Combine(folder, "primary")).FullName;
var registerFolder = Directory.CreateDirectory(Path.Combine(folder, "register")).FullName;
File.WriteAllText(Path.Combine(primaryFolder, "installation-role.txt"), "principal");
File.WriteAllText(Path.Combine(registerFolder, "installation-role.txt"), "caja");
using var lanListener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
lanListener.Start();
var lanPort = ((IPEndPoint)lanListener.LocalEndpoint).Port;
lanListener.Stop();
var primary = new MarketNetwork(primaryFolder, primaryFolder, lanPort);
using var certificate = primary.LoadCertificate();
using var log = new DesktopErrorLog(folder);
var webRoot = Directory.CreateDirectory(Path.Combine(folder, "wwwroot")).FullName;
await File.WriteAllTextAsync(Path.Combine(webRoot, "register.html"), "Arqueo local");
var options = new WebApplicationOptions { ContentRootPath = folder, WebRootPath = webRoot, Args = [] };
Task<WebApplication> CreatePrimaryAsync(MarketNetwork host, System.Security.Cryptography.X509Certificates.X509Certificate2 serverCertificate) =>
    MiniMarketHost.CreateAsync(options, builder =>
{
    builder.Services.AddSingleton<IGeminiVault>(new WindowsGeminiVault(primaryFolder));
    builder.Services.AddSingleton(new HttpClient(new SimulatedGemini()));
    builder.WebHost.ConfigureKestrel(kestrel =>
    {
        kestrel.Listen(IPAddress.Loopback, 0);
        kestrel.Listen(IPAddress.Loopback, lanPort, listen => listen.UseHttps(serverCertificate));
    });
    builder.Configuration["StorageSettingsFile"] = Path.Combine(primaryFolder, "settings.json");
    builder.Configuration["ConnectionStrings:MiniMarket"] = "Data Source=" + Path.Combine(primaryFolder, "test.db");
    builder.Logging.ClearProviders();
}, app =>
{
    app.Use(async (context, next) =>
    {
        // The test-only HTTP listener exists to seed the primary database.
        if (context.Connection.LocalPort != lanPort)
        {
            if (context.Request.Headers["X-Test-Admin"] != session)
            {
                context.Response.StatusCode = 403;
                return;
            }
        }
        await next(context);
    });
    NetworkHost.Protect(app, host, session);
});
var server = await CreatePrimaryAsync(primary, certificate);
NetworkHost.ConfigureLocalEndpoints(server, primary);
await using var primaryServer = server;
await server.StartAsync();
var localAddress = new Uri(server.Urls.Single(url => url.StartsWith("http:")));
using var admin = new HttpClient { BaseAddress = localAddress };
admin.DefaultRequestHeaders.Add("X-Test-Admin", session);
admin.DefaultRequestHeaders.Host = MiniMarket.Desktop.Program.Address.Authority;
admin.DefaultRequestHeaders.Add("Cookie", MiniMarket.Desktop.Program.SessionCookie + "=" + session);
var lanAddress = primary.ParseAddress("127.0.0.1");
var fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);

async Task<MarketNetwork.StationCredentials> PairAsync()
{
    var code = primary.GeneratePairingCode().Split('.')[1];
    using var client = MarketNetwork.CreateClient(lanAddress, fingerprint);
    using var result = await client.PostAsync("/api/lan/pair", JsonBody(new { code }));
    Require(result.IsSuccessStatusCode, "Emparejamiento");
    using var duplicate = await client.PostAsync("/api/lan/pair", JsonBody(new { code }));
    Require(duplicate.StatusCode == HttpStatusCode.Forbidden, "Código de un uso");
    return (await result.Content.ReadFromJsonAsync<MarketNetwork.StationCredentials>())!;
}

using var unknown = MarketNetwork.CreateClient(lanAddress, fingerprint);
Require((await unknown.GetAsync("/api/products")).StatusCode == HttpStatusCode.Forbidden, "Acceso sin token");
using var wrongCertificate = MarketNetwork.CreateClient(lanAddress, new string('0', 64));
try
{
    await wrongCertificate.GetAsync("/api/health");
    throw new InvalidOperationException("La caja aceptó un certificado distinto.");
}
catch (HttpRequestException) { }

var first = await PairAsync();
var second = await PairAsync();
Require(first.Station != second.Station, "Identidad de caja");
using var firstClient = MarketNetwork.CreateClient(lanAddress, fingerprint);
firstClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.Token);
using var secondClient = MarketNetwork.CreateClient(lanAddress, fingerprint);
secondClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.Token);
Require((await firstClient.GetAsync("/api/settings/storage")).StatusCode == HttpStatusCode.Forbidden, "Respaldo solo en PC principal");
Require((await firstClient.GetAsync("/api/devices/printers")).StatusCode == HttpStatusCode.Forbidden, "Impresoras no se consultan por LAN");

Require((await admin.GetAsync("/api/products")).StatusCode == HttpStatusCode.Unauthorized, "Proteger antes de configurar");
var account = new { name = "Administrador", password = Guid.NewGuid().ToString("N") };
Require((await admin.PostAsJsonAsync("/api/operators", account)).IsSuccessStatusCode, "Activar cuentas");
Require((await admin.PostAsJsonAsync("/api/session/login", account)).IsSuccessStatusCode, "Acceso principal");
foreach (var terminal in new[] { firstClient, secondClient })
{
    var login = await terminal.PostAsJsonAsync("/api/session/login", account);
    Require(login.IsSuccessStatusCode, "Acceso de caja");
    terminal.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").First().Split(';')[0]);
}
Require((await firstClient.GetAsync("/api/settings/network")).StatusCode == HttpStatusCode.Forbidden &&
    (await firstClient.PostAsJsonAsync("/api/settings/network/revoke", new { station = second.Station, confirmed = true })).StatusCode == HttpStatusCode.Forbidden,
    "La red se administra únicamente en la principal");
Require((await firstClient.GetAsync("/api/v1/sales/requests/invalid")).StatusCode == HttpStatusCode.Forbidden, "Ruta de consulta estricta");
var listed = await admin.GetStringAsync("/api/settings/network");
Require(!listed.Contains(first.Token) && !listed.Contains(MarketNetwork.HashToken(first.Token)) &&
    JsonSerializer.Deserialize<JsonElement>(listed).GetProperty("stations").EnumerateArray().Count(x => x.GetProperty("recent").GetBoolean()) == 2,
    "La lista de estaciones no expone credenciales");
var sampleKey = Guid.NewGuid().ToString("N");
Require((await admin.PostAsJsonAsync("/api/gemini/key", new { key=sampleKey })).IsSuccessStatusCode,"Guardar clave protegida");
var vault = new WindowsGeminiVault(primaryFolder);
Require(vault.Read() == sampleKey && !File.ReadAllText(Path.Combine(primaryFolder,"gemini.bin")).Contains(sampleKey), "Clave protegida");
Require(!(await admin.GetStringAsync("/api/gemini")).Contains(sampleKey),"No devolver clave");
Require((await admin.PostAsJsonAsync("/api/gemini/test", new { })).IsSuccessStatusCode, "Prueba de conexión simulada");
var photo = Convert.ToBase64String(new byte[] { 255, 216, 255, 217 });
var parsed = await admin.PostAsJsonAsync("/api/inventory/read", new { photo, consent=true });
Require(parsed.IsSuccessStatusCode && (await parsed.Content.ReadAsStringAsync()).Contains("Mineral"), "Transcripción simulada");
Require((await admin.GetFromJsonAsync<JsonElement>("/api/products")).GetArrayLength()==0,"Leer no modifica el inventario");
var contextReply = await admin.PostAsJsonAsync("/api/insights/context", new { query="¿Cuántas unidades de Agua necesito reponer?", lead=3 });
Require(contextReply.IsSuccessStatusCode, "Preparar consulta desde la tienda");
var snapshot = (await contextReply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetString();
var advice = await admin.PostAsJsonAsync("/api/alerts/advice", new { consent=true });
Require(advice.IsSuccessStatusCode, "Gemini simulado para inicio del turno");
var answer = await admin.PostAsJsonAsync("/api/insights/chat", new { snapshot, consent=true });
Require(answer.IsSuccessStatusCode && (await answer.Content.ReadAsStringAsync()).Contains("reponer"),"Análisis simulado");
Require((await admin.PostAsJsonAsync("/api/gemini/key", new { remove=true })).IsSuccessStatusCode && vault.Read() == null, "Quitar clave");
var seed = await admin.PostAsJsonAsync("/api/products", new { name = "Agua", salePrice = 5, purchaseCost = 2, stock = 1 });
Require(seed.StatusCode == HttpStatusCode.Created, "Creación de producto");
var product = await seed.Content.ReadFromJsonAsync<JsonElement>();
var item = product.GetProperty("id").GetInt32();
var sale = new { items = new[] { new { productId = item, quantity = 1 } }, paymentMethod = 1, amountReceived = 10 };
var simultaneous = await Task.WhenAll(firstClient.PostAsJsonAsync("/api/sales", sale), secondClient.PostAsJsonAsync("/api/sales", sale));
Require(simultaneous.Count(response => response.StatusCode == HttpStatusCode.Created) == 1 &&
    simultaneous.Count(response => response.StatusCode == HttpStatusCode.Conflict) == 1, "Stock concurrente");
var winner = await simultaneous.Single(response => response.StatusCode == HttpStatusCode.Created).Content.ReadFromJsonAsync<JsonElement>();
Require(winner.GetProperty("number").GetString()?.StartsWith(simultaneous[0].IsSuccessStatusCode
    ? $"V-{first.Station}-" : $"V-{second.Station}-", StringComparison.Ordinal) == true, "Origen en número de venta");
var catalog = await secondClient.GetFromJsonAsync<JsonElement>("/api/products");
Require(catalog[0].GetProperty("stock").GetInt32() == 0, "La otra caja ve stock cero");

var register = new MarketNetwork(registerFolder, registerFolder, lanPort);
// Keep the production host header while testing on an isolated local TCP port.
using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
listener.Start();
var testPort = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
using var local = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{testPort}/") };
local.DefaultRequestHeaders.Host = MiniMarket.Desktop.Program.Address.Authority;
local.DefaultRequestHeaders.Add("Cookie", MiniMarket.Desktop.Program.SessionCookie + "=" + session);
await using (var unpaired = NetworkHost.CreateRegister(options, register, session, log, testPort))
{
    await unpaired.StartAsync();
    Require((await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.ServiceUnavailable,
        "Caja antes del emparejamiento");
    var issued = await admin.PostAsJsonAsync("/api/settings/network/code", new { });
    var code = (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
    using var connection = await local.PostAsync("/api/settings/network/connect", JsonBody(new { address = "127.0.0.1", code }));
    Require(connection.IsSuccessStatusCode, "Emparejamiento desde Configuración");
    await unpaired.StopAsync();
}
register = new MarketNetwork(registerFolder, registerFolder, lanPort);
Require(register.Options.Station is not null && register.Options.Fingerprint == fingerprint, "Configuración persistida");
var settingsFile = Path.Combine(registerFolder, "network.json");
var oldOptions = register.Options;
Require(!File.ReadAllText(settingsFile).Contains(oldOptions.Token!), "Credencial protegida en Windows");
File.WriteAllText(settingsFile, JsonSerializer.Serialize(oldOptions));
register = new MarketNetwork(registerFolder, registerFolder, lanPort);
Require(register.Options == oldOptions && !File.ReadAllText(settingsFile).Contains(oldOptions.Token!), "Migración de un enlace anterior");
await using var proxy = NetworkHost.CreateRegister(options, register, session, log, testPort);
await proxy.StartAsync();
Require((await local.GetAsync("/api/v1/register")).StatusCode == HttpStatusCode.Unauthorized, "El enlace requiere además iniciar sesión");
var check = await local.PostAsync("/api/settings/network/test", JsonBody(new { address = "127.0.0.1" }));
Require(check.IsSuccessStatusCode && (await check.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("station").GetString() == register.Options.Station,
    "La caja comprueba la conexión guardada sin PIN");
Require((await local.PostAsync("/api/settings/network/test", JsonBody(new { address = "no-es-ip" }))).StatusCode == HttpStatusCode.BadRequest &&
    register.ActiveAddress == "127.0.0.1", "Una IP inválida conserva el enlace anterior");
Require(await local.GetStringAsync("/register.html") == "Arqueo local", "Navegación a Caja desde la estación secundaria");
Require((await local.PostAsync("/api/session/login", JsonBody(account))).IsSuccessStatusCode, "Inicio de sesión en el proxy");
Require((await local.GetAsync("/api/products")).IsSuccessStatusCode, "Proxy de caja");
Require(!Directory.EnumerateFiles(registerFolder, "*.db").Any(), "La caja no crea SQLite");
var secondSeed = await admin.PostAsJsonAsync("/api/products", new { name = "Pan", salePrice = 5, purchaseCost = 2, stock = 1 });
Require(secondSeed.IsSuccessStatusCode, "Segundo producto");
var secondProduct = await secondSeed.Content.ReadFromJsonAsync<JsonElement>();
using var proxySale = await local.PostAsync("/api/sales", JsonBody(new
{
    items = new[] { new { productId = secondProduct.GetProperty("id").GetInt32(), quantity = 1 } },
    paymentMethod = 1,
    amountReceived = 10
}));
Require(proxySale.StatusCode == HttpStatusCode.Created, "Venta enviada a través de la caja");
var brief = await local.GetFromJsonAsync<JsonElement>("/api/alerts");
Require(brief.GetProperty("items").GetArrayLength() == 2 && brief.GetProperty("fast").GetProperty("tickets").GetInt32()==1,
    "Avisos de agotados y rotación por red");
var filtered = await local.GetFromJsonAsync<JsonElement>("/api/sales/history?q=Pan&payment=cash&station=" + register.Options.Station);
Require(filtered.GetProperty("valid").GetInt32() == 1 && filtered.GetProperty("amount").GetDecimal() == 5m,
    "Historial filtrado desde una caja emparejada");
Require((await local.GetAsync("/api/insights/order.xlsx")).StatusCode == HttpStatusCode.NotFound,
    "La caja no ofrece una ruta local al presupuesto");
Require((await firstClient.GetAsync("/api/insights/order.xlsx")).StatusCode == HttpStatusCode.Forbidden,
    "La caja no puede descargar costos de compra");
Require(register.ServerName == Environment.MachineName, "Nombre de la principal guardado");
Require((await local.PostAsync("/api/session/logout", JsonBody(new { }))).IsSuccessStatusCode, "Bloquear caja");
Require((await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.Unauthorized, "Caja sin sesión de operador");
Require((await local.PostAsync("/api/session/login", JsonBody(account))).IsSuccessStatusCode, "Inicio de sesión por LAN");
var user = await local.GetFromJsonAsync<JsonElement>("/api/session");
Require(user.GetProperty("cashier").GetBoolean() && user.GetProperty("name").GetString() == account.name, "Permisos de caja tras login");
Require((await local.PostAsync("/api/shifts/open", JsonBody(new { amount = 25 }))).IsSuccessStatusCode, "Abrir turno desde la caja");
var opened = await local.GetFromJsonAsync<JsonElement>("/api/shifts");
Require(opened.GetProperty("station").GetString() == register.Options.Station && opened.GetProperty("expected").GetDecimal() == 25,
    "El fondo corresponde solo a la caja emparejada");
Require(!user.GetProperty("owner").GetBoolean() && !(await local.GetAsync("/api/owner/today")).IsSuccessStatusCode,
    "El resumen de ganancias no se expone a una caja emparejada");
var descriptor = await local.GetFromJsonAsync<JsonElement>("/api/v1/register");
Require(descriptor.GetProperty("version").GetInt32() == 1 && descriptor.GetProperty("role").GetString() == "cashier" &&
    descriptor.GetProperty("station").GetString() == register.Options.Station && user.GetProperty("registerApi").GetInt32() == 1,
    "Versión y permisos efectivos del contrato para cajas");
Require((await local.PostAsync("/api/v1/sales", JsonBody(sale))).StatusCode == HttpStatusCode.BadRequest, "v1 exige identificador y total");
var pairedShift = opened.GetProperty("shift").GetProperty("id").GetInt32();
var drawerList = await local.GetFromJsonAsync<JsonElement>("/api/shifts?active");
Require(drawerList.GetProperty("open").GetArrayLength() == 1 &&
    drawerList.GetProperty("open")[0].GetProperty("id").GetInt32() == pairedShift, "El cajero solo ve su propio turno");
var cashIn = new { requestId = Guid.NewGuid(), shiftId = pairedShift, kind = "income", reason = "Fondo adicional", amount = 5 };
Require(!(await local.PostAsync("/api/shifts/movements", JsonBody(cashIn))).IsSuccessStatusCode, "El cajero no autoriza ingresos");
Require((await admin.PostAsJsonAsync("/api/shifts/movements", cashIn)).IsSuccessStatusCode, "Ingreso autorizado a la caja secundaria");
Require((await local.GetFromJsonAsync<JsonElement>("/api/shifts")).GetProperty("expected").GetDecimal() == 30,
    "El ingreso se refleja en la caja correcta");
var day = await admin.GetFromJsonAsync<JsonElement>("/api/owner/today");
Require(day.GetProperty("boxes").EnumerateArray().Any(b => b.GetProperty("station").GetString() == register.Options.Station &&
    b.GetProperty("expected").GetDecimal() == 30), "El dueño ve el saldo de la caja emparejada");
Require((await admin.PostAsJsonAsync("/api/shifts/movements", new { requestId = Guid.NewGuid(), shiftId = pairedShift,
    kind = "withdrawal", reason = "Retiro autorizado", amount = 5 })).IsSuccessStatusCode, "Retiro autorizado");
Console.WriteLine("OK: arqueo por estación, movimientos autorizados y privacidad de ganancias.");
var drink = await admin.PostAsJsonAsync("/api/products", new {
    name = "Agua mineral", code = "00123", stock = 6, purchaseCost = 2, salePrice = 3,
    presentations = new[] { new { name = "Pack x6", units = 6, price = 16 } }
});
Require(drink.IsSuccessStatusCode, "Registrar presentación en la principal");
var drinkId = (await drink.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
var registerProducts = await local.GetFromJsonAsync<JsonElement>("/api/products");
var shared = registerProducts.EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == drinkId);
Require(shared.GetProperty("purchaseCost").GetDecimal() == 0, "El cajero no ve el costo base");
var packId = shared.GetProperty("presentations")[0].GetProperty("id").GetInt32();
var packItems = new[] { new { productId = drinkId, quantity = 1, presentationId = packId, unitsPerPresentation = 6, price = 16 } };
var savedPack = await local.PostAsync("/api/holds", JsonBody(new { requestId = Guid.NewGuid(), items = packItems, expectedTotal = 16 }));
Require(savedPack.IsSuccessStatusCode, "Guardar una venta en espera desde la caja emparejada");
var heldPack = await savedPack.Content.ReadFromJsonAsync<JsonElement>();
var heldRef = new { id = heldPack.GetProperty("id").GetGuid(), revision = heldPack.GetProperty("revision").GetGuid() };
Require((await local.GetFromJsonAsync<JsonElement>("/api/holds")).GetArrayLength() == 1 &&
        (await admin.GetFromJsonAsync<JsonElement>("/api/holds")).GetArrayLength() == 0, "Ventas en espera por estación");
Require((await admin.PostAsJsonAsync("/api/holds/discard", heldRef)).StatusCode == HttpStatusCode.Conflict,
    "Una caja no puede descartar la espera de la otra");
Require((await local.GetFromJsonAsync<JsonElement>("/api/shifts")).GetProperty("expected").GetDecimal() == 25,
    "La pausa no mueve efectivo");
var remotePack = local.PostAsync("/api/sales", JsonBody(new {
    items = packItems, held = heldRef,
    paymentMethod = 1, amountReceived = 16, requestId = Guid.NewGuid()
}));
var localUnit = admin.PostAsJsonAsync("/api/sales", new {
    items = new[] { new { productId = drinkId, quantity = 1, price = 3 } },
    paymentMethod = 1, amountReceived = 3, requestId = Guid.NewGuid()
});
var attempts = await Task.WhenAll(remotePack, localUnit);
Require(attempts.Count(r => r.StatusCode == HttpStatusCode.Created) == 1 &&
        attempts.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1, "Pack y unidad compiten por el mismo stock");
var packSold = attempts[0].IsSuccessStatusCode;
Require((await local.GetFromJsonAsync<JsonElement>("/api/holds")).GetArrayLength() == (packSold ? 0 : 1),
    "La espera solo se cierra si se cobra en su caja");
if (!packSold)
    Require((await local.PostAsync("/api/holds/discard", JsonBody(heldRef))).IsSuccessStatusCode, "Descartar en la propia caja");
Console.WriteLine("OK: ventas en espera por caja, cobro concurrente y protección del pedido ante un conflicto.");
if (packSold)
{
    var ticket = await attempts[0].Content.ReadFromJsonAsync<JsonElement>();
    Require(ticket.GetProperty("items")[0].GetProperty("unitCost").GetDecimal() == 0, "El cajero no ve el costo del pack");
}
var remaining = await admin.GetFromJsonAsync<JsonElement>($"/api/products/{drinkId}");
Require(remaining.GetProperty("stock").GetDecimal() == (packSold ? 0 : 5), "Stock compartido en ambas cajas");
var closeAmount = packSold ? 41 : 25;
// Drop the response after commit, as when the Ethernet cable comes loose at the checkout.
var seedRecovery = await admin.PostAsJsonAsync("/api/products", new { name = "Café", salePrice = 4, purchaseCost = 2, stock = 3 });
var coffee = (await seedRecovery.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
var attemptId = Guid.NewGuid();
var lookupUrl = $"/api/v1/sales/requests/{attemptId:D}";
var coffeeSale = new { items = new[] { new { productId = coffee, quantity = 1 } }, paymentMethod = 1,
    amountReceived = 5, expectedTotal = 4, requestId = attemptId };
Require((await local.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "missing", "Consulta antes del cobro");
using (var dropped = await local.PostAsync("/api/v1/sales", JsonBody(coffeeSale)))
    Require(dropped.StatusCode == HttpStatusCode.Created, "Cobro v1");
var recovered = await local.GetFromJsonAsync<JsonElement>(lookupUrl);
var receipt = recovered.GetProperty("receipt");
Require(recovered.GetProperty("status").GetString() == "confirmed" && receipt.GetProperty("total").GetDecimal() == 4 &&
    receipt.GetProperty("items")[0].GetProperty("unitCost").GetDecimal() == 0, "Recuperación sin mostrar costos");
Require((await firstClient.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "missing",
    "Otra caja no recupera el comprobante");
var different = new { name = "Otro cajero", password = Guid.NewGuid().ToString("N") };
Require((await admin.PostAsJsonAsync("/api/operators", different)).IsSuccessStatusCode, "Segundo operador de prueba");
await VerifyOwnerMobile();
Require((await local.PostAsync("/api/session/login", JsonBody(different))).IsSuccessStatusCode &&
    (await local.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "missing" &&
    (await local.PostAsync("/api/v1/sales", JsonBody(coffeeSale))).StatusCode == HttpStatusCode.Conflict,
    "El cobro pendiente pertenece a su operador");
Require((await local.PostAsync("/api/session/login", JsonBody(account))).IsSuccessStatusCode, "Volver al cajero original");
Require((await local.PostAsync("/api/v1/sales", JsonBody(coffeeSale))).StatusCode == HttpStatusCode.OK &&
    (await admin.GetFromJsonAsync<JsonElement>($"/api/products/{coffee}")).GetProperty("stock").GetInt32() == 2 &&
    (await local.GetFromJsonAsync<JsonElement>("/api/shifts")).GetProperty("expected").GetDecimal() == closeAmount + 4,
    "Una sola salida de stock y un único cobro en efectivo");
var receiptId = receipt.GetProperty("id").GetInt32();
Require((await admin.PostAsJsonAsync($"/api/sales/{receiptId}/cancel", new { reason = "Prueba de anulación", requireOpenShift = true })).IsSuccessStatusCode &&
    (await local.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "cancelled" &&
    (await local.PostAsync("/api/v1/sales", JsonBody(coffeeSale))).StatusCode == HttpStatusCode.Conflict,
    "Una venta anulada jamás se vuelve a enviar como nueva");
Console.WriteLine("OK: contrato v1, consulta por operador y estación, un solo movimiento y anulación.");
var target = new { station = register.Options.Station };
Require((await admin.PostAsJsonAsync("/api/settings/network/revoke", target)).StatusCode == HttpStatusCode.BadRequest,
    "Revocar exige confirmación");
var unrelatedCode = primary.GeneratePairingCode(second.Station);
Require((await local.PostAsync("/api/settings/network/connect", JsonBody(new { address = "127.0.0.1", code = unrelatedCode }))).StatusCode == HttpStatusCode.BadRequest &&
    primary.Identify(register.Options.Token!) == target.station && primary.Identify(second.Token) == second.Station,
    "El código de otra estación conserva ambos enlaces intactos");
var stale = primary.GeneratePairingCode(target.station);
Require((await admin.PostAsJsonAsync("/api/settings/network/revoke", new { target.station, confirmed = true })).IsSuccessStatusCode &&
    primary.Pair(stale.Split('.')[1]) == null && (await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.ServiceUnavailable,
    "La revocación corta el acceso y los códigos previos");
Require((await firstClient.GetAsync("/api/products")).IsSuccessStatusCode &&
    new MarketNetwork(primaryFolder, primaryFolder, lanPort).Stations().Any(s => s.Station == target.station && s.Revoked),
    "Revocación persistente de una sola estación");
var fresh = await admin.PostAsJsonAsync("/api/settings/network/code", target);
var newCode = (await fresh.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
Require((await local.PostAsync("/api/settings/network/connect", JsonBody(new { address = "127.0.0.1", code = newCode }))).IsSuccessStatusCode,
    "Renovación del enlace");
var renewed = new MarketNetwork(registerFolder, registerFolder, lanPort);
Require(renewed.Options.Station == target.station && renewed.Options.Token != register.Options.Token &&
    primary.Identify(register.Options.Token!) == null && !File.ReadAllText(settingsFile).Contains(renewed.Options.Token!),
    "Misma estación con credencial nueva y protegida");
await proxy.StopAsync();
await using var replacement = NetworkHost.CreateRegister(options, renewed, session, log, testPort);
await replacement.StartAsync();
Require((await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.Unauthorized &&
    (await local.PostAsync("/api/session/login", JsonBody(account))).IsSuccessStatusCode &&
    (await local.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "cancelled",
    "La nueva vinculación exige otro inicio de sesión y recupera el historial");
Require(!Directory.EnumerateFiles(registerFolder, "*.db").Any(), "Sin SQLite en la secundaria tras la renovación");
Console.WriteLine("OK: red local, migración, prueba de IP, revocación y renovación de una caja sin perder historial.");
await server.StopAsync();
Require((await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.ServiceUnavailable, "Catálogo sin conexión");
Require((await local.PostAsync("/api/sales", JsonBody(sale))).StatusCode == HttpStatusCode.ServiceUnavailable, "Venta sin conexión");
var restarted = new MarketNetwork(primaryFolder, primaryFolder, lanPort);
using var previousCertificate = restarted.LoadCertificate();
await using var onlineAgain = await CreatePrimaryAsync(restarted, previousCertificate);
NetworkHost.ConfigureLocalEndpoints(onlineAgain, restarted);
await onlineAgain.StartAsync();
Require((await local.GetAsync("/api/products")).StatusCode == HttpStatusCode.Unauthorized,
    "Tras reiniciar la principal el enlace sigue vigente y la sesión requiere PIN");
Require((await local.PostAsync("/api/session/login", JsonBody(account))).IsSuccessStatusCode, "Reconexión sin repetir enlace");
var restoredShift = await local.GetFromJsonAsync<JsonElement>("/api/shifts");
Require(restoredShift.GetProperty("shift").GetProperty("id").GetInt32() == pairedShift &&
    restoredShift.GetProperty("expected").GetDecimal() == closeAmount, "Mismo turno y saldo tras renovar el enlace y reiniciar la principal");
Require((await local.GetFromJsonAsync<JsonElement>(lookupUrl)).GetProperty("status").GetString() == "cancelled",
    "Se mantiene el resultado de la consulta de cobro tras reiniciar la principal");
Require((await local.PostAsync("/api/shifts/close", JsonBody(new { amount = closeAmount }))).IsSuccessStatusCode, "Cierre por LAN");
Require((await local.PostAsync("/api/v1/sales", JsonBody(coffeeSale with { requestId = Guid.NewGuid() }))).StatusCode == HttpStatusCode.Conflict,
    "v1 no permite un cobro con el turno cerrado");
Console.WriteLine("OK: reconexión tras reiniciar la principal con turno abierto, mismo saldo, historial y cierre.");
await onlineAgain.StopAsync();
await replacement.StopAsync();
Console.WriteLine("OK: TLS, emparejamiento, permisos, stock concurrente, origen, proxy y caída de red.");

async Task VerifyOwnerMobile()
{
    const string route = "/api/v1/owner/today";
    const string codePath = "/api/settings/network/code";
    async Task<string> Issue()
    {
        using var response = await admin.PostAsJsonAsync(codePath, new { mobile = true });
        Require(response.IsSuccessStatusCode, "Código para celular generado por el dueño");
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }
    Require((await local.GetAsync(route)).StatusCode == HttpStatusCode.NotFound &&
        (await firstClient.GetAsync(route)).StatusCode == HttpStatusCode.Forbidden,
        "La caja adicional no accede a las ganancias");
    var otherAccount = new { name = "Otro administrador", password = Guid.NewGuid().ToString("N"), admin = true };
    Require((await admin.PostAsJsonAsync("/api/operators", otherAccount)).IsSuccessStatusCode, "Admin auxiliar");
    using var other = new HttpClient { BaseAddress = localAddress };
    other.DefaultRequestHeaders.Add("X-Test-Admin", session);
    other.DefaultRequestHeaders.Host = MiniMarket.Desktop.Program.Address.Authority;
    other.DefaultRequestHeaders.Add("Cookie", MiniMarket.Desktop.Program.SessionCookie + "=" + session);
    Require((await other.PostAsJsonAsync("/api/session/login", otherAccount)).IsSuccessStatusCode &&
        (await other.PostAsJsonAsync(codePath, new { mobile = true })).StatusCode == HttpStatusCode.Forbidden &&
        (await other.GetAsync(route)).StatusCode == HttpStatusCode.Forbidden, "Solo el dueño puede autorizar el celular");
    var secretCode = (await Issue()).Split('.')[1];
    using var mobile = MarketNetwork.CreateClient(lanAddress, fingerprint);
    Require((await mobile.PostAsync("/api/lan/pair", JsonBody(new { code = secretCode }))).StatusCode == HttpStatusCode.Forbidden,
        "Una caja no puede usar el código móvil");
    using var pairResult = await mobile.PostAsync("/api/lan/mobile-pair", JsonBody(new { code = secretCode }));
    var phone = (await pairResult.Content.ReadFromJsonAsync<MarketNetwork.StationCredentials>())!;
    Require(phone.Station.StartsWith('M') && primary.Pair(secretCode, null, true) == null, "Celular de un solo uso");
    mobile.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", phone.Token);
    Require((await mobile.GetAsync(route)).StatusCode == HttpStatusCode.Unauthorized &&
        (await mobile.PostAsJsonAsync("/api/session/login", otherAccount)).StatusCode == HttpStatusCode.Forbidden &&
        (await mobile.PostAsJsonAsync("/api/session/login", different)).StatusCode == HttpStatusCode.Forbidden, "Solo entra el dueño");
    using var login = await mobile.PostAsJsonAsync("/api/session/login", account);
    mobile.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").First().Split(';')[0]);
    var actual = await mobile.GetFromJsonAsync<JsonElement>(route);
    var control = await admin.GetFromJsonAsync<JsonElement>("/api/owner/today");
    Require(actual.GetProperty("report").GetRawText() == control.GetProperty("report").GetRawText() &&
        actual.GetProperty("estimate").GetDecimal() == control.GetProperty("estimate").GetDecimal() &&
        actual.GetProperty("expected").GetDecimal() == control.GetProperty("expected").GetDecimal(), "Mismas cifras que la principal");
    foreach (var period in new[] { "yesterday", "week", "month" })
    {
        var summary = await mobile.GetFromJsonAsync<JsonElement>("/api/v1/owner/profit?period=" + period);
        Require(summary.GetProperty("from").GetString()!.CompareTo(summary.GetProperty("to").GetString()) <= 0, "Periodo de ganancias");
    }
    Require((await mobile.PostAsJsonAsync("/api/v1/sales", coffeeSale)).StatusCode == HttpStatusCode.Forbidden &&
        (await mobile.PostAsJsonAsync("/api/owner/rate", new { percent = 80 })).StatusCode == HttpStatusCode.Forbidden &&
        (await mobile.GetAsync("/api/settings/network")).StatusCode == HttpStatusCode.Forbidden,
        "El teléfono no cobra, configura ni administra la red");
    var removal = new { station = phone.Station, confirmed = true };
    Require((await other.PostAsJsonAsync("/api/settings/network/revoke", removal)).StatusCode == HttpStatusCode.Forbidden &&
        (await admin.PostAsJsonAsync("/api/settings/network/revoke", removal)).IsSuccessStatusCode &&
        (await mobile.GetAsync(route)).StatusCode == HttpStatusCode.Forbidden, "El dueño puede retirar el acceso móvil");
    Console.WriteLine("OK: celular del dueño, resumen de la principal, acceso de solo lectura y revocación.");

    if (args is not ["--mobile", var classes]) return;
    var start = new System.Diagnostics.ProcessStartInfo("java") {
        UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
        StandardInputEncoding = new System.Text.UTF8Encoding(false),
        ArgumentList = { "-XX:ActiveProcessorCount=2", "-cp", Path.GetFullPath(classes), "pe.yovi.market.MobileTest" }
    };
    using var clientProcess = System.Diagnostics.Process.Start(start)!;
    await clientProcess.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new {
        port = lanPort, code = await Issue(), user = account.name, pin = account.password,
        cashier = different.name, cashierPin = different.password,
        expected = control.GetProperty("expected"), report = control.GetProperty("report")
    }));
    clientProcess.StandardInput.Close();
    await clientProcess.WaitForExitAsync();
    Require(clientProcess.ExitCode == 0, "Cliente Android con la API local");
}

static ByteArrayContent JsonBody<T>(T payload)
{
    var content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(payload));
    content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
    return content;
}

static void Require(bool condition, string scenario)
{
    if (!condition) throw new InvalidOperationException(scenario);
}



internal sealed class SimulatedGemini : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        if (!request.Headers.Contains("x-goog-api-key") || request.RequestUri?.Host != "generativelanguage.googleapis.com")
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        var body = await request.Content!.ReadAsStringAsync(cancel);
        string text = body.Contains("inlineData") && body.Contains("responseSchema")
            ? """[{"name":"Agua Mineral","quantity":5,"unit":"und","unitCost":1,"code":null}]"""
            : body.Contains("mínimo 5") || body.Contains("Agua") ? "Conviene reponer tres unidades." : "OK";
        return new HttpResponseMessage(HttpStatusCode.OK) {
            Content = JsonContent.Create(new { candidates=new[] { new { content=new { parts=new[] {new { text }} } } } })
        };
    }
}
