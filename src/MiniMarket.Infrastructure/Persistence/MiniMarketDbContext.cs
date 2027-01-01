using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;
using MiniMarket.Domain.Expenses;
using System.Text.Json;

namespace MiniMarket.Infrastructure.Persistence;

public sealed class MiniMarketDbContext(DbContextOptions<MiniMarketDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Combo> Combos => Set<Combo>();
    public DbSet<SaleRefund> SaleRefunds => Set<SaleRefund>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<HeldSale> HeldSales => Set<HeldSale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<CashClosing> CashClosings => Set<CashClosing>();
    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public string? OperatorName { get; set; }
    public string? StationCode { get; set; }
    public DbSet<PurchaseReceipt> PurchaseReceipts => Set<PurchaseReceipt>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PriceChange> PriceChanges => Set<PriceChange>();
    public DbSet<CollectionPayment> Collections => Set<CollectionPayment>();
    public DbSet<OperatorAccount> Operators => Set<OperatorAccount>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<ProfitRate> ProfitRates => Set<ProfitRate>();
    public DbSet<RegisterShift> Shifts => Set<RegisterShift>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<Product>().Where(e => e.State == EntityState.Modified).ToList())
        {
            var price = entry.Property(p => p.SalePrice);
            if (price.IsModified && price.CurrentValue != price.OriginalValue)
                PriceChanges.Add(new PriceChange(0, entry.Entity.Id, price.OriginalValue, price.CurrentValue, DateTime.UtcNow));
        }
        foreach (var entry in ChangeTracker.Entries<ProductPresentation>().Where(e => e.State == EntityState.Modified).ToList())
        {
            var price = entry.Property(p => p.PriceCents);
            if (price.IsModified && price.CurrentValue != price.OriginalValue)
                PriceChanges.Add(new PriceChange(0, entry.Entity.ProductId, price.OriginalValue / 100m,
                    entry.Entity.SalePrice, DateTime.UtcNow, entry.Entity.Name));
        }
        foreach (var e in ChangeTracker.Entries<StockMovement>().Where(e => e.State == EntityState.Added))
            e.Entity.Identify(OperatorName, StationCode);
        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseReceipt>().HasIndex(r => new { r.SupplierId, r.Document }).IsUnique();
        modelBuilder.Entity<Purchase>().HasOne<PurchaseReceipt>().WithMany().HasForeignKey(p => p.ReceiptId);
        var lotConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<StockLot[],string>(
            lots => JsonSerializer.Serialize(lots,JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<StockLot[]>(json,JsonSerializerOptions.Default)!);
        var lotComparer = new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<StockLot[]>(
            (a,b) => a == b || a != null && b != null && a.SequenceEqual(b),
            lots => lots.Aggregate(0, (hash,l) => HashCode.Combine(hash,l)), lots => lots.ToArray());
        modelBuilder.Entity<SaleItem>().Property(i => i.IssuedLots).HasConversion(lotConverter,lotComparer);
        var product = modelBuilder.Entity<Product>();
        product.Property(p => p.Lots).HasConversion(lotConverter,lotComparer).IsConcurrencyToken();
        product.HasKey(x => x.Id);
        product.Property(x => x.Name).HasMaxLength(160).IsRequired();
        product.Property(x => x.Code).HasMaxLength(80);
        product.HasIndex(x => x.Code).IsUnique();
        product.HasMany(x => x.Presentations).WithOne().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Cascade);
        var presentation = modelBuilder.Entity<ProductPresentation>();
        presentation.ToTable("ProductPresentations");
        presentation.HasIndex(p => p.Code);
        presentation.Property(p => p.Name).HasMaxLength(40);
        presentation.Property(p => p.Code).HasMaxLength(80);
        product.Property(x => x.SalePrice).HasPrecision(12, 2);
        product.Property(x => x.PurchaseCost).HasPrecision(12, 2);
        // SQLite preserves whole values in existing INTEGER columns and accepts fractional quantities.
        product.Property(x => x.Stock).HasConversion<double>().IsConcurrencyToken();
        product.Property(x => x.MinimumStock).HasConversion<double>();
        product.Property(x => x.SalePrice).IsConcurrencyToken();
        product.Property(x => x.PromoPercent).IsConcurrencyToken();
        product.Property(x => x.PromoEnd).IsConcurrencyToken();
        modelBuilder.Entity<StockMovement>().Property(x => x.QuantityChange).HasConversion<double>();
        modelBuilder.Entity<SaleItem>().Property(x => x.Quantity).HasConversion<double>();
        product.Property(x => x.IsActive).IsConcurrencyToken();

        var movement = modelBuilder.Entity<StockMovement>();
        movement.HasKey(x => x.Id);
        movement.Property(x => x.CreatedAtUtc).HasConversion(
            value => value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        movement.Property(x => x.Reason).HasMaxLength(240).IsRequired();
        movement.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        movement.HasIndex(x => x.ProductId);

        var hold = modelBuilder.Entity<HeldSale>();
        hold.HasKey(h => new { h.Station, h.Cashier, h.Id });
        hold.HasIndex(h => new { h.Station, h.Cashier, h.Closed, h.SavedUtc }).HasDatabaseName("IX_HeldSales_Open");
        hold.Property(h => h.Revision).IsConcurrencyToken();
        hold.Property(h => h.Closed).IsConcurrencyToken();
        hold.Property(h => h.SavedUtc).HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        hold.Property(h => h.Lines).HasConversion(
            lines => JsonSerializer.Serialize(lines, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<HeldLine[]>(json, JsonSerializerOptions.Default)!,
            new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<HeldLine[]>(
                (a,b) => a == b || a != null && b != null && a.SequenceEqual(b),
                rows => rows.Aggregate(0, (hash,line) => HashCode.Combine(hash, line)),
                rows => rows.ToArray()));

        var sale = modelBuilder.Entity<Sale>();
        sale.HasKey(x => x.Id);
        sale.Property(x => x.CreatedAtUtc).HasConversion(
            value => value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        sale.Property(x => x.Number).HasMaxLength(40).IsRequired();
        sale.HasIndex(x => x.Number).IsUnique();
        sale.Property(x => x.Subtotal).HasPrecision(12, 2);
        sale.Property(x => x.Total).HasPrecision(12, 2);
        sale.Property(x => x.AmountReceived).HasPrecision(12, 2);
        sale.Property(x => x.Change).HasPrecision(12, 2);
        sale.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Cascade);
        sale.HasOne(x => x.Cancellation).WithOne().HasForeignKey<SaleCancellation>(x => x.SaleId);
        var cancellation = modelBuilder.Entity<SaleCancellation>();
        cancellation.ToTable("SaleCancellations");
        cancellation.HasKey(x => x.SaleId);
        cancellation.Property(x => x.SaleId).ValueGeneratedNever();
        cancellation.Property(x => x.Reason).HasMaxLength(240).IsRequired();
        cancellation.Property(x => x.CreatedAtUtc).HasConversion(
            value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        var combo = modelBuilder.Entity<Combo>();
        combo.Property(c => c.Parts).HasConversion(
            parts => JsonSerializer.Serialize(parts, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<ComboPart[]>(json, JsonSerializerOptions.Default)!,
            new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<ComboPart[]>(
                (a,b) => a!.SequenceEqual(b!), parts => parts.Aggregate(0,(hash,p) => HashCode.Combine(hash,p)), parts => parts.ToArray()));
        var refund = modelBuilder.Entity<SaleRefund>();
        refund.HasOne<Sale>().WithMany().HasForeignKey(r => r.SaleId).OnDelete(DeleteBehavior.Restrict);
        refund.HasIndex(r => r.SaleId);
        refund.HasIndex(r => new { r.Station, r.CreatedUtc });
        refund.Property(r => r.CreatedUtc).HasConversion(v => v, v => DateTime.SpecifyKind(v,DateTimeKind.Utc));
        var saleItem = modelBuilder.Entity<SaleItem>();
        // Retain fully refunded lines for audit without counting them as sold or returning them twice.
        saleItem.HasQueryFilter(i => i.Quantity > 0);
        saleItem.HasKey(x => x.Id);
        saleItem.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        saleItem.Property(x => x.ProductCode).HasMaxLength(80);
        saleItem.Property(x => x.UnitPrice).HasPrecision(12, 2);
        saleItem.Property(x => x.UnitCost).HasPrecision(12, 2);
        saleItem.Property(x => x.LineTotal).HasPrecision(12, 2);
        saleItem.HasOne<MiniMarket.Domain.Products.Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);

        var expense = modelBuilder.Entity<Expense>();
        expense.HasKey(x => x.Id);
        expense.Property(x => x.CreatedAtUtc).HasConversion(
            value => value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        expense.Property(x => x.Description).HasMaxLength(160).IsRequired();
        expense.Property(x => x.Category).HasMaxLength(80).IsRequired();
        expense.Property(x => x.Amount).HasPrecision(12, 2);
        expense.Property(x => x.Note).HasMaxLength(240);
        expense.HasIndex(x => x.CreatedAtUtc);

        var cash = modelBuilder.Entity<CashMovement>();
        cash.HasOne<RegisterShift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
        cash.HasIndex(x => x.ShiftId);
        cash.Property(x => x.CreatedUtc).HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        modelBuilder.Entity<RegisterShift>().Property(x => x.ClosedUtc).IsConcurrencyToken();

        var closing = modelBuilder.Entity<CashClosing>();
        closing.HasKey(x => x.Date);
        closing.Property(x => x.Date).ValueGeneratedNever();
        closing.Property(x => x.CreatedAtUtc).HasConversion(
            value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }
}
