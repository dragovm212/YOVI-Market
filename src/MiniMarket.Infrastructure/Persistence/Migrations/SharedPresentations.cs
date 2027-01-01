using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261229000100_SharedPresentations")]
public sealed class SharedPresentations : Migration
{
    public static bool AddsColumn(string table, string column) => table switch
    {
        "SaleItems" => column is "PresentationId" or "PresentationName" or "UnitsPerPresentation",
        "PriceChanges" => column == "PresentationName",
        _ => false
    };

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE ProductPresentations (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ProductId INTEGER NOT NULL REFERENCES Products(Id) ON DELETE CASCADE,
            Name TEXT NOT NULL,
            Code TEXT,
            Units INTEGER NOT NULL CHECK (Units BETWEEN 1 AND 99999),
            PriceCents INTEGER NOT NULL CHECK (PriceCents > 0)
        );
        CREATE INDEX IX_ProductPresentations_ProductId ON ProductPresentations(ProductId);
        CREATE INDEX IX_ProductPresentations_Code ON ProductPresentations(Code COLLATE NOCASE);
        ALTER TABLE SaleItems ADD COLUMN PresentationId INTEGER;
        ALTER TABLE SaleItems ADD COLUMN PresentationName TEXT;
        ALTER TABLE SaleItems ADD COLUMN UnitsPerPresentation INTEGER NOT NULL DEFAULT 1;
        ALTER TABLE PriceChanges ADD COLUMN PresentationName TEXT;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a una versión anterior restaura el respaldo previo.");
}
