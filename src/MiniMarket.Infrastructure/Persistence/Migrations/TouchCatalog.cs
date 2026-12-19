using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261218000100_TouchCatalog")]
public sealed class TouchCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE Products ADD COLUMN Category TEXT;
        ALTER TABLE Sales ADD COLUMN WalletKind TEXT;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Para volver a una versión anterior restaura el respaldo previo.");
}
