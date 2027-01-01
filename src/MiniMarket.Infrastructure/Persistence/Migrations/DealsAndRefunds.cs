using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MiniMarket.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MiniMarketDbContext))]
[Migration("20261230000200_DealsAndRefunds")]
public sealed class DealsAndRefunds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE Combos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, PriceCents INTEGER NOT NULL,
            Parts TEXT NOT NULL, CreatedBy TEXT NOT NULL, CreatedUtc TEXT NOT NULL,
            DisabledBy TEXT, DisabledUtc TEXT
        );
        CREATE UNIQUE INDEX IX_Combos_ActiveName ON Combos(Name COLLATE NOCASE) WHERE DisabledUtc IS NULL;
        CREATE TABLE SaleRefunds (
            Id TEXT PRIMARY KEY NOT NULL, SaleId INTEGER NOT NULL REFERENCES Sales(Id),
            LineId INTEGER NOT NULL REFERENCES SaleItems(Id), Product TEXT NOT NULL, QuantityMilli INTEGER NOT NULL,
            AmountCents INTEGER NOT NULL, CashCents INTEGER NOT NULL, WalletCents INTEGER NOT NULL,
            CardCents INTEGER NOT NULL, CreditCents INTEGER NOT NULL, Station TEXT NOT NULL,
            Reason TEXT NOT NULL, Operator TEXT NOT NULL, CreatedUtc TEXT NOT NULL, OriginalJson TEXT
        );
        CREATE INDEX IX_SaleRefunds_SaleId ON SaleRefunds(SaleId);
        CREATE INDEX IX_SaleRefunds_Station_CreatedUtc ON SaleRefunds(Station,CreatedUtc);
        """);
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restaura la copia previa para recuperar la versión anterior.");
}
