using System.Text.Json;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

internal sealed record StoragePreferences(string? DatabasePath = null, BackupOptions? Backup = null, PendingStorage? Pending = null);
internal sealed record PendingStorage(string Source, string Destination, bool Restore);
internal sealed record FolderChange(string Kind, string? Path);
internal sealed record RestoreRequest(string Name, bool Confirmed);

internal sealed class StorageSettings(string path, string defaultConnection, BackupOptions? configuredBackup)
{
    private readonly object sync = new();
    private readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private StoragePreferences Read() => File.Exists(path)
        ? JsonSerializer.Deserialize<StoragePreferences>(File.ReadAllText(path), json) ?? new()
        : new();

    public string ConnectionString { get; private set; } = defaultConnection;
    public string? StartupWarning { get; private set; }
    public string DatabasePath => Path.GetFullPath(new SqliteConnectionStringBuilder(ConnectionString).DataSource);
    public BackupOptions Backup
    {
        get
        {
            var options = Read().Backup ?? configuredBackup;
            var fallback = Path.Combine(Path.GetDirectoryName(DatabasePath)!, "backups");
            return options is null ? new(fallback, null) : options with
            {
                Folder = string.IsNullOrWhiteSpace(options.Folder) ? fallback : Path.GetFullPath(options.Folder),
                IntervalHours = Math.Clamp(options.IntervalHours, 1, 8760),
                KeepLast = Math.Clamp(options.KeepLast, 1, 1000)
            };
        }
    }

    public PendingStorage? Pending => Read().Pending;

    public async Task InitializeAsync()
    {
        var settings = Read();
        if (settings.DatabasePath is { } active)
        {
            if (!File.Exists(active))
                throw new InvalidDataException("No se encontró la base de datos configurada. Conecta su unidad antes de iniciar.");
            ConnectionString = SqliteDailyBackup.ConnectionFor(active);
        }

        if (settings.Pending is not { } pending) return;
        var candidateCreated = false;
        try
        {
            CheckFolder(Path.GetDirectoryName(pending.Destination)!, databaseFolder: true);
            if (pending.Restore)
            {
                var safety = Path.Combine(Path.GetDirectoryName(DatabasePath)!, $"antes-de-restaurar-{Guid.NewGuid():N}.db");
                SqliteDailyBackup.CopyVerified(ConnectionString, safety);
            }
            SqliteDailyBackup.CopyVerified(
                pending.Restore ? SqliteDailyBackup.ConnectionFor(pending.Source) : ConnectionString,
                pending.Destination);
            candidateCreated = true;
            var candidateConnection = new SqliteConnectionStringBuilder
            {
                DataSource = pending.Destination,
                Pooling = false
            };
            var options = new DbContextOptionsBuilder<MiniMarketDbContext>()
                .UseSqlite(candidateConnection.ConnectionString).Options;
            await using (var candidate = new MiniMarketDbContext(options))
            {
                await SqliteSchemaUpgrade.ApplyAsync(candidate);
                await candidate.Products.AsNoTracking().Take(1).ToListAsync();
                await candidate.Sales.AsNoTracking().Include(sale => sale.Items).Take(1).ToListAsync();
                await candidate.Expenses.AsNoTracking().Take(1).ToListAsync();
                await candidate.StockMovements.AsNoTracking().Take(1).ToListAsync();
            }
            Save(settings with { DatabasePath = pending.Destination, Pending = null });
            candidateCreated = false;
            ConnectionString = SqliteDailyBackup.ConnectionFor(pending.Destination);
            DeleteStagedCopy(pending);
        }
        catch (Exception error) when (error is ArgumentException or IOException or SqliteException or UnauthorizedAccessException or InvalidOperationException)
        {
            StartupWarning = "No se pudo aplicar el cambio pendiente. Sigue activa la base anterior.";
            Console.Error.WriteLine(error);
            if (candidateCreated) DeleteFile(pending.Destination);
        }
    }

    public object Change(FolderChange request)
    {
        lock (sync)
        {
            var settings = Read();
            if (request.Kind == "secondary" && string.IsNullOrWhiteSpace(request.Path))
            {
                Save(settings with { Backup = Backup with { SecondaryFolder = null } });
                return new { message = "Segunda copia desactivada." };
            }

            var folder = CheckFolder(request.Path, request.Kind == "database");
            switch (request.Kind)
            {
                case "database":
                    var destination = Path.Combine(folder, Path.GetFileName(DatabasePath));
                    if (string.Equals(destination, DatabasePath, StringComparison.OrdinalIgnoreCase))
                        return new { message = "La base ya está en esa carpeta." };
                    if (settings.Pending is not null)
                        throw new ArgumentException("Aplica o cancela primero el cambio programado.");
                    if (File.Exists(destination))
                        throw new ArgumentException("Ya existe una base con ese nombre. Selecciona otra carpeta.");
                    Save(settings with { Pending = new(DatabasePath, destination, false) });
                    break;
                case "backup":
                    if (SameFolder(folder, Backup.SecondaryFolder))
                        throw new ArgumentException("El respaldo y la segunda copia requieren carpetas distintas.");
                    Save(settings with { Backup = Backup with { Folder = folder } });
                    break;
                case "secondary":
                    if (SameFolder(folder, Backup.Folder))
                        throw new ArgumentException("El respaldo y la segunda copia requieren carpetas distintas.");
                    Save(settings with { Backup = Backup with { SecondaryFolder = folder } });
                    break;
                default:
                    throw new ArgumentException("Selecciona un tipo de carpeta válido.");
            }
            return new { message = request.Kind == "database"
                ? "Cambio de base programado. Reinicia la API para aplicar el cambio."
                : "Carpeta de respaldo actualizada. Ya puedes crear una copia." };
        }
    }

    public void ScheduleRestore(string source)
    {
        lock (sync)
        {
            var settings = Read();
            if (settings.Pending is not null)
                throw new ArgumentException("Aplica o cancela primero el cambio programado.");
            var directory = Path.GetDirectoryName(DatabasePath)!;
            var destination = Path.Combine(directory, $"minimarket-restaurado-{Guid.NewGuid():N}.db");
            var stagingDirectory = Path.Combine(Path.GetDirectoryName(path)!, "pending");
            Directory.CreateDirectory(stagingDirectory);
            var staged = Path.Combine(stagingDirectory, $"restore-{Guid.NewGuid():N}.db");
            SqliteDailyBackup.CopyVerified(SqliteDailyBackup.ConnectionFor(source), staged);
            try { Save(settings with { Pending = new(staged, destination, true) }); }
            catch
            {
                File.Delete(staged);
                throw;
            }
        }
    }

    public void CancelPending()
    {
        lock (sync)
        {
            var settings = Read();
            Save(settings with { Pending = null });
            DeleteStagedCopy(settings.Pending);
        }
    }

    private void DeleteStagedCopy(PendingStorage? pending)
    {
        if (pending is not { Restore: true }) return;
        var directory = Path.Combine(Path.GetDirectoryName(path)!, "pending");
        if (!SameFolder(directory, Path.GetDirectoryName(pending.Source))) return;
        DeleteFile(pending.Source);
    }

    private static void DeleteFile(string file)
    {
        try { File.Delete(file); }
        catch (IOException error) { Console.Error.WriteLine(error.Message); }
        catch (UnauthorizedAccessException error) { Console.Error.WriteLine(error.Message); }
    }

    private void Save(StoragePreferences settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, json));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private static bool SameFolder(string folder, string? other) =>
        other is not null && string.Equals(Path.TrimEndingDirectorySeparator(folder),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(other)), StringComparison.OrdinalIgnoreCase);

    public static string CheckFolder(string? path, bool databaseFolder)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
            throw new ArgumentException("Selecciona una carpeta existente con su ruta completa.");

        var folder = Path.GetFullPath(path);
        try
        {
            var networkPath = folder.StartsWith(@"\\", StringComparison.Ordinal);
            var drive = networkPath ? null : new DriveInfo(Path.GetPathRoot(folder)!);
            if (databaseFolder && (networkPath || drive?.DriveType == DriveType.Network ||
                folder.Split(Path.DirectorySeparatorChar).Any(part =>
                    part.Contains("OneDrive", StringComparison.OrdinalIgnoreCase) ||
                    part.Contains("Dropbox", StringComparison.OrdinalIgnoreCase) ||
                    part.Contains("Google Drive", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Mi unidad", StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException("Usa una carpeta local para SQLite. Las carpetas de red o sincronizadas pueden dañar la base; úsalas solo para respaldos.");

            var freeSpace = drive is not null ? (ulong)drive.AvailableFreeSpace : GetNetworkFreeSpace(folder);
            if (freeSpace < 10UL * 1024 * 1024)
                throw new ArgumentException("La carpeta requiere al menos 10 MB libres.");
            using var probe = new FileStream(Path.Combine(folder, $".minimarket-{Guid.NewGuid():N}"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            probe.WriteByte(0);
            return folder;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ArgumentException("No se pudo escribir en la carpeta o comprobar su espacio libre.");
        }
    }

    private static ulong GetNetworkFreeSpace(string folder)
    {
        if (OperatingSystem.IsWindows() &&
            GetDiskFreeSpaceEx(folder, out var free, out _, out _))
            return free;
        throw new IOException("No se pudo medir el espacio libre del recurso de red.");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceEx(string folder, out ulong freeBytesAvailable,
        out ulong totalBytes, out ulong totalFreeBytes);
}

