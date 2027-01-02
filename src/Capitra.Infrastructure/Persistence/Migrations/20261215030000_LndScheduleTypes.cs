using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Schedule engine (Ahmed, 15 Dec 2026): repayment "every N week, month or year" stored as N_UNIT (WEEKLY, FORTNIGHTLY and MONTHLY become
    /// 1_WEEK, 2_WEEK and 1_MONTH), and the early payment window before maturity on product versions and finances.
    /// </summary>
    public partial class LndScheduleTypes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "EARLY_PAYMENT_WINDOW", table: "LND_PRODUCT_VERSIONS", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "EARLY_PAYMENT_WINDOW", table: "LND_LOANS", type: "character varying(20)", maxLength: 20, nullable: true);

            migrationBuilder.Sql("""
                UPDATE "LND_PRODUCT_VERSIONS" SET "REPAYMENT_FREQUENCY_CODE" = CASE "REPAYMENT_FREQUENCY_CODE"
                    WHEN 'WEEKLY' THEN '1_WEEK' WHEN 'FORTNIGHTLY' THEN '2_WEEK' WHEN 'MONTHLY' THEN '1_MONTH' ELSE "REPAYMENT_FREQUENCY_CODE" END
                 WHERE "REPAYMENT_FREQUENCY_CODE" IN ('WEEKLY', 'FORTNIGHTLY', 'MONTHLY');
                UPDATE "LND_LOANS" SET "REPAYMENT_FREQUENCY_CODE" = CASE "REPAYMENT_FREQUENCY_CODE"
                    WHEN 'WEEKLY' THEN '1_WEEK' WHEN 'FORTNIGHTLY' THEN '2_WEEK' WHEN 'MONTHLY' THEN '1_MONTH' ELSE "REPAYMENT_FREQUENCY_CODE" END
                 WHERE "REPAYMENT_FREQUENCY_CODE" IN ('WEEKLY', 'FORTNIGHTLY', 'MONTHLY');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "EARLY_PAYMENT_WINDOW", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "EARLY_PAYMENT_WINDOW", table: "LND_LOANS");
        }
    }
}
