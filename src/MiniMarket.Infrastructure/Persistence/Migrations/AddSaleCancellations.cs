using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261128000200_AddSaleCancellations")]
public sealed class AddSaleCancellations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("SaleCancellations", table => new
        {
            SaleId = table.Column<int>(type: "INTEGER", nullable: false),
            Reason = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
            CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SaleCancellations", row => row.SaleId);
            table.ForeignKey("FK_SaleCancellations_Sales_SaleId", row => row.SaleId, "Sales", "Id",
                onDelete: ReferentialAction.Cascade);
        });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restaura un respaldo anterior para revertir esta migración.");
}
