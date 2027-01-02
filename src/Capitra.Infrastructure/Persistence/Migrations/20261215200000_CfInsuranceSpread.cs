using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Insurance paid upfront or spread over the bills (Ahmed, 15 Dec 2026): LND_LOANS.INSURANCE_TIMING_CODE, Credit's choice (UPFRONT or SPREAD).
    /// </summary>
    public partial class CfInsuranceSpread : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.AddColumn<string>(name: "INSURANCE_TIMING_CODE", table: "LND_LOANS", type: "character varying(20)", maxLength: 20, nullable: true);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.DropColumn(name: "INSURANCE_TIMING_CODE", table: "LND_LOANS");
    }
}
