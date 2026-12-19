using ClosedXML.Excel;
using MiniMarket.Application.Products;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Products;

public sealed class ExcelProductImport(MiniMarketDbContext database, ProductService products)
{
    private static readonly string[] Headers = ["Nombre", "Código", "Precio", "Costo", "Stock", "Stock mínimo"];

    public static byte[] Template()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Productos");
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = Headers[column];
            sheet.Column(column + 1).Width = 18;
        }
        sheet.Cell(1, 7).Value = "Unidad";
        sheet.Cell(1, 8).Value = "Categoría";
        sheet.Column(7).Width = 16;
        sheet.Column(2).Style.NumberFormat.Format = "@";
        sheet.Row(1).Style.Font.Bold = true;
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public async Task<int> ImportAsync(Stream workbookStream, CancellationToken cancellationToken)
    {
        List<(int Row, CreateProductRequest Product)> rows;
        try
        {
            using (var package = new System.IO.Compression.ZipArchive(workbookStream,
                System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true))
            {
                if (package.Entries.Count > 200 || package.Entries.Sum(entry => entry.Length) > 24_000_000)
                    throw new ArgumentException("La estructura del Excel supera el límite de importación.");
            }
            workbookStream.Position = 0;
            using var workbook = new XLWorkbook(workbookStream);
            var sheet = workbook.Worksheets.First();
            if (Headers.Where((header, column) => !string.Equals(header,
                sheet.Cell(1, column + 1).GetString().Trim(), StringComparison.OrdinalIgnoreCase)).Any())
                throw new ArgumentException("Usa la plantilla de productos y conserva los encabezados.");
            rows = sheet.RowsUsed().Skip(1).Take(1001).Select(ReadRow).ToList();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or FormatException or ClosedXML.Excel.Exceptions.ClosedXMLException
            or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException or System.Xml.XmlException)
        {
            throw new ArgumentException("No se pudo leer el archivo Excel. Usa una copia de la plantilla .xlsx.", error);
        }

        if (rows.Count is 0 or > 1000)
            throw new ArgumentException("El archivo debe tener entre 1 y 1000 productos.");
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        foreach (var (row, product) in rows)
        {
            try { await products.CreateAsync(product, cancellationToken); }
            catch (Exception error) when (error is ArgumentException or MiniMarket.Application.OperationConflictException)
            {
                throw new ArgumentException($"Fila {row}: {error.Message}", error);
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return rows.Count;
    }

    private static (int Row, CreateProductRequest Product) ReadRow(IXLRow row)
    {
        var cells = Enumerable.Range(1, Headers.Length).Select(row.Cell).ToArray();
        if (cells.Any(cell => cell.HasFormula))
            throw new ArgumentException($"Fila {row.RowNumber()}: escribe valores, sin fórmulas.");
        var unit = row.Cell(7).GetString().Trim().ToLowerInvariant();
        if (row.Cell(8).HasFormula || row.Cell(7).HasFormula || unit is not ("" or "kg" or "unidad" or "und" or "und."))
            throw new ArgumentException($"Fila {row.RowNumber()}: usa kg o unidad en la séptima columna.");
        var byWeight = unit == "kg";
        var name = cells[0].GetString().Trim();
        var code = cells[1].GetString().Trim();
        if (name.Length is 0 or > 160 || code.Length > 80 ||
            !cells[2].TryGetValue<decimal>(out var price) || price < 0 ||
            !cells[3].TryGetValue<decimal>(out var cost) || cost < 0 ||
            !TryQuantity(cells[4], byWeight, out var stock) || !TryQuantity(cells[5], byWeight, out var minimum))
            throw new ArgumentException($"Fila {row.RowNumber()}: revisa el nombre, el precio, el costo y las cantidades según la unidad.");
        return (row.RowNumber(), new(name, code.Length == 0 ? null : code, price, cost, stock, minimum, byWeight, Category: row.Cell(8).GetString()));
    }

    private static bool TryQuantity(IXLCell cell, bool byWeight, out decimal quantity)
    {
        quantity = 0;
        if (!cell.TryGetValue<decimal>(out var value) || value < 0 || value > int.MaxValue ||
            value != decimal.Round(value, byWeight ? 3 : 0)) return false;
        quantity = value;
        return true;
    }
}
