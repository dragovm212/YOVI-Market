using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace MiniMarket.Desktop;

internal sealed record NetworkOptions(string Role = "local", string? Address = null, string? Fingerprint = null,
    string? Token = null, string? Station = null, string? ServerName = null);
internal sealed record PairRequest(string Code);
internal sealed record ConnectRequest(string Address, string Code);

internal sealed class MarketNetwork(string directory, string appDirectory)
{
    internal const int Port = 17837;
    private readonly object gate = new();
    private readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    private string SettingsPath => Path.Combine(directory, "network.json");
    private string StationsPath => Path.Combine(directory, "stations.json");
    private string? pairingSecret;
    private DateTimeOffset expiry;

    internal NetworkOptions Options { get; } = ReadOptions(directory, appDirectory);
    internal X509Certificate2? Certificate { get; private set; }

    private static NetworkOptions ReadOptions(string directory, string appDirectory)
    {
        var path = Path.Combine(directory, "network.json");
        if (File.Exists(path))
            return JsonSerializer.Deserialize<NetworkOptions>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new();
        var marker = Path.Combine(appDirectory, "installation-role.txt");
        var role = File.Exists(marker) ? File.ReadAllText(marker).Trim() : "local";
        return new(role is "principal" or "caja" ? role : "local");
    }

    internal void SetRole(string role)
    {
        if (role is not ("local" or "principal" or "caja")) throw new ArgumentException("Elige un modo válido.");
        lock (gate) Save(SettingsPath, Options.Role == role ? Options : new NetworkOptions(role));
    }

    internal void SaveConnection(string address, string fingerprint, string token, string station, string? serverName = null)
    {
        if (Options.Role != "caja") throw new ArgumentException("Activa el modo Caja adicional antes de emparejar.");
        lock (gate) Save(SettingsPath, new NetworkOptions("caja", address, fingerprint, token, station, serverName));
    }

    private NetworkOptions? lastKnown;
    internal string? ActiveAddress => lastKnown?.Address ?? Options.Address;
    internal string? ServerName => lastKnown?.ServerName ?? Options.ServerName;

    internal void RememberServer(string address, string name)
    {
        if (name.Length is < 1 or > 63 || !name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-')) return;
        lock (gate)
        {
            if (address == ActiveAddress && name == ServerName) return;
            var current = ReadOptions(directory, appDirectory);
            if (current.Role != "caja" || current.Token != Options.Token) return;
            var updated = current with { Address = address, ServerName = name };
            Save(SettingsPath, updated);
            lastKnown = updated;
        }
    }

    internal X509Certificate2 LoadCertificate()
    {
        var pfx = Path.Combine(directory, "lan-server.pfx");
        if (File.Exists(pfx))
            return Certificate = X509CertificateLoader.LoadPkcs12FromFile(pfx, null);
        using var key = RSA.Create(3072);
        var request = new CertificateRequest("CN=YOVI Market LAN", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddYears(5));
        File.WriteAllBytes(pfx, created.Export(X509ContentType.Pkcs12));
        return Certificate = X509CertificateLoader.LoadPkcs12FromFile(pfx, null);
    }

    internal string GeneratePairingCode()
    {
        if (Certificate is not { } certificate) throw new ArgumentException("Activa el modo PC principal para generar un código.");
        lock (gate)
        {
            pairingSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            expiry = DateTimeOffset.UtcNow.AddMinutes(5);
            return certificate.GetCertHashString(HashAlgorithmName.SHA256) + "." + pairingSecret;
        }
    }

    internal StationCredentials? Pair(string code)
    {
        lock (gate)
        {
            if (pairingSecret is null || DateTimeOffset.UtcNow >= expiry || !EqualsSecret(pairingSecret, code))
                return null;
            var stations = ReadStations();
            var next = stations.Count + 1;
            if (next > 9999) throw new InvalidOperationException("Se alcanzó el límite de cajas registradas.");
            var id = "C" + next.ToString("D4", CultureInfo.InvariantCulture);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            stations.Add(new(id, HashToken(token)));
            Save(StationsPath, stations);
            pairingSecret = null;
            return new(id, token, Environment.MachineName);
        }
    }

    internal string? Identify(string token)
    {
        if (token.Length != 64) return null;
        var digest = HashToken(token);
        lock (gate)
            return ReadStations().FirstOrDefault(station => EqualsSecret(station.TokenHash, digest))?.Station;
    }

    internal static bool EqualsSecret(string expected, string provided) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    internal static Uri ParseAddress(string address)
    {
        if (!IPAddress.TryParse(address.Trim(), out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException("Escribe la dirección IPv4 de la PC principal, por ejemplo 192.168.1.20.");
        if (!IsPrivate(ip))
            throw new ArgumentException("Usa una dirección privada de la red local.");
        return new Uri($"https://{ip}:{Port}");
    }

    internal static bool IsPrivate(IPAddress? ip)
    {
        if (ip is null) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var bytes = ip.GetAddressBytes();
        return bytes[0] == 10 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31 ||
            bytes[0] == 192 && bytes[1] == 168;
    }

    internal static string[] LocalAddresses() => System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(adapter => adapter.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
        .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
        .Select(entry => entry.Address)
        .Where(ip => IsPrivate(ip) && !IPAddress.IsLoopback(ip))
        .Select(ip => ip.ToString()).Distinct().ToArray();

    internal static HttpClient CreateClient(Uri address, string fingerprint) => new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
            certificate is not null && DateTime.UtcNow >= certificate.NotBefore.ToUniversalTime() &&
            DateTime.UtcNow <= certificate.NotAfter.ToUniversalTime() &&
            EqualsSecret(fingerprint, certificate.GetCertHashString(HashAlgorithmName.SHA256))
    })
    {
        BaseAddress = address,
        Timeout = TimeSpan.FromSeconds(6)
    };

    private List<StoredStation> ReadStations() => File.Exists(StationsPath)
        ? JsonSerializer.Deserialize<List<StoredStation>>(File.ReadAllText(StationsPath), json) ?? []
        : [];

    private void Save<T>(string target, T value)
    {
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, json));
            File.Move(temporary, target, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private sealed record StoredStation(string Station, string TokenHash);
    internal sealed record StationCredentials(string Station, string Token, string? ServerName = null);
}

