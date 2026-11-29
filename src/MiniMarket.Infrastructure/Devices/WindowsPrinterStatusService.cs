using System.Management;
using MiniMarket.Application.Devices;

namespace MiniMarket.Infrastructure.Devices;

public sealed class WindowsPrinterStatusService : IPrinterStatusService
{
    public Task<PrinterStatusResult> GetPrintersAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows())
            return Task.FromResult(new PrinterStatusResult(false, "La consulta de impresoras está disponible en Windows.", [], false));

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, Default, WorkOffline, PrinterStatus, ExtendedPrinterStatus, DetectedErrorState FROM Win32_Printer");
            searcher.Options.Timeout = TimeSpan.FromSeconds(4);
            using var results = searcher.Get();
            var printers = new List<PrinterStatusDto>();
            foreach (ManagementObject printer in results)
            {
                using var entry = printer;
                var name = Convert.ToString(printer["Name"]) ?? "Impresora";
                var isDefault = printer["Default"] is true;
                var offline = printer["WorkOffline"] is true;
                var (state, status) = Classify(ReadCode(printer["PrinterStatus"]), offline,
                    ReadCode(printer["ExtendedPrinterStatus"]), ReadCode(printer["DetectedErrorState"]));
                printers.Add(new PrinterStatusDto(name, isDefault, state == "ready", status, state));
            }

            var message = printers.Count == 0
                ? "Windows no tiene impresoras instaladas."
                : "Estado consultado a Windows; confirma la impresora elegida en el cuadro de impresión.";
            var ordered = printers.OrderByDescending(printer => printer.IsDefault).ThenBy(printer => printer.Name).ToArray();
            return Task.FromResult(new PrinterStatusResult(true, message, ordered));
        }
        catch (Exception exception) when (exception is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return Task.FromResult(new PrinterStatusResult(true, "Windows no permitió consultar el estado de las impresoras.", [], false));
        }
    }

    private static uint ReadCode(object? value) => value is null or DBNull ? 0 : Convert.ToUInt32(value);

    private static (string State, string Label) Classify(uint status, bool offline, uint extended, uint error)
    {
        if (offline || status == 7 || extended == 7 || error == 9)
            return ("error", "Fuera de línea");
        if (extended == 8) return ("error", "En pausa");
        if (error == 4) return ("error", "Sin papel");
        if (error == 8) return ("error", "Atasco de papel");
        if (extended is 6 or 9 or 11 or 16 || error is 6 or 7 or 10 or 11 || status == 6)
            return ("error", "Error de impresión");
        if (extended == 4 || status == 4) return ("ready", "Imprimiendo");
        if ((extended == 3 || status == 3) && error is 2 or 3 or 5) return ("ready", "Lista");
        return ("unknown", "Instalada; Windows no confirma que esté lista");
    }
}
