using Microsoft.Web.WebView2.Core;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MiniMarket.Desktop;

// Printing stays on the register. No remote device name or raw command stream is accepted from the LAN.
internal sealed class ReceiptPrinter
{
    private bool printing;

    internal static string SelectPrinter(string? saved, string current, IEnumerable<string> installed)
    {
        var name = string.IsNullOrWhiteSpace(saved) ? current : saved;
        var match = installed.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(match))
            throw new InvalidOperationException("No se encontró la impresora. Selecciónala en Configuración.");
        if (new[] { "PDF", "XPS", "OneNote", "Fax", "Print to File" }.Any(x => match.Contains(x, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Elige una impresora física en Configuración para imprimir sin diálogos.");
        return match;
    }

    private static bool IsPos80(string roll, string printer) =>
        roll == "80" && string.Equals(printer, "POS-80-Series", StringComparison.OrdinalIgnoreCase);

    private static bool IsEpsonT20III(string roll, string printer) =>
        roll == "80" && string.Equals(printer, "EPSON TM-T20III Receipt", StringComparison.OrdinalIgnoreCase);

    // null delegates the feed to the cutter. A number selects the fixed-feed alternative.
    internal static int? FixedMarginMm(string roll, string printer, JsonElement job)
    {
        // The Epson has its own blade position. Never inherit calibration from the POS-80.
        if (IsEpsonT20III(roll, printer)) return null;
        if (!IsPos80(roll, printer)) return 0;
        if (!job.TryGetProperty("pos80MarginMm", out var margin)) return null;
        if (margin.ValueKind != JsonValueKind.Number || !margin.TryGetInt32(out int mm) || mm is < 0 or > 20)
            throw new InvalidOperationException("Revisa el margen de corte en Configuración.");
        return mm;
    }

    // Match the actual installed queue, including when the cashier uses the Windows default.
    internal static bool UseRaster(string mode, string roll, string printer) => mode switch
    {
        "windows" => IsPos80(roll, printer) || IsEpsonT20III(roll, printer),
        "thermal" when roll is "58" or "80" => true,
        "driver" => false,
        _ => throw new InvalidOperationException("Revisa el modo de impresión y el ancho del papel en Configuración.")
    };

    internal async Task PrintAsync(CoreWebView2 browser, JsonElement job)
    {
        if (printing) throw new InvalidOperationException("Ya hay un recibo en impresión.");
        printing = true;
        try
        {
            var source = browser.Source;
            var saved = job.GetProperty("printer").GetString();
            var roll = job.GetProperty("paper").GetString();
            var height = job.GetProperty("height").GetDouble();
            if (roll is not ("58" or "80" or "sheet") || !double.IsFinite(height) || height is < 10 or > 3200)
                throw new InvalidOperationException("Tamaño de recibo no válido. Revisa el papel en Configuración.");
            var printer = await Task.Run(() => SelectPrinter(saved, new PrinterSettings().PrinterName,
                PrinterSettings.InstalledPrinters.Cast<string>()));
            if (browser.Source != source) throw new InvalidOperationException("La pantalla cambió antes de imprimir.");
            var mode = job.TryGetProperty("mode", out var preference) ? preference.GetString() : null;
            var hasRaster = job.TryGetProperty("raster", out var bits);
            // Requests from an older view used 'raster' only for explicit ESC/POS.
            if (UseRaster(mode ?? (hasRaster ? "thermal" : "windows"), roll, printer))
            {
                if (mode == "thermal" && string.IsNullOrWhiteSpace(saved))
                    throw new InvalidOperationException("Selecciona la ticketera por nombre en Configuración.");
                if (!hasRaster || !job.TryGetProperty("rows", out var rows) || !rows.TryGetInt32(out var count))
                    throw new InvalidOperationException("Falta la imagen completa del recibo. Vuelve a abrir YOVI antes de reimprimir.");
                var pixels = bits.GetBytesFromBase64();
                int dots = roll == "58" ? 384 : 576;
                int? marginMm = FixedMarginMm(roll, printer, job);
                await Task.Run(() => Send(printer, Encode(pixels, dots, count, marginMm)));
                return;
            }
            var settings = browser.Environment.CreatePrintSettings();
            settings.PrinterName = printer;
            settings.ShouldPrintHeaderAndFooter = false;
            settings.ShouldPrintBackgrounds = true;
            settings.MarginTop = settings.MarginBottom = settings.MarginLeft = settings.MarginRight = 0;
            settings.Copies = 1;
            settings.ScaleFactor = 1;
            if (roll != "sheet")
            {
                settings.MediaSize = CoreWebView2PrintMediaSize.Custom;
                settings.PageWidth = (roll == "58" ? 58d : 80d) / 25.4;
                settings.PageHeight = height / 25.4;
            }
            if (await browser.PrintAsync(settings) != CoreWebView2PrintStatus.Succeeded)
                throw new InvalidOperationException("Windows no confirmó la impresión. Revisa la cola y el papel.");
        }
        catch (Exception error) when (error is not InvalidOperationException)
        {
            throw new InvalidOperationException("No se confirmó la impresión. Revisa la cola de Windows antes de reimprimir.",error);
        }
        finally { printing = false; }
    }

    // GS v 0. Generate the commands here from a bounded, fixed-width monochrome bitmap.
    internal static byte[] Encode(byte[] pixels, int width, int rows, int? marginMm = 0)
    {
        var stride = width / 8;
        if (width is not (384 or 576) || rows is < 1 or > 30000 || pixels.Length != rows * stride)
            throw new InvalidOperationException("Imagen fuera del tamaño de la ticketera.");
        if (marginMm is < 0 or > 20)
            throw new InvalidOperationException("Margen fuera del tamaño de la ticketera.");
        // At 203 dpi the roll advances 8 dots per mm. White raster rows keep the
        // extra feed independent of firmware text line spacing and preserve the barcode.
        if (marginMm is > 0) Array.Resize(ref pixels, pixels.Length + marginMm.Value * 8 * stride);
        using var output = new MemoryStream();
        output.Write([0x1b, 0x40]);
        for (int offset = 0; offset < pixels.Length;)
        {
            // Keep each image strip below 2 KiB even at 576 dots.
            int lines = Math.Min(24, (pixels.Length - offset) / stride);
            output.Write([0x1d, 0x76, 0x30, 0, (byte)stride, 0, (byte)lines, 0]);
            output.Write(pixels, offset, lines * stride);
            offset += lines * stride;
        }
        // GS V 66 n advances to the blade plus n motion units before cutting.
        // Use one cut only. Fixed feed remains available on models that ignore this form.
        if (marginMm is null) output.Write([0x1d, 0x56, 66, 32]);
        else output.Write([0x1b, 0x64, 3, 0x1d, 0x56, 0]);
        return output.ToArray();
    }

    internal static void WriteAll(byte[] job, Func<byte[], int> write)
    {
        // A successful WritePrinter can accept fewer bytes than requested. Never replay a prefix.
        for (int offset = 0; offset < job.Length;)
        {
            var part = job[offset..Math.Min(offset + 4096, job.Length)];
            int written = write(part);
            if (written <= 0 || written > part.Length)
                throw new InvalidOperationException("Envío ESC/POS incompleto. Revisa la cola antes de reimprimir.");
            offset += written;
        }
    }

    private static void Send(string name, byte[] job)
    {
        if (!OpenPrinter(name, out var handle, IntPtr.Zero))
            throw new InvalidOperationException("Windows no pudo abrir la ticketera.");
        bool started = false;
        try
        {
            var info = new Document { Name = "YOVI Market · Recibo", Format = "RAW" };
            started = StartDocPrinter(handle, 1, ref info) != 0;
            if (!started || !StartPagePrinter(handle))
                throw new InvalidOperationException("Windows no pudo iniciar el recibo en la ticketera.");
            WriteAll(job, part => WritePrinter(handle, part, part.Length, out int count) ? count : -1);
            if (!EndPagePrinter(handle) || !EndDocPrinter(handle))
                throw new InvalidOperationException("Windows no confirmó el envío. Revisa la cola antes de reimprimir.");
            started = false;
        }
        finally
        {
            if (started) AbortPrinter(handle);
            ClosePrinter(handle);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Document { public string Name; public string? Output; public string Format; }
    private const string Spool = "winspool.drv";
    [DllImport(Spool, CharSet = CharSet.Unicode)] private static extern bool OpenPrinter(string name,out IntPtr handle,IntPtr defaults);
    [DllImport(Spool, CharSet = CharSet.Unicode)] private static extern int StartDocPrinter(IntPtr h,int level,ref Document info);
    [DllImport(Spool)] private static extern bool StartPagePrinter(IntPtr h);
    [DllImport(Spool)] private static extern bool WritePrinter(IntPtr h,byte[] buffer,int length,out int written);
    [DllImport(Spool)] private static extern bool EndPagePrinter(IntPtr h);
    [DllImport(Spool)] private static extern bool EndDocPrinter(IntPtr h);
    [DllImport(Spool)] private static extern bool AbortPrinter(IntPtr h);
    [DllImport(Spool)] private static extern bool ClosePrinter(IntPtr h);
}
