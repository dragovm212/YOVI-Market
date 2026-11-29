using Microsoft.Data.Sqlite;

namespace MiniMarket.Infrastructure.Persistence;

public sealed class SqliteDailyBackup(string connectionString, BackupOptions options)
{
    private readonly object sync = new();

    public void CreateIfMissing()
    {
        lock (sync)
        {
            var directory = options.Folder;
            Directory.CreateDirectory(directory);
            var latest = List().FirstOrDefault();
            if (latest is null || DateTime.UtcNow - latest.CreatedAt >= TimeSpan.FromHours(options.IntervalHours))
                Create();
        }
    }

    public BackupFile[] List() => Directory.Exists(options.Folder)
        ? new DirectoryInfo(options.Folder).GetFiles("*.db")
            .Where(file => file.Name.StartsWith("minimarket-backup-", StringComparison.Ordinal) ||
                System.Text.RegularExpressions.Regex.IsMatch(file.Name, @"^minimarket-\d{4}-\d{2}-\d{2}\.db$"))
            .Select(file => new BackupFile(file.Name, file.LastWriteTimeUtc, file.Length))
            .OrderByDescending(file => file.CreatedAt).ToArray()
        : [];

    public BackupFile Create()
    {
        lock (sync)
        {
            var name = $"minimarket-backup-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db";
            Directory.CreateDirectory(options.Folder);
            var path = Path.Combine(options.Folder, name);
            CopyVerified(connectionString, path);
            if (!string.IsNullOrWhiteSpace(options.SecondaryFolder))
            {
                Directory.CreateDirectory(options.SecondaryFolder);
                CopyVerified(ConnectionFor(path), Path.Combine(options.SecondaryFolder, name));
            }

            foreach (var old in List().Where(file => file.Name.StartsWith("minimarket-backup-", StringComparison.Ordinal)).Skip(options.KeepLast))
                File.Delete(Path.Combine(options.Folder, old.Name));
            var file = new FileInfo(path);
            return new BackupFile(name, file.LastWriteTimeUtc, file.Length);
        }
    }

    public string Resolve(string name)
    {
        if (!List().Any(file => file.Name == name))
            throw new ArgumentException("Selecciona un respaldo de la lista.");
        return Path.Combine(options.Folder, name);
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

public sealed record BackupOptions(string Folder, string? SecondaryFolder, int IntervalHours = 24, int KeepLast = 30);
public sealed record BackupFile(string Name, DateTime CreatedAt, long Bytes);

