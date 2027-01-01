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
internal sealed record PairRequest(string Code, string? Station = null);
internal sealed record StationAction(string? Station = null, bool Confirmed = false, bool Mobile = false);
internal sealed record AddressCheck(string? Address = null);
internal sealed record ConnectRequest(string Address, string Code);

internal sealed class MarketNetwork(string directory, string appDirectory, int lanPort = MarketNetwork.Port)
{
    internal const int Port = 17837;
    internal int LanPort { get; } = lanPort;
    private const string ProtectedPrefix = "dpapi:";
    private readonly Dictionary<string, DateTimeOffset> contacts = new();
    private string? pairingStation;
    private bool pairingMobile;
    private readonly object gate = new();
    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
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
        {
            var saved = JsonSerializer.Deserialize<NetworkOptions>(File.ReadAllText(path), json) ?? new();
            if (saved.Role != "caja" || saved.Token is not { Length: > 0 } token) return saved;
            if (!token.StartsWith(ProtectedPrefix, StringComparison.Ordinal))
            {
                // Upgrade the original file atomically, retaining the same station and token.
                SaveOptions(path, saved);
                return saved;
            }
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(token[ProtectedPrefix.Length..]),
                    null, DataProtectionScope.CurrentUser);
                try { return saved with { Token = Encoding.UTF8.GetString(bytes) }; }
                finally { CryptographicOperations.ZeroMemory(bytes); }
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                // Different Windows profile. Keep the station so a new code can restore it.
                return saved with { Token = null };
            }
        }
        var marker = Path.Combine(appDirectory, "installation-role.txt");
        var role = File.Exists(marker) ? File.ReadAllText(marker).Trim() : "local";
        return new(role is "principal" or "caja" ? role : "local");
    }

    private static void SaveOptions(string path, NetworkOptions value)
    {
        if (value.Token is not { } token) { Save(path, value); return; }
        var bytes = Encoding.UTF8.GetBytes(token);
        try
        {
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            Save(path, value with { Token = ProtectedPrefix + Convert.ToBase64String(encrypted) });
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal void SetRole(string role)
    {
        if (role is not ("local" or "principal" or "caja")) throw new ArgumentException("Elige un modo válido.");
        lock (gate) if (Options.Role != role) SaveOptions(SettingsPath, new NetworkOptions(role));
    }

    internal void SaveConnection(string address, string fingerprint, string token, string station, string? serverName = null)
    {
        if (Options.Role != "caja") throw new ArgumentException("Activa el modo Caja adicional antes de emparejar.");
        lock (gate) SaveOptions(SettingsPath, new NetworkOptions("caja", address, fingerprint, token, station, serverName));
    }

    private volatile NetworkOptions? lastKnown;
    internal string? ActiveAddress => lastKnown?.Address ?? Options.Address;
    internal string? ServerName => lastKnown?.ServerName ?? Options.ServerName;

    internal void RememberServer(string address, string name)
    {
        // A verified address is useful even for Windows names that cannot be resolved via DNS.
        var validName = name.Length is >= 1 and <= 63 && name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-');
        lock (gate)
        {
            var host = validName ? name : ServerName;
            if (address == ActiveAddress && host == ServerName) return;
            var current = ReadOptions(directory, appDirectory);
            if (current.Role != "caja" || current.Token != Options.Token) return;
            var updated = current with { Address = address, ServerName = host };
            SaveOptions(SettingsPath, updated);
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

    internal StationStatus[] Stations()
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            return ReadStations().Select(s =>
            {
                DateTimeOffset? seen = contacts.TryGetValue(s.Station, out var time) ? time : null;
                return new StationStatus(s.Station, s.Revoked, seen, !s.Revoked && seen is { } last &&
                    now - last < TimeSpan.FromSeconds(30));
            }).ToArray();
        }
    }

    internal bool Revoke(string station)
    {
        lock (gate)
        {
            var stations = ReadStations();
            var index = stations.FindIndex(s => s.Station == station);
            if (index < 0) return false;
            stations[index] = new(station, "", true);
            Save(StationsPath, stations);
            contacts.Remove(station);
            if (pairingStation == station) pairingSecret = null;
            return true;
        }
    }

    internal string GeneratePairingCode(string? station = null, bool mobile = false)
    {
        if (Certificate is not { } certificate) throw new ArgumentException("Activa el modo PC principal para generar un código.");
        lock (gate)
        {
            if (station is not null && !ReadStations().Any(s => s.Station == station))
                throw new ArgumentException("La caja indicada no existe.");
            if (station != null && IsMobile(station) != mobile)
                throw new ArgumentException("El código debe corresponder al tipo de equipo.");
            pairingMobile = mobile;
            pairingStation = station;
            pairingSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            expiry = DateTimeOffset.UtcNow.AddMinutes(5);
            return certificate.GetCertHashString(HashAlgorithmName.SHA256) + "." + pairingSecret;
        }
    }

    internal static bool IsMobile(string? station) => station?.StartsWith('M') == true;

    internal StationCredentials? Pair(string code, string? expectedStation = null, bool mobile = false)
    {
        lock (gate)
        {
            if (pairingSecret is null || pairingMobile != mobile || DateTimeOffset.UtcNow >= expiry || !EqualsSecret(pairingSecret, code))
                return null;
            var stations = ReadStations();
            if (expectedStation != null && expectedStation != pairingStation) return null;
            var index = stations.FindIndex(s => s.Station == pairingStation);
            if (pairingStation != null && index < 0) return null;
            var next = stations.Count(s => IsMobile(s.Station) == mobile) + 1;
            if (index < 0 && next > 9999) throw new InvalidOperationException("Se alcanzó el límite de cajas registradas.");
            var id = pairingStation ?? (mobile ? "M" : "C") + next.ToString("D4", CultureInfo.InvariantCulture);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var entry = new StoredStation(id, HashToken(token));
            if (index < 0) stations.Add(entry);
            else stations[index] = entry;
            Save(StationsPath, stations);
            contacts.Remove(id);
            pairingSecret = null;
            pairingStation = null;
            return new(id, token, Environment.MachineName);
        }
    }

    internal string? Identify(string token)
    {
        if (token.Length != 64) return null;
        var digest = HashToken(token);
        lock (gate)
        {
            var id = ReadStations().FirstOrDefault(station => !station.Revoked && EqualsSecret(station.TokenHash, digest))?.Station;
            if (id != null) contacts[id] = DateTimeOffset.UtcNow;
            return id;
        }
    }

    internal static bool EqualsSecret(string expected, string provided) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));

    internal static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    internal Uri ParseAddress(string address)
    {
        if (!IPAddress.TryParse(address.Trim(), out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException("Escribe la dirección IPv4 de la PC principal, por ejemplo 192.168.1.20.");
        if (!IsPrivate(ip))
            throw new ArgumentException("Usa una dirección privada de la red local.");
        return new Uri($"https://{ip}:{LanPort}");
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

    private static void Save<T>(string target, T value)
    {
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, json));
            File.Move(temporary, target, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal sealed record StationStatus(string Station, bool Revoked, DateTimeOffset? LastSeen, bool Recent)
    {
        public bool Mobile => IsMobile(Station);
    }
    private sealed record StoredStation(string Station, string TokenHash, bool Revoked = false);
    internal sealed record StationCredentials(string Station, string Token, string? ServerName = null);
}

