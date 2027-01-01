using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.API;

// Return one page without ever using that page to calculate the totals.
internal static class SalesHistory
{
    internal static async Task<IResult> Read(MiniMarketDbContext db, CancellationToken ct,
        DateOnly? from = null, DateOnly? to = null, int page = 1, string? q = null,
        string payment = "all", string state = "all", string? station = null)
    {
        const int size = 30;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var first = from ?? today;
        var last = to ?? today;
        var term = q?.Trim() ?? "";
        var byReceipt = term.StartsWith("V-",StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(term[2..], NumberStyles.None, CultureInfo.InvariantCulture, out _);
        if (page < 1 || first.Year < 2000 || last < first || last.Year >= 9999 ||
            term.Length > 120 || station?.Length > 24 || state is not ("all" or "valid" or "void" or "refund") ||
            payment is not ("all" or "cash" or "card" or "Yape" or "Plin" or "mixed" or "credit" or "wallet"))
            return Results.BadRequest(new { message="Revisa las fechas y los filtros del historial." });
        var start = first.ToDateTime(TimeOnly.MinValue).ToUniversalTime();
        var end = last.AddDays(1).ToDateTime(TimeOnly.MinValue).ToUniversalTime();
        var sales = db.Sales.AsNoTracking().Where(s=>s.CreatedAtUtc>=start && s.CreatedAtUtc<end);
        if(!string.IsNullOrWhiteSpace(station))
        {
            var prefix="V-"+station.Trim().ToUpperInvariant()+"-";
            sales=sales.Where(s=>s.Number.StartsWith(prefix));
        }
        if(byReceipt)
        {
            var id=int.Parse(term[2..],CultureInfo.InvariantCulture);
            sales=sales.Where(s=>s.Id==id);
        }
        else if(term.Length>0)
        {
            var lower=term.ToLowerInvariant();
            sales=sales.Where(s=>s.Number.ToLower().Contains(lower) ||
                (s.Cashier!=null && s.Cashier.ToLower().Contains(lower)) ||
                (s.Customer!=null && s.Customer.ToLower().Contains(lower)) ||
                s.Items.Any(i=>i.ProductName.ToLower().Contains(lower) ||
                    (i.PresentationName!=null && i.PresentationName.ToLower().Contains(lower)) ||
                    (i.ProductCode!=null && i.ProductCode.ToLower().Contains(lower))));
        }
        sales=payment switch {
            "cash"=>sales.Where(s=>s.Cash>0 || (int)s.PaymentMethod==1),
            "card"=>sales.Where(s=>s.Card>0 || (int)s.PaymentMethod==2),
            "Yape" or "Plin"=>sales.Where(s=>s.WalletKind==payment && s.Wallet>0),
            "wallet"=>sales.Where(s=>s.Wallet>0 || (int)s.PaymentMethod==3),
            "mixed"=>sales.Where(s=>(int)s.PaymentMethod==4),
            "credit"=>sales.Where(s=>(int)s.PaymentMethod==5),
            _=>sales
        };
        if(state=="valid") sales=sales.Where(s=>s.Cancellation==null);
        if(state=="refund") sales=sales.Where(s=>db.SaleRefunds.Any(r=>r.SaleId==s.Id));
        if(state=="void") sales=sales.Where(s=>s.Cancellation!=null);
        var summary=await sales.GroupBy(s=>s.Cancellation!=null)
            .Select(g=>new { cancelled=g.Key, count=g.Count(), amount=g.Sum(s=>s.Total) }).ToListAsync(ct);
        var total=summary.Sum(x=>x.count);
        var valid=summary.FirstOrDefault(x=>!x.cancelled);
        var pages=Math.Max(1,(int)Math.Ceiling((decimal)total/size));
        page=Math.Min(page,pages);
        var rows=await sales.OrderByDescending(s=>s.CreatedAtUtc).ThenByDescending(s=>s.Id)
            .Skip((page-1)*size).Take(size)
            .Select(s=>new {s.Id,s.Number,s.CreatedAtUtc,s.Total,s.Cash,s.Cashier,s.PaymentMethod,s.WalletKind,
                cancelled=s.Cancellation!=null, refunded=db.SaleRefunds.Any(r => r.SaleId == s.Id), quantity=s.Items.Count,
                firstItem=s.Items.OrderBy(i=>i.Id).Select(i=>i.PresentationName==null ? i.ProductName :
                    i.ProductName+" · "+i.PresentationName).FirstOrDefault()}).ToListAsync(ct);
        return Results.Ok(new {today,from=first,to=last,page,pages,total,valid=valid?.count??0,
            amount=valid?.amount??0m, cancelled=total-(valid?.count??0),rows});
    }
}
