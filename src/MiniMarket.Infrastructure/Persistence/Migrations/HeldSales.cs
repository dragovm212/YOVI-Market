using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261229000200_HeldSales")]
public sealed class HeldSales : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE HeldSales (
            Id TEXT NOT NULL,
            Station TEXT NOT NULL,
            Cashier TEXT NOT NULL,
            Revision TEXT NOT NULL,
            RequestHash TEXT NOT NULL,
            SavedUtc TEXT NOT NULL,
            Lines TEXT NOT NULL,
            DiscountCents INTEGER NOT NULL,
            TotalCents INTEGER NOT NULL,
            Closed INTEGER NOT NULL,
            PRIMARY KEY (Station, Cashier, Id)
        );
        CREATE INDEX IX_HeldSales_Open ON HeldSales(Station, Cashier, Closed, SavedUtc);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a una versión anterior restaura el respaldo previo.");
}
