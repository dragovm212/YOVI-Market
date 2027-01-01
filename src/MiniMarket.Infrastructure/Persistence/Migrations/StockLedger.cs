using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261230000100_StockLedger")]
public sealed class StockLedger : Migration
{
    public static bool AddsColumn(string table, string column) => table switch
    {
        "Products" => column == "Lots",
        "SaleItems" => column == "IssuedLots",
        "Purchases" => column is "ReceiptId" or "LotCode" or "LineCents",
        "StockMovements" => column is "BalanceMilli" or "UnitCostCents" or "RecordedBy" or "Station" or "Reference" or "LotCode",
        _ => false
    };

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Products ADD COLUMN Lots TEXT NOT NULL DEFAULT '[]';
        ALTER TABLE SaleItems ADD COLUMN IssuedLots TEXT NOT NULL DEFAULT '[]';
        CREATE TABLE PurchaseReceipts (
            Id TEXT PRIMARY KEY NOT NULL, SupplierId INTEGER NOT NULL REFERENCES Suppliers(Id),
            Document TEXT COLLATE NOCASE, RecordedBy TEXT NOT NULL, ReceivedUtc TEXT NOT NULL,
            Fingerprint TEXT NOT NULL, TotalCents INTEGER NOT NULL
        );
        CREATE UNIQUE INDEX IX_PurchaseReceipts_SupplierId_Document ON PurchaseReceipts(SupplierId, Document);
        ALTER TABLE Purchases ADD COLUMN ReceiptId TEXT REFERENCES PurchaseReceipts(Id);
        ALTER TABLE Purchases ADD COLUMN LotCode TEXT;
        ALTER TABLE Purchases ADD COLUMN LineCents INTEGER;
        CREATE INDEX IX_Purchases_ReceiptId ON Purchases(ReceiptId);
        ALTER TABLE StockMovements ADD COLUMN BalanceMilli INTEGER;
        ALTER TABLE StockMovements ADD COLUMN UnitCostCents INTEGER;
        ALTER TABLE StockMovements ADD COLUMN RecordedBy TEXT;
        ALTER TABLE StockMovements ADD COLUMN Station TEXT;
        ALTER TABLE StockMovements ADD COLUMN Reference TEXT;
        ALTER TABLE StockMovements ADD COLUMN LotCode TEXT;
        CREATE INDEX IX_StockMovements_ProductId_Id ON StockMovements(ProductId, Id);

        -- Derive historic balances from today's stock and later changes, with grams as integers.
        -- Never substitute today's cost for a missing historical cost.
        WITH balances AS MATERIALIZED (
            SELECT m.Id, CAST(ROUND(p.Stock * 1000) AS INTEGER) - COALESCE(
              SUM(CAST(ROUND(m.QuantityChange * 1000) AS INTEGER)) OVER (
                PARTITION BY m.ProductId ORDER BY m.Id DESC ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING), 0) AS Balance
            FROM StockMovements m JOIN Products p ON p.Id=m.ProductId
        )
        UPDATE StockMovements SET BalanceMilli=b.Balance FROM balances b WHERE StockMovements.Id=b.Id;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a una versión anterior restaura el respaldo previo.");
}
