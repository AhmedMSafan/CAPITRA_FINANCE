using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Due dates off weekends and holidays (agreed with Ahmed, 13 Dec 2026, as T24's date convention with Value adjustment):
    /// LND_LOANS.HOLIDAY_RULE_CODE (MODIFIED_FORWARD by default) and LND_INSTALLMENTS.INTEREST_DATE, the schedule's own date where the
    /// interest period ends. Existing instalments keep their dates: the interest date is the due date.
    /// </summary>
    public partial class LndScheduleHolidays : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "HOLIDAY_RULE_CODE", table: "LND_LOANS", type: "character varying(20)", maxLength: 20, nullable: false,
                defaultValue: "MODIFIED_FORWARD");
            migrationBuilder.AddColumn<DateOnly>(name: "INTEREST_DATE", table: "LND_INSTALLMENTS", type: "date", nullable: false,
                defaultValue: new DateOnly(1, 1, 1));
            migrationBuilder.Sql("""UPDATE "LND_INSTALLMENTS" SET "INTEREST_DATE" = "DUE_DATE";""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "HOLIDAY_RULE_CODE", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "INTEREST_DATE", table: "LND_INSTALLMENTS");
        }
    }
}
