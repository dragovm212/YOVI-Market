using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261128000300_AddCashClosings")]
public sealed class AddCashClosings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable("CashClosings", table => new
        {
            Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
            Expected = table.Column<decimal>(type: "TEXT", nullable: false),
            Counted = table.Column<decimal>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_CashClosings", row => row.Date));

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restaura un respaldo anterior para revertir esta migración.");
}
