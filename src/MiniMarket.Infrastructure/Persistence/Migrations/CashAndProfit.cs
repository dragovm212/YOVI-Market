using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261229000300_CashAndProfit")]
public sealed class CashAndProfit : Migration
{
    public static bool AddsColumn(string table, string column) => (table, column) is
        ("Expenses", "Station") or ("StockMovements", "WasteCents") or
        ("Shifts", "ClosedBy") or ("SaleCancellations", "CancelledBy");

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Shifts ADD COLUMN ClosedBy TEXT;
        ALTER TABLE SaleCancellations ADD COLUMN CancelledBy TEXT;
        ALTER TABLE StockMovements ADD COLUMN WasteCents INTEGER NOT NULL DEFAULT 0;
        -- Before this upgrade only the main PC could post expenses.
        ALTER TABLE Expenses ADD COLUMN Station TEXT NOT NULL DEFAULT 'P0001';
        CREATE TABLE CashMovements (
            Id TEXT PRIMARY KEY NOT NULL,
            ShiftId INTEGER NOT NULL REFERENCES Shifts(Id),
            Station TEXT NOT NULL, Cashier TEXT NOT NULL, Kind TEXT NOT NULL CHECK (Kind IN ('income','withdrawal')),
            AmountCents INTEGER NOT NULL CHECK (AmountCents > 0), Reason TEXT NOT NULL, CreatedUtc TEXT NOT NULL
        );
        CREATE INDEX IX_CashMovements_ShiftId ON CashMovements(ShiftId);
        CREATE TABLE ProfitRates (
            Id INTEGER PRIMARY KEY, BasisPoints INTEGER NOT NULL CHECK(BasisPoints BETWEEN 0 AND 10000),
            ChangedBy TEXT NOT NULL, ChangedUtc TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_Sales_CreatedAtUtc ON Sales(CreatedAtUtc);
        CREATE INDEX IF NOT EXISTS IX_SaleCancellations_CreatedAtUtc ON SaleCancellations(CreatedAtUtc);
        CREATE INDEX IF NOT EXISTS IX_Collections_Station_PaidUtc ON Collections(Station, PaidUtc);
        CREATE INDEX IF NOT EXISTS IX_StockMovements_Waste ON StockMovements(Type, CreatedAtUtc);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a una versión anterior restaura el respaldo previo.");
}
