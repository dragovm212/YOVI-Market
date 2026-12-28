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
            if (job.TryGetProperty("raster", out var bits))
            {
                if (roll == "sheet" || string.IsNullOrWhiteSpace(saved))
                    throw new InvalidOperationException("Selecciona la ticketera y el ancho de rollo para usar ESC/POS.");
                var pixels = bits.GetBytesFromBase64();
                int dots = roll == "58" ? 384 : 576;
                await Task.Run(() => Send(printer, Encode(pixels, dots)));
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
    internal static byte[] Encode(byte[] pixels, int width)
    {
        var stride = width / 8;
        if (width is not (384 or 576) || pixels.Length == 0 || pixels.Length % stride != 0 || pixels.Length / stride > 30000)
            throw new InvalidOperationException("Imagen fuera del tamaño de la ticketera.");
        using var output = new MemoryStream();
        output.Write([0x1b, 0x40]);
        for (int offset = 0; offset < pixels.Length;)
        {
            int rows = Math.Min(128, (pixels.Length - offset) / stride);
            output.Write([0x1d, 0x76, 0x30, 0, (byte)stride, 0, (byte)rows, 0]);
            output.Write(pixels, offset, rows * stride);
            offset += rows * stride;
        }
        output.Write([0x1d, 0x56, 0x41, 3]);
        return output.ToArray();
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
            if (!started || !StartPagePrinter(handle) || !WritePrinter(handle, job, job.Length, out int count) ||
                count != job.Length || !EndPagePrinter(handle) || !EndDocPrinter(handle))
                throw new InvalidOperationException("Envío ESC/POS incompleto. Comprueba la ticketera antes de reimprimir.");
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
