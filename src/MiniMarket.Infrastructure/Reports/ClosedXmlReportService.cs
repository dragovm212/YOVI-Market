using ClosedXML.Excel;
using MiniMarket.Application.Products;
using MiniMarket.Application.Reports;
using MiniMarket.Application.Sales;
using MiniMarket.Application.Expenses;
using MiniMarket.Domain.Sales;

namespace MiniMarket.Infrastructure.Reports;

public sealed class ClosedXmlReportService(ISaleRepository sales, IProductRepository products, IExpenseRepository expenses) : IExcelReportService
{
    private const string ExcelMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public async Task<byte[]> ExportSalesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("La fecha inicial debe ser anterior o igual a la fecha final.");

        var localZone = TimeZoneInfo.Local;
        var startUtc = from.HasValue
            ? TimeZoneInfo.ConvertTimeToUtc(from.Value.ToDateTime(TimeOnly.MinValue), localZone)
            : (DateTime?)null;
        var endUtcExclusive = to.HasValue
            ? TimeZoneInfo.ConvertTimeToUtc(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), localZone)
            : (DateTime?)null;
        var reportSales = await sales.GetBetweenAsync(startUtc, endUtcExclusive, cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Ventas");
        sheet.Cell(1, 1).Value = "REPORTE DE VENTAS";
        sheet.Range(1, 1, 1, 10).Merge();
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 16;
        sheet.Cell(2, 1).Value = $"Periodo: {from?.ToString("dd/MM/yyyy") ?? "Inicio"} al {to?.ToString("dd/MM/yyyy") ?? "Hoy"}";

        var headers = new[] { "Fecha", "N.º venta", "Producto", "Código", "Cantidad", "Precio unitario", "Costo unitario", "Venta", "Utilidad bruta estimada", "Pago" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(4, index + 1).Value = headers[index];
        StyleHeader(sheet.Range(4, 1, 4, headers.Length));

        var row = 5;
        foreach (var sale in reportSales)
        foreach (var item in sale.Items)
        {
            sheet.Cell(row, 1).Value = sale.CreatedAtUtc.ToLocalTime();
            sheet.Cell(row, 2).Value = sale.Number;
            sheet.Cell(row, 3).Value = item.ProductName;
            sheet.Cell(row, 4).Value = item.ProductCode;
            sheet.Cell(row, 5).Value = item.Quantity;
            sheet.Cell(row, 6).Value = item.UnitPrice;
            sheet.Cell(row, 7).Value = item.UnitCost;
            sheet.Cell(row, 8).Value = item.LineTotal;
            sheet.Cell(row, 9).Value = item.LineTotal - item.UnitCost * item.Quantity;
            sheet.Cell(row, 10).Value = PaymentLabel(sale.PaymentMethod);
            row++;
        }

        if (row == 5) sheet.Cell(5, 1).Value = "No hay ventas en el periodo seleccionado.";
        else
        {
            sheet.Cell(row, 7).Value = "TOTALES";
            sheet.Cell(row, 8).FormulaA1 = $"SUM(H5:H{row - 1})";
            sheet.Cell(row, 9).FormulaA1 = $"SUM(I5:I{row - 1})";
            sheet.Range(row, 7, row, 9).Style.Font.Bold = true;
            sheet.Range(row, 7, row, 9).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }
        sheet.Column(1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
        sheet.Columns(6, 9).Style.NumberFormat.Format = "S/ #,##0.00";
        sheet.Range(4, 1, Math.Max(row - 1, 4), headers.Length).SetAutoFilter();
        sheet.SheetView.FreezeRows(4);
        sheet.Columns().AdjustToContents();
        return SaveWorkbook(workbook);
    }

    public async Task<byte[]> ExportInventoryAsync(CancellationToken cancellationToken = default)
    {
        var inventory = await products.GetAllAsync(cancellationToken);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Inventario");
        sheet.Cell(1, 1).Value = "INVENTARIO ACTUAL";
        sheet.Range(1, 1, 1, 7).Merge();
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 16;
        sheet.Cell(2, 1).Value = $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";
        var headers = new[] { "Producto", "Código", "Precio de venta", "Costo unitario", "Stock", "Stock mínimo", "Valor al costo" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(4, index + 1).Value = headers[index];
        StyleHeader(sheet.Range(4, 1, 4, headers.Length));

        var row = 5;
        foreach (var product in inventory)
        {
            sheet.Cell(row, 1).Value = product.Name;
            sheet.Cell(row, 2).Value = product.Code;
            sheet.Cell(row, 3).Value = product.SalePrice;
            sheet.Cell(row, 4).Value = product.PurchaseCost;
            sheet.Cell(row, 5).Value = product.Stock;
            sheet.Cell(row, 6).Value = product.MinimumStock;
            sheet.Cell(row, 7).Value = product.PurchaseCost * product.Stock;
            if (product.Stock <= product.MinimumStock) sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#fff4ce");
            row++;
        }

        if (row == 5) sheet.Cell(5, 1).Value = "No hay productos activos.";
        else
        {
            sheet.Cell(row, 6).Value = "TOTAL AL COSTO";
            sheet.Cell(row, 7).FormulaA1 = $"SUM(G5:G{row - 1})";
            sheet.Range(row, 6, row, 7).Style.Font.Bold = true;
            sheet.Range(row, 6, row, 7).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }
        sheet.Columns(3, 4).Style.NumberFormat.Format = "S/ #,##0.00";
        sheet.Column(7).Style.NumberFormat.Format = "S/ #,##0.00";
        sheet.Range(4, 1, Math.Max(row - 1, 4), headers.Length).SetAutoFilter();
        sheet.SheetView.FreezeRows(4);
        sheet.Columns().AdjustToContents();
        return SaveWorkbook(workbook);
    }

    public async Task<byte[]> ExportExpensesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("La fecha inicial debe ser anterior o igual a la fecha final.");

        var zone = TimeZoneInfo.Local;
        var startUtc = from.HasValue ? TimeZoneInfo.ConvertTimeToUtc(from.Value.ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        var endUtc = to.HasValue ? TimeZoneInfo.ConvertTimeToUtc(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone) : (DateTime?)null;
        var reportExpenses = await expenses.GetBetweenAsync(startUtc, endUtc, cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Gastos");
        sheet.Cell(1, 1).Value = "REPORTE DE GASTOS";
        sheet.Range(1, 1, 1, 6).Merge();
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 16;
        sheet.Cell(2, 1).Value = $"Periodo: {from?.ToString("dd/MM/yyyy") ?? "Inicio"} al {to?.ToString("dd/MM/yyyy") ?? "Hoy"}";
        var headers = new[] { "Fecha", "Descripción", "Categoría", "Monto", "Método de pago", "Nota" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(4, index + 1).Value = headers[index];
        StyleHeader(sheet.Range(4, 1, 4, headers.Length));

        var row = 5;
        foreach (var expense in reportExpenses)
        {
            sheet.Cell(row, 1).Value = expense.CreatedAtUtc.ToLocalTime();
            sheet.Cell(row, 2).Value = expense.Description;
            sheet.Cell(row, 3).Value = expense.Category;
            sheet.Cell(row, 4).Value = expense.Amount;
            sheet.Cell(row, 5).Value = PaymentLabel(expense.PaymentMethod);
            sheet.Cell(row, 6).Value = expense.Note;
            row++;
        }
        if (row == 5) sheet.Cell(5, 1).Value = "No hay gastos en el periodo seleccionado.";
        else
        {
            sheet.Cell(row, 3).Value = "TOTAL";
            sheet.Cell(row, 4).FormulaA1 = $"SUM(D5:D{row - 1})";
            sheet.Range(row, 3, row, 4).Style.Font.Bold = true;
            sheet.Range(row, 3, row, 4).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }
        sheet.Column(1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
        sheet.Column(4).Style.NumberFormat.Format = "S/ #,##0.00";
        sheet.Range(4, 1, Math.Max(row - 1, 4), headers.Length).SetAutoFilter();
        sheet.SheetView.FreezeRows(4);
        sheet.Columns().AdjustToContents();
        return SaveWorkbook(workbook);
    }

    private static void StyleHeader(IXLRange header)
    {
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#203754");
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        header.Worksheet.Row(header.RangeAddress.FirstAddress.RowNumber).Height = 23;
    }

    private static string PaymentLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Efectivo",
        PaymentMethod.Card => "Tarjeta",
        PaymentMethod.DigitalWallet => "Billetera digital",
        _ => "Otro"
    };

    private static byte[] SaveWorkbook(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
