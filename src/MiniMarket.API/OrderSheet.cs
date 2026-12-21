using ClosedXML.Excel;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

public static partial class Insights
{
    private static async Task<IResult> OrderSheet(MiniMarketDbContext db, GeminiClient gemini, int? lead, CancellationToken ct)
    {
        int days = Math.Clamp(lead ?? 3, 1, 60);
        var report = await Calculate(db, gemini, days, ct);
        var orders = report.Plans.Where(p => p.Order > 0)
            .OrderBy(p => p.LastSupplier is null).ThenBy(p => p.LastSupplier).ThenBy(p => p.Name).ToList();
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Lista de compras");
        sheet.ShowGridLines = false;
        sheet.Style.Font.FontName = "Calibri";
        sheet.Style.Font.FontSize = 11;
        var ink = XLColor.FromHtml("#193745");
        var accent = XLColor.FromHtml("#09745D");
        sheet.Range("A1:J1").Merge().Value = $"YOVI Market   /   Lista de compras     ·     {DateTime.Now:dd/MM/yyyy HH:mm}";
        sheet.Range("A1:J1").Style.Fill.BackgroundColor = ink;
        sheet.Range("A1:J1").Style.Font.SetFontSize(16).Font.SetBold().Font.SetFontColor(XLColor.White);
        sheet.Row(1).Height = 34;
        int missing = orders.Count(p => p.PurchaseCost <= 0);
        sheet.Range("A2:J2").Merge().Value = $"Entrega en {days} días   ·   {orders.Count} productos por pedir   ·   {missing} sin costo registrado. Confirma precios, fechas y cantidades antes de comprar.";
        sheet.Row(2).Height = 23;
        string[] headers = ["Último proveedor", "Código", "Producto", "Unidad", "Stock", "Mínimo", "Pedir", "Costo (S/)", "Importe (S/)", "Vencimiento en stock"];
        int[] widths = [27, 18, 39, 10, 11, 11, 12, 14, 16, 23];
        for (int i = 0; i < headers.Length; i++)
        {
            sheet.Cell(4, i+1).Value = headers[i];
            sheet.Column(i+1).Width = widths[i];
        }
        sheet.Range("A4:J4").Style.Fill.BackgroundColor = accent;
        sheet.Range("A4:J4").Style.Font.SetBold().Font.SetFontColor(XLColor.White);
        sheet.Row(4).Height = 24;
        sheet.SheetView.FreezeRows(4);
        int row = 4;
        foreach (var p in orders)
        {
            ct.ThrowIfCancellationRequested();
            row++;
            if (row % 2 == 1) sheet.Range(row,1,row,10).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF5F6");
            sheet.Cell(row,1).Value = p.LastSupplier ?? "Por definir";
            sheet.Cell(row,2).Value = p.Code ?? "";
            sheet.Cell(row,3).Value = p.Name;
            sheet.Cell(row,4).Value = p.ByWeight ? "kg" : "und";
            sheet.Cell(row,5).Value = p.Stock;
            sheet.Cell(row,6).Value = p.MinimumStock;
            sheet.Cell(row,7).Value = p.Order;
            sheet.Cell(row,7).Style.Font.SetBold().Font.SetFontColor(accent);
            sheet.Range(row,5,row,7).Style.NumberFormat.Format = p.ByWeight ? "0.000" : "0";
            if (p.PurchaseCost > 0) sheet.Cell(row,8).Value = p.PurchaseCost;
            else sheet.Cell(row,8).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFEDC2");
            sheet.Cell(row,9).FormulaA1 = $"IF(H{row}>0,ROUND(G{row}*H{row},2),\"\" )";
            if (p.Stock > 0 && p.ExpiresOn is { } date)
            {
                sheet.Cell(row,10).Value = date.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(row,10).Style.DateFormat.Format = "dd/mm/yyyy";
                if (p.ExpiresIn <= 14) sheet.Cell(row,10).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFEDC2");
            }
        }
        if (row > 4)
        {
            sheet.Range(4,1,row,10).SetAutoFilter();
            sheet.Range(5,1,row,3).Style.Alignment.WrapText = true;
            sheet.Rows(5,row).Height = 32;
            sheet.Cell(row+1,9).FormulaA1 = $"IF(COUNT(I5:I{row})>0,SUM(I5:I{row}),\"\" )";
        }
        sheet.Range(row+1,1,row+1,8).Merge().Value = "Estimado en soles · solo productos con costo registrado";
        sheet.Range(row+1,1,row+1,10).Style.Fill.BackgroundColor = ink;
        sheet.Range(row+1,1,row+1,10).Style.Font.SetBold().Font.SetFontColor(XLColor.White);
        sheet.Range(5,8,row+1,9).Style.NumberFormat.Format = "#,##0.00";
        sheet.Row(row+1).Height = 25;
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1,0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1,4);
        using var stream = new MemoryStream();
        book.SaveAs(stream, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        return Results.File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"YOVI-compras-{DateTime.Now:yyyy-MM-dd}.xlsx");
    }
}
