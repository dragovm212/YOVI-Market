using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MiniMarket.Infrastructure.Persistence;

public static class SqliteSchemaUpgrade
{
    public static async Task ApplyAsync(MiniMarketDbContext database, CancellationToken cancellationToken = default)
    {
        var connectionString = database.Database.GetConnectionString()!;
        var options = new SqliteConnectionStringBuilder(connectionString);
        if (options.Mode != SqliteOpenMode.Memory && options.DataSource != ":memory:" &&
            File.Exists(options.DataSource) &&
            (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            var hasHistory = (await database.Database.GetAppliedMigrationsAsync(cancellationToken)).Any();
            SavePreMigrationCopy(options, hasHistory ? null : database.Model, cancellationToken);
        }

        await database.Database.MigrateAsync(cancellationToken);
    }

    private static void SavePreMigrationCopy(SqliteConnectionStringBuilder options, IModel? legacyModel, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.GetFullPath(options.DataSource);
        var copyPath = path + $".pre-migration-{Guid.NewGuid():N}.db";
        var temporaryPath = copyPath + ".tmp";
        options.Mode = SqliteOpenMode.ReadOnly;
        options.Pooling = false;
        var targetOptions = new SqliteConnectionStringBuilder { DataSource = temporaryPath, Pooling = false };

        try
        {
            using (var source = new SqliteConnection(options.ConnectionString))
            using (var target = new SqliteConnection(targetOptions.ConnectionString))
            {
                source.Open();
                target.Open();
                source.BackupDatabase(target);
                using var check = target.CreateCommand();
                check.CommandText = "PRAGMA integrity_check;";
                if (!string.Equals(check.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
                    throw new InvalidDataException("SQLite no pudo verificar la copia anterior a la migración.");

                if (legacyModel is not null) ValidateLegacyColumns(target, legacyModel);
            }

            File.Move(temporaryPath, copyPath);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static void ValidateLegacyColumns(SqliteConnection database, IModel model)
    {
        foreach (var table in model.GetRelationalModel().Tables)
        {
            using var command = database.CreateCommand();
            command.CommandText = "SELECT name FROM pragma_table_info($table);";
            command.Parameters.AddWithValue("$table", table.Name);
            using var reader = command.ExecuteReader();
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read())
                columns.Add(reader.GetString(0));

            // The initial migration creates modules that are absent in older releases.
            if (columns.Count > 0 && table.Columns.Any(column => !columns.Contains(column.Name) && !Migrations.StoreV2.AddsColumn(table.Name, column.Name) &&
                !Migrations.SharedPresentations.AddsColumn(table.Name, column.Name) &&
                !Migrations.CashAndProfit.AddsColumn(table.Name, column.Name) &&
                !Migrations.StockLedger.AddsColumn(table.Name, column.Name) &&
                (table.Name, column.Name) is not (("Products", "Category") or ("Sales", "WalletKind"))))
                throw new InvalidDataException($"La tabla {table.Name} tiene un esquema incompatible. Conserva el archivo original y revisa su versión antes de actualizar.");
        }
    }
}
