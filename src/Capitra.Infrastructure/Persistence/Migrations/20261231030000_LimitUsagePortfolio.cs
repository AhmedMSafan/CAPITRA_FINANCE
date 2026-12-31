using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Paying a purchased portfolio's developer from a bank limit (Ahmed, 31 Dec 2026, the consumer finance rules): TRS_LIMIT_USAGES.PORTFOLIO_ID
    /// (what the payment takes from the tranches) and TRS_LIMIT_OVERRIDES.PORTFOLIO_ID (going above the Mortgage share).
    /// </summary>
    public partial class LimitUsagePortfolio : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "PORTFOLIO_ID", table: "TRS_LIMIT_USAGES", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<long>(name: "PORTFOLIO_ID", table: "TRS_LIMIT_OVERRIDES", type: "bigint", nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "PORTFOLIO_ID", table: "TRS_LIMIT_USAGES");
            migrationBuilder.DropColumn(name: "PORTFOLIO_ID", table: "TRS_LIMIT_OVERRIDES");
        }
    }
}
