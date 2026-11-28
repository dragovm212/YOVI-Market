using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

internal sealed class DailyBackupWorker(SqliteDailyBackup backup, ILogger<DailyBackupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            try
            {
                backup.CreateIfMissing();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudo crear el respaldo diario de SQLite.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

