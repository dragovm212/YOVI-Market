using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261217000100_StoreV2")]
public sealed class StoreV2 : Migration
{
    // Validate only the original columns on databases made before migration tracking.
    public static bool AddsColumn(string table, string name) => table switch
    {
        "Products" => name is "ByWeight" or "ExpiresOn" or "PromoPercent" or "PromoEnd",
        "Sales" => name is "Cash" or "Card" or "Wallet" or "Cashier" or "Customer" or "RequestHash",
        "SaleItems" => name is "Discount" or "ByWeight",
        _ => false
    };

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Products ADD COLUMN ByWeight INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Products ADD COLUMN ExpiresOn TEXT;
        ALTER TABLE Products ADD COLUMN PromoPercent TEXT NOT NULL DEFAULT '0.0';
        ALTER TABLE Products ADD COLUMN PromoEnd TEXT;
        ALTER TABLE SaleItems ADD COLUMN ByWeight INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE SaleItems ADD COLUMN Discount TEXT NOT NULL DEFAULT '0.0';
        ALTER TABLE Sales ADD COLUMN Cash TEXT NOT NULL DEFAULT '0.0';
        ALTER TABLE Sales ADD COLUMN Card TEXT NOT NULL DEFAULT '0.0';
        ALTER TABLE Sales ADD COLUMN Wallet TEXT NOT NULL DEFAULT '0.0';
        ALTER TABLE Sales ADD COLUMN Cashier TEXT;
        ALTER TABLE Sales ADD COLUMN Customer TEXT;
        ALTER TABLE Sales ADD COLUMN RequestHash TEXT;
        UPDATE Sales SET Cash = Total WHERE PaymentMethod = 1;
        UPDATE Sales SET Card = Total WHERE PaymentMethod = 2;
        UPDATE Sales SET Wallet = Total WHERE PaymentMethod = 3;
        CREATE TABLE Suppliers (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL UNIQUE COLLATE NOCASE, Phone TEXT);
        CREATE TABLE Purchases (Id INTEGER PRIMARY KEY, SupplierId INTEGER NOT NULL REFERENCES Suppliers,
            ProductId INTEGER NOT NULL REFERENCES Products, Quantity TEXT NOT NULL, Cost TEXT NOT NULL,
            ReceivedUtc TEXT NOT NULL, ExpiresOn TEXT);
        CREATE TABLE PriceChanges (Id INTEGER PRIMARY KEY, ProductId INTEGER NOT NULL REFERENCES Products,
            OldPrice TEXT NOT NULL, NewPrice TEXT NOT NULL, ChangedUtc TEXT NOT NULL);
        CREATE TABLE Collections (Id INTEGER PRIMARY KEY, SaleId INTEGER NOT NULL REFERENCES Sales,
            Amount TEXT NOT NULL, Station TEXT NOT NULL, PaidUtc TEXT NOT NULL);
        CREATE INDEX IX_Collections_SaleId ON Collections(SaleId);
        CREATE TABLE Operators (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL UNIQUE COLLATE NOCASE,
            PasswordHash TEXT NOT NULL, Admin INTEGER NOT NULL);
        CREATE TABLE Shifts (Id INTEGER PRIMARY KEY, Station TEXT NOT NULL, Cashier TEXT NOT NULL,
            Opening TEXT NOT NULL, OpenedUtc TEXT NOT NULL, ClosedUtc TEXT, Counted TEXT, Expected TEXT);
        CREATE UNIQUE INDEX IX_OpenShift ON Shifts(Station) WHERE ClosedUtc IS NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a la versión anterior usa la copia previa a la migración.");
}
