using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Products;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Reports;

public sealed record LedgerRow(int Id, DateTime CreatedAtUtc, string Kind, string Reason, string? Reference,
    string? Lot, string? Operator, string? Station, decimal Change, decimal? Balance, decimal? UnitCost, decimal? Amount)
{
    public decimal? Previous => Balance - Change;
}

public sealed record LedgerPage(string Name, string? Code, bool ByWeight, decimal Stock, decimal Minimum,
    decimal Opening, decimal Inbound, decimal Outbound, decimal Closing, StockLot[] Lots,
    int Count, int Page, int Pages, List<LedgerRow> Rows, DateOnly Today);

public sealed class StockLedgerReport(MiniMarketDbContext db)
{
    private const int Size = 30;
    public async Task<LedgerPage?> ReadAsync(int productId, DateOnly? from, DateOnly? to, string? kind,
        int page, bool export, CancellationToken ct)
    {
        if (from > to || to == DateOnly.MaxValue || page is < 1 or > 1000000)
            throw new ArgumentException("Revisa el periodo o la página del kardex.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var p = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId, ct);
        if (p is null) return null;
        var all = db.StockMovements.AsNoTracking().Where(m => m.ProductId == productId);
        var selected = all;
        decimal opening = 0;
        if (from.HasValue)
        {
            var start = from.Value.ToDateTime(TimeOnly.MinValue).ToUniversalTime();
            opening = (await all.Where(m => m.CreatedAtUtc < start).OrderByDescending(m => m.Id)
                .Select(m => m.BalanceMilli).FirstOrDefaultAsync(ct) ?? 0) / 1000m;
            selected = selected.Where(m => m.CreatedAtUtc >= start);
        }
        if (to.HasValue)
        {
            var end = to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue).ToUniversalTime();
            selected = selected.Where(m => m.CreatedAtUtc < end);
        }
        // Summary covers the whole date interval, even when the detail shows only one kind of movement.
        var totals = await selected.GroupBy(m => m.QuantityChange > 0)
            .Select(g => new { Positive = g.Key, Quantity = g.Sum(m => m.QuantityChange) }).ToListAsync(ct);
        var incoming = decimal.Round(totals.Where(x => x.Positive).Sum(x => x.Quantity), 3);
        var outgoing = decimal.Round(-totals.Where(x => !x.Positive).Sum(x => x.Quantity), 3);
        selected = kind switch
        {
            null or "" or "all" => selected,
            "in" => selected.Where(m => m.QuantityChange > 0),
            "out" => selected.Where(m => m.QuantityChange < 0),
            "purchase" => selected.Where(m => m.Type == StockMovementType.Purchase ||
                m.Type == StockMovementType.Adjustment && m.Reason.StartsWith("Compra a ")),
            "sale" => selected.Where(m => m.Type == StockMovementType.Sale),
            "return" => selected.Where(m => m.Type == StockMovementType.Return || m.Type == StockMovementType.Refund),
            "waste" => selected.Where(m => m.Type == StockMovementType.Waste),
            "adjust" => selected.Where(m => m.Type == StockMovementType.Count ||
                m.Type == StockMovementType.Adjustment && !m.Reason.StartsWith("Compra a ")),
            _ => throw new ArgumentException("Elige un filtro de movimientos.")
        };
        var count = await selected.CountAsync(ct);
        if (export && count > 50000)
            throw new ArgumentException("Selecciona un periodo más corto para descargar hasta 50 000 movimientos.");
        var pages = Math.Max(1, (count + Size - 1) / Size);
        page = Math.Min(page, pages);
        var query = selected.OrderByDescending(m => m.Id).AsQueryable();
        if (!export) query = query.Skip((page - 1) * Size).Take(Size);
        var records = await (from m in query
            join s in db.Sales on m.Reference equals s.Number into matches
            from sale in matches.DefaultIfEmpty()
            orderby m.Id descending
            select new { Movement = m, SaleId = (int?)sale.Id }).ToListAsync(ct);
        var rows = records.Select(r => Row(r.Movement, r.SaleId)).ToList();
        await tx.CommitAsync(ct);
        return new(p.Name, p.Code, p.ByWeight, p.Stock, p.MinimumStock, opening, incoming, outgoing,
            opening + incoming - outgoing, p.ActiveLots(), count, page, pages, rows, DateOnly.FromDateTime(DateTime.Now));
    }

    private static LedgerRow Row(StockMovement m, int? saleId)
    {
        var label = m.Type switch {
            StockMovementType.InitialStock => "Stock inicial",
            StockMovementType.Purchase => "Compra",
            StockMovementType.Adjustment when m.Reason.StartsWith("Compra a ") => "Compra anterior",
            StockMovementType.Restock => "Recepción",
            StockMovementType.Count => "Conteo",
            StockMovementType.Sale => "Venta",
            StockMovementType.Return => "Anulación",
            StockMovementType.Refund => "Devolución",
            StockMovementType.Waste => "Merma",
            _ => "Ajuste"
        };
        var cost = m.UnitCostCents / 100m;
        var reference = m.Type is StockMovementType.Sale or StockMovementType.Return or StockMovementType.Refund && saleId.HasValue
            ? $"V-{saleId:D6}" : m.Reference;
        decimal? amount = cost.HasValue ? decimal.Round(cost.Value * Math.Abs(m.QuantityChange), 2, MidpointRounding.AwayFromZero) : null;
        if (m.Type == StockMovementType.Waste) amount = m.WasteCents / 100m;
        return new(m.Id, m.CreatedAtUtc, label, m.Reason, reference, m.LotCode, m.RecordedBy, m.Station,
            m.QuantityChange, m.BalanceMilli / 1000m, cost, amount);
    }

    public static byte[] Excel(LedgerPage data, DateOnly? from, DateOnly? to)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Kardex");
        sheet.Cell(1,1).Value = "YOVI Market · " + data.Name + " · " + (data.ByWeight ? "kg" : "unidades");
        sheet.Cell(2,1).Value = $"Periodo {from?.ToString("dd/MM/yyyy") ?? "desde el inicio"} al {to?.ToString("dd/MM/yyyy") ?? "día de hoy"} · Saldos de todo el periodo";
        var totals = new[] { ("Inicial",data.Opening), ("Entradas",data.Inbound), ("Salidas",data.Outbound), ("Final",data.Closing) };
        for (var i = 0; i < totals.Length; i++)
        {
            sheet.Cell(3, i*2+1).Value = totals[i].Item1;
            sheet.Cell(3, i*2+2).Value = totals[i].Item2;
        }
        var headers = new[] { "Fecha y hora", "Movimiento", "Referencia", "Lote", "Anterior", "Entrada", "Salida",
            "Saldo", "Costo unit. S/", "Importe S/", "Usuario", "Caja", "Motivo" };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(5,i+1).Value = headers[i];
        var index = 6;
        foreach (var row in data.Rows.AsEnumerable().Reverse())
        {
            sheet.Cell(index,1).Value = row.CreatedAtUtc.ToLocalTime();
            sheet.Cell(index,2).Value = row.Kind;
            sheet.Cell(index,3).Value = row.Reference;
            sheet.Cell(index,4).Value = row.Lot;
            if (row.Previous != null) sheet.Cell(index,5).Value = row.Previous.Value;
            sheet.Cell(index,row.Change > 0 ? 6 : 7).Value = Math.Abs(row.Change);
            if (row.Balance != null) sheet.Cell(index,8).Value = row.Balance.Value;
            if (row.UnitCost != null) sheet.Cell(index,9).Value = row.UnitCost.Value;
            if (row.Amount != null) sheet.Cell(index,10).Value = row.Amount.Value;
            sheet.Cell(index,11).Value = row.Operator;
            sheet.Cell(index,12).Value = row.Station;
            sheet.Cell(index,13).Value = row.Reason;
            index++;
        }
        sheet.Range("A1:M1").Merge().Style.Font.SetBold().Font.SetFontSize(16);
        sheet.Range("A2:M2").Merge();
        var head = sheet.Range("A5:M5");
        head.Style.Fill.BackgroundColor = XLColor.FromHtml("#13664F");
        head.Style.Font.SetFontColor(XLColor.White).Font.SetBold();
        sheet.Range(5,1,index-1,13).SetAutoFilter();
        sheet.SheetView.FreezeRows(5);
        sheet.Columns(1,13).Width = 17;
        sheet.Column(1).Width = 23;
        sheet.Column(1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm:ss";
        sheet.Column(13).Width = 42;
        sheet.Columns(9,10).Style.NumberFormat.Format = "0.00";
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }
}
