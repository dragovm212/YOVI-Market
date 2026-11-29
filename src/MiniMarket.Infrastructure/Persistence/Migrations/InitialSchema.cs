using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261128000100_InitialSchema")]
public sealed class InitialSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Legacy files use the same tables but have no migration history.
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS "Products" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "Code" TEXT NULL,
                "SalePrice" TEXT NOT NULL,
                "PurchaseCost" TEXT NOT NULL,
                "Stock" INTEGER NOT NULL,
                "MinimumStock" INTEGER NOT NULL,
                "IsActive" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Products_Code" ON "Products" ("Code");
            CREATE TABLE IF NOT EXISTS "StockMovements" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_StockMovements" PRIMARY KEY AUTOINCREMENT,
                "ProductId" INTEGER NOT NULL,
                "QuantityChange" INTEGER NOT NULL,
                "Type" INTEGER NOT NULL,
                "Reason" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_StockMovements_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_StockMovements_ProductId" ON "StockMovements" ("ProductId");
            INSERT INTO "StockMovements" ("ProductId", "QuantityChange", "Type", "Reason", "CreatedAtUtc")
            SELECT p."Id", p."Stock", 1, 'Saldo inicial registrado al activar el historial', strftime('%Y-%m-%d %H:%M:%f', 'now')
            FROM "Products" p
            WHERE p."Stock" > 0 AND NOT EXISTS (
                SELECT 1 FROM "StockMovements" m WHERE m."ProductId" = p."Id"
            );
            CREATE TABLE IF NOT EXISTS "Sales" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Sales" PRIMARY KEY AUTOINCREMENT,
                "Number" TEXT NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "Subtotal" TEXT NOT NULL,
                "Total" TEXT NOT NULL,
                "PaymentMethod" INTEGER NOT NULL,
                "AmountReceived" TEXT NOT NULL,
                "Change" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Sales_Number" ON "Sales" ("Number");
            CREATE TABLE IF NOT EXISTS "SaleItems" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_SaleItems" PRIMARY KEY AUTOINCREMENT,
                "SaleId" INTEGER NOT NULL,
                "ProductId" INTEGER NOT NULL,
                "ProductName" TEXT NOT NULL,
                "ProductCode" TEXT NULL,
                "Quantity" INTEGER NOT NULL,
                "UnitPrice" TEXT NOT NULL,
                "UnitCost" TEXT NOT NULL,
                "LineTotal" TEXT NOT NULL,
                CONSTRAINT "FK_SaleItems_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_SaleItems_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_SaleItems_SaleId" ON "SaleItems" ("SaleId");
            CREATE INDEX IF NOT EXISTS "IX_SaleItems_ProductId" ON "SaleItems" ("ProductId");
            CREATE INDEX IF NOT EXISTS "IX_Sales_CreatedAtUtc" ON "Sales" ("CreatedAtUtc");
            CREATE TABLE IF NOT EXISTS "Expenses" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Expenses" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NOT NULL,
                "Category" TEXT NOT NULL,
                "Amount" TEXT NOT NULL,
                "PaymentMethod" INTEGER NOT NULL,
                "Note" TEXT NULL,
                "CreatedAtUtc" TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_Expenses_CreatedAtUtc" ON "Expenses" ("CreatedAtUtc");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para revertir la adopción de la base, restaura la copia anterior a la migración.");
}
