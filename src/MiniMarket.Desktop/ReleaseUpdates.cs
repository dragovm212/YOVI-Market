using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace MiniMarket.Desktop;

internal sealed class ReleaseUpdates(string dataDirectory)
{
    private const string Repository = "dragovm212/YOVI-Market";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(3) };
    private readonly string disabled = Path.Combine(dataDirectory, "updates-disabled");
    private bool busy;
    private string? ready;
    private bool closing;
    internal bool Enabled => !File.Exists(disabled);
    private static Version Current => typeof(ReleaseUpdates).Assembly.GetName().Version!;
    internal string VersionLabel => Current.ToString(3);

    private sealed record Release([property: JsonPropertyName("tag_name")] string Tag, Asset[] Assets);
    private sealed record Asset(string Name, string? Digest, long Size);
    internal void Configure(bool enabled)
    {
        if (enabled) File.Delete(disabled);
        else
        {
            File.WriteAllText(disabled, "");
            ready = null;
        }
    }

    internal async Task<string> CheckAsync(bool manual)
    {
        if (busy) return "Buscando actualizaciones…";
        busy = true;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
            request.Headers.UserAgent.ParseAdd("YOVI-Market/" + VersionLabel);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var response = await Client.SendAsync(request, timeout.Token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return "Todavía no hay una versión pública disponible.";
            response.EnsureSuccessStatusCode();
            var release = await response.Content.ReadFromJsonAsync<Release>(timeout.Token);
            if (release == null || !Version.TryParse(release.Tag.TrimStart('v'), out var latest))
                return "La última publicación no tiene una versión reconocible.";
            if (latest <= Current) return "Tienes la versión más reciente.";
            var asset = release.Assets.FirstOrDefault(a => a.Name == $"YOVI-Market-{latest}-Setup.exe")
                ?? release.Assets.FirstOrDefault(a => a.Name == "YOVI-Market-Setup.exe");
            if (asset is null || asset.Digest is not { Length: 71 } digest || !digest.StartsWith("sha256:") ||
                asset.Size is < 1 or > 500_000_000)
                return "La nueva versión aún no tiene un instalador verificable.";
            var folder = Directory.CreateDirectory(Path.Combine(dataDirectory, "updates")).FullName;
            var file = Path.Combine(folder, $"YOVI-{latest}-{digest[7..15]}.exe");
            var url = $"https://github.com/{Repository}/releases/download/{Uri.EscapeDataString(release.Tag)}/{asset.Name}";
            if (!File.Exists(file) || !Matches(file, digest))
            {
                var temp = file + ".part";
                try
                {
                    using var download = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                    download.EnsureSuccessStatusCode();
                    using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                    await using (var output = File.Create(temp))
                        await download.Content.CopyToAsync(output, limit.Token);
                    if (new FileInfo(temp).Length != asset.Size || !Matches(temp, digest))
                        return "No se pudo verificar la descarga.";
                    File.Move(temp, file, true);
                }
                finally { File.Delete(temp); }
            }
            if (!closing && (manual || Enabled))
            {
                ready = file;
                readyDigest = digest;
            }
            return $"Versión {latest} descargada. Al salir podrás instalarla.";
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return "No se pudo consultar GitHub. Intenta de nuevo cuando tengas conexión.";
        }
        finally { busy = false; }
    }

    private string? readyDigest;
    private static bool Matches(string file, string digest)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).Equals(digest[7..], StringComparison.OrdinalIgnoreCase);
    }

    internal void OnExit()
    {
        closing = true;
        if (ready == null || readyDigest == null) return;
        if (MessageBox.Show("Hay una nueva versión descargada. Cierra las demás cajas y verifica tu respaldo. ¿Abrir el instalador ahora?",
            "Actualizar YOVI Market", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            if (Matches(ready, readyDigest)) Process.Start(new ProcessStartInfo(ready) { UseShellExecute = true });
            else MessageBox.Show("La descarga cambió. Vuelve a buscar actualizaciones.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show("No se pudo iniciar el instalador. Vuelve a buscar actualizaciones.");
        }
    }
}
