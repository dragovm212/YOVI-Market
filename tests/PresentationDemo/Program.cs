using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using MiniMarket.API;

// One temporary database per run. The desktop, its vault and the real printer are never started.
var directory = Directory.CreateTempSubdirectory("yovi-demo-").FullName;
var web = Path.GetFullPath("src/MiniMarket.API/wwwroot");
if (!File.Exists(Path.Combine(web, "pos.html"))) throw new DirectoryNotFoundException(web);
Environment.SetEnvironmentVariable("YOVI_GEMINI_API_KEY", null);
await using var app = await MiniMarketHost.CreateAsync(new WebApplicationOptions
{
    ContentRootPath = directory, WebRootPath = web, Args = []
}, builder =>
{
    builder.Configuration["StorageSettingsFile"] = Path.Combine(directory, "settings.json");
    builder.Configuration["ConnectionStrings:MiniMarket"] = "Data Source=" + Path.Combine(directory, "demo.db");
    builder.Configuration["BackupOptions:Folder"] = Path.Combine(directory, "backups");
    builder.Configuration["BackupOptions:SecondaryFolder"] = "";
    builder.Logging.ClearProviders();
    builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
});
await app.StartAsync();
try
{
    var url = app.Urls.Single();
    using var client = new HttpClient { BaseAddress = new Uri(url) };
    var user = new { name = "Demo", password = RandomNumberGenerator.GetInt32(100000, 1000000).ToString() };
    (await client.PostAsJsonAsync("/api/operators",user)).EnsureSuccessStatusCode();
    (await client.PostAsJsonAsync("/api/session/login",user)).EnsureSuccessStatusCode();
    var created = await client.PostAsJsonAsync("/api/products",new
    {
        name = "Agua mineral 600 ml", category = "Bebidas", code = "00123",
        stock = 10, minimumStock = 1, salePrice = 3, purchaseCost = 2,
        presentations = new[] { new { name = "Helada", units = 1, price = 3.50m },
                                new { name = "Pack x6", units = 6, price = 16m } }
    });
    var product = await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
    (await client.PostAsJsonAsync("/api/shifts/open", new { amount = 0 })).EnsureSuccessStatusCode();
    (await client.PostAsJsonAsync("/api/suppliers", new { name = "Distribuidora del Sur" })).EnsureSuccessStatusCode();
    (await client.PostAsJsonAsync("/api/products", new
    {
        name = "Arroz extra", code = "777", stock = 20, byWeight = true, salePrice = 4, purchaseCost = 2
    })).EnsureSuccessStatusCode();
    (await client.PostAsJsonAsync("/api/combos", new {
        name = "Dúo de agua y arroz", price = 4.50m, confirmed = true, parts = new[] {
            new { productId = product.GetProperty("id").GetInt32(), quantity = 1m },
            new { productId = 2, quantity = 0.5m }
        }
    })).EnsureSuccessStatusCode();
    (await client.GetAsync("/api/alerts?welcome=true")).EnsureSuccessStatusCode();
    (await client.GetAsync("/combos.html")).EnsureSuccessStatusCode();
    var page = await client.GetStringAsync("/pos.html");
    if (!page.Contains("presentationPicker") || !page.Contains("holdPicker") ||
        product.GetProperty("presentations").GetArrayLength() != 2)
        throw new InvalidOperationException("Faltan las presentaciones en la prueba.");
    (await client.GetAsync("/api/holds")).EnsureSuccessStatusCode();
    (await client.GetAsync("/api/owner/today")).EnsureSuccessStatusCode();
    (await client.GetAsync("/api/shifts")).EnsureSuccessStatusCode();
    (await client.GetAsync("/api/purchases?paged=true")).EnsureSuccessStatusCode();
    (await client.GetAsync("/kardex.html")).EnsureSuccessStatusCode();
    var ledger = await client.GetFromJsonAsync<JsonElement>("/api/inventory/kardex?productId=" + product.GetProperty("id").GetInt32());
    if (ledger.GetProperty("closing").GetDecimal() != 10)
        throw new InvalidOperationException("Revisa el saldo inicial del kardex de prueba.");
    if (args.Contains("-Comprobar"))
    {
        Console.WriteLine("OK: base aislada, acceso, turno, tres presentaciones, ventas en espera, caja, resumen, compras, kardex, combos y bienvenida.");
        return;
    }
    Console.WriteLine("YOVI | PRUEBA LOCAL. Usa solo datos ficticios.");
    Console.WriteLine($"Usuario Demo    PIN temporal {user.password}");
    Console.WriteLine("Escribe 00123 y pulsa Enter. Elige Normal, Helada o Pack x6.");
    Console.WriteLine("F4 guarda la venta. Con el carrito vacío, F4 muestra las ventas en espera.");
    Console.WriteLine("F6 permite ingresar efectivo. F8 coloca el monto exacto.");
    Console.WriteLine("Caja permite ingresar y retirar efectivo. En Resumen puedes editar el porcentaje.");
    Console.WriteLine("En Inventario > Compras, prueba con Distribuidora del Sur, agua (00123) y arroz (777).");
    Console.WriteLine("Pulsa el nombre del producto en el historial para abrir su kardex.");
    Console.WriteLine("En Vender busca Duo, vende dos combos por S/ 9 y usa Ventas > Devolver para devolver una botella.");
    Console.WriteLine(url + "/pos.html");
    Process.Start(new ProcessStartInfo(url + "/pos.html") { UseShellExecute = true });
    Console.WriteLine("Al terminar, cierra la pestaña y pulsa Enter aquí para apagar la prueba.");
    Console.ReadLine();
}
finally { await app.StopAsync(); }
