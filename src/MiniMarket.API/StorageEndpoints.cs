using System.Diagnostics;
using System.Net;
using System.Text;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

internal static class StorageEndpoints
{
    public static void MapStorageEndpoints(this WebApplication app)
    {
        var endpoints = app.MapGroup("/api/settings/storage");
        endpoints.AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;
            var address = context.HttpContext.Connection.RemoteIpAddress;
            var host = request.Host.Host.Trim('[', ']');
            var localHost = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                (IPAddress.TryParse(host, out var hostAddress) && IPAddress.IsLoopback(hostAddress));
            if (address is null || !IPAddress.IsLoopback(address) || !localHost)
                return Results.StatusCode(403);
            if (!HttpMethods.IsGet(request.Method) &&
                (!request.HasJsonContentType() ||
                 (request.Headers.TryGetValue("Origin", out var origin) &&
                  !string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))))
                return Results.StatusCode(403);
            return await next(context);
        });

        endpoints.MapGet("", (StorageSettings storage, SqliteDailyBackup backup) => Results.Ok(new
        {
            storage.DatabasePath,
            BackupDirectory = storage.Backup.Folder,
            SecondaryDirectory = storage.Backup.SecondaryFolder,
            storage.Pending,
            storage.StartupWarning,
            Backups = backup.List()
        }));
        endpoints.MapPost("/pick", async (FolderChange request, CancellationToken cancellationToken) =>
        {
            if (!OperatingSystem.IsWindows() || !Environment.UserInteractive)
                return Results.BadRequest(new { message = "El selector requiere una sesión interactiva de Windows." });
            return Results.Ok(new { path = await PickWindowsFolderAsync(cancellationToken) });
        });
        endpoints.MapPost("/folder", (FolderChange request, StorageSettings storage) => Results.Ok(storage.Change(request)));
        endpoints.MapPost("/backup", (FolderChange request, SqliteDailyBackup backup) => Results.Ok(backup.Create()));
        endpoints.MapPost("/restore", (RestoreRequest request, StorageSettings storage, SqliteDailyBackup backup) =>
        {
            if (!request.Confirmed)
                return Results.BadRequest(new { message = "Confirma la restauración antes de continuar." });
            storage.ScheduleRestore(backup.Resolve(request.Name));
            return Results.Accepted(value: new { message = "Restauración programada. Detén y vuelve a ejecutar la API para aplicarla." });
        });
        endpoints.MapPost("/cancel", (FolderChange request, StorageSettings storage) =>
        {
            storage.CancelPending();
            return Results.NoContent();
        });
    }

    private static async Task<string?> PickWindowsFolderAsync(CancellationToken cancellationToken)
    {
        var executable = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-STA", "-Command",
            """
            [Console]::OutputEncoding = [Text.Encoding]::UTF8
            Add-Type -AssemblyName System.Windows.Forms
            $owner = New-Object Windows.Forms.Form
            $owner.TopMost = $true
            $owner.ShowInTaskbar = $false
            $owner.Opacity = 0
            $owner.Show()
            try {
                $dialog = New-Object Windows.Forms.FolderBrowserDialog
                $dialog.Description = 'Selecciona una carpeta de MiniMarket'
                if ($dialog.ShowDialog($owner) -eq 'OK') { [Console]::WriteLine($dialog.SelectedPath) }
                $dialog.Dispose()
            } finally { $owner.Dispose() }
            """ })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("No se pudo iniciar el selector de Windows.");
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0)
                throw new ArgumentException("Windows no pudo abrir el selector de carpetas.");
            return string.IsNullOrWhiteSpace(output) ? null : output.TrimEnd('\r', '\n');
        }
        finally
        {
            if (!process.HasExited) process.Kill();
        }
    }
}
