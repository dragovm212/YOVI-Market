using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Products;
using MiniMarket.Domain.Inventory;
using MiniMarket.Domain.Sales;
using MiniMarket.Domain.Expenses;

namespace MiniMarket.Infrastructure.Persistence;

public sealed class MiniMarketDbContext(DbContextOptions<MiniMarketDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<CashClosing> CashClosings => Set<CashClosing>();
    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PriceChange> PriceChanges => Set<PriceChange>();
    public DbSet<CollectionPayment> Collections => Set<CollectionPayment>();
    public DbSet<OperatorAccount> Operators => Set<OperatorAccount>();
    public DbSet<RegisterShift> Shifts => Set<RegisterShift>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<Product>().Where(e => e.State == EntityState.Modified).ToList())
        {
            var price = entry.Property(p => p.SalePrice);
            if (price.IsModified && price.CurrentValue != price.OriginalValue)
                PriceChanges.Add(new PriceChange(0, entry.Entity.Id, price.OriginalValue, price.CurrentValue, DateTime.UtcNow));
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.HasKey(x => x.Id);
        product.Property(x => x.Name).HasMaxLength(160).IsRequired();
        product.Property(x => x.Code).HasMaxLength(80);
        product.HasIndex(x => x.Code).IsUnique();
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

        var saleItem = modelBuilder.Entity<SaleItem>();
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

        var closing = modelBuilder.Entity<CashClosing>();
        closing.HasKey(x => x.Date);
        closing.Property(x => x.Date).ValueGeneratedNever();
        closing.Property(x => x.CreatedAtUtc).HasConversion(
            value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }
}
