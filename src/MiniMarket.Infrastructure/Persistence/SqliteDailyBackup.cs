using Microsoft.Data.Sqlite;

namespace MiniMarket.Infrastructure.Persistence;

public sealed class SqliteDailyBackup(string connectionString, Func<BackupOptions> getOptions)
{
    private readonly object sync = new();

    public SqliteDailyBackup(string connectionString, BackupOptions options) : this(connectionString, () => options) { }

    public static bool Managed(string name) => System.Text.RegularExpressions.Regex.IsMatch(name,
        @"^minimarket-backup-\d{8}-\d{9}-[a-f0-9]{32}\.db$");

    public void CreateIfMissing()
    {
        lock (sync)
        {
            var options = getOptions();
            var directory = options.Folder;
            Directory.CreateDirectory(directory);
            var latest = List(options).FirstOrDefault(file => Managed(file.Name));
            if (latest is null || DateTime.UtcNow - latest.CreatedAt >= TimeSpan.FromHours(options.IntervalHours))
                Create(options);
            else if (Managed(latest.Name) && options.SecondaryFolder is { Length: > 0 } folder &&
                     !File.Exists(Path.Combine(folder, latest.Name)))
                Mirror(options, latest.Name);
        }
    }

    public BackupFile[] List() => List(getOptions());

    private static BackupFile[] List(BackupOptions options) => Directory.Exists(options.Folder)
        ? new DirectoryInfo(options.Folder).GetFiles("*.db")
            .Where(file => file.Name.StartsWith("minimarket-backup-", StringComparison.Ordinal) ||
                System.Text.RegularExpressions.Regex.IsMatch(file.Name, @"^minimarket-\d{4}-\d{2}-\d{2}\.db$"))
            .Select(file => new BackupFile(file.Name, file.LastWriteTimeUtc, file.Length))
            .OrderByDescending(file => file.CreatedAt).ToArray()
        : [];

    public BackupFile Create()
    {
        lock (sync) return Create(getOptions());
    }

    private static void Mirror(BackupOptions options, string name)
    {
        if (string.IsNullOrWhiteSpace(options.SecondaryFolder)) return;
        Directory.CreateDirectory(options.SecondaryFolder);
        CopyVerified(ConnectionFor(Path.Combine(options.Folder, name)), Path.Combine(options.SecondaryFolder, name));
    }

    private BackupFile Create(BackupOptions options)
    {
        var name = $"minimarket-backup-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db";
        Directory.CreateDirectory(options.Folder);
        var path = Path.Combine(options.Folder, name);
        CopyVerified(connectionString, path);
        // Count only backups created by YOVI. Keep the new verified copy even after a clock adjustment.
        foreach (var old in List(options).Where(file => file.Name != name && Managed(file.Name)).Skip(Math.Max(0,options.KeepLast - 1)))
            File.Delete(Path.Combine(options.Folder, old.Name));
        try { Mirror(options, name); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or SqliteException or UnauthorizedAccessException)
        {
            throw new BackupMirrorException(ex);
        }
        var file = new FileInfo(path);
        return new BackupFile(name, file.LastWriteTimeUtc, file.Length);
    }

    public string Resolve(string name)
    {
        var options = getOptions();
        if (!List(options).Any(file => file.Name == name))
            throw new ArgumentException("Selecciona un respaldo de la lista.");
        return Path.Combine(options.Folder, name);
    }

    public void Verify(string name)
    {
        lock (sync)
        {
            var file = Resolve(name);
            var builder = new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
            using var db = new SqliteConnection(builder.ConnectionString);
            db.Open();
            using var check = db.CreateCommand();
            check.CommandText = "PRAGMA integrity_check;";
            if (!string.Equals(check.ExecuteScalar() as string,"ok",StringComparison.Ordinal))
                throw new InvalidDataException("El respaldo tiene errores de integridad.");
            check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Products','Sales','SaleItems')";
            if (Convert.ToInt64(check.ExecuteScalar()) != 3)
                throw new InvalidDataException("La base no contiene las tablas principales de YOVI.");
        }
    }

    public static string ConnectionFor(string path) => new SqliteConnectionStringBuilder { DataSource = path }.ConnectionString;

    public static void CopyVerified(string source, string destination)
    {
        var temporaryPath = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var sourceOptions = new SqliteConnectionStringBuilder(source) { Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        var destinationOptions = new SqliteConnectionStringBuilder { DataSource = temporaryPath, Pooling = false };
        try
        {
            using (var origin = new SqliteConnection(sourceOptions.ConnectionString))
            using (var target = new SqliteConnection(destinationOptions.ConnectionString))
            {
                origin.Open();
                target.Open();
                origin.BackupDatabase(target);
                using var check = target.CreateCommand();
                check.CommandText = "PRAGMA integrity_check;";
                if (!string.Equals(check.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
                    throw new InvalidDataException("SQLite no pudo verificar la integridad del respaldo.");
            }

            File.Move(temporaryPath, destination);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}

public sealed class BackupMirrorException(Exception cause) : IOException("Se guardó la copia principal. Falló la segunda copia. Se reintentará copiar el último respaldo en la siguiente revisión.", cause);

public sealed record BackupOptions(string Folder, string? SecondaryFolder, int IntervalHours = 24, int KeepLast = 30);
public sealed record BackupFile(string Name, DateTime CreatedAt, long Bytes);

