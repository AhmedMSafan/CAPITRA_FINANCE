using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// FRA income check (Ahmed, 15 Dec 2026): LND_LOANS.MONTHLY_INCOME_AMOUNT (verified monthly income) and OTHER_LENDERS_INSTALMENTS_AMOUNT
    /// (monthly instalments to other lenders), entered on New Finance and checked at Credit approval.
    /// </summary>
    public partial class CfIncomeCheck : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "MONTHLY_INCOME_AMOUNT", table: "LND_LOANS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "OTHER_LENDERS_INSTALMENTS_AMOUNT", table: "LND_LOANS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "MONTHLY_INCOME_AMOUNT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "OTHER_LENDERS_INSTALMENTS_AMOUNT", table: "LND_LOANS");
        }
    }
}
