using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury approvals (agreed with Ahmed, 19 Dec 2026, Preview 41): a new or changed limit waits for another user
    /// (TRS_CREDIT_FACILITIES.APPROVAL_STATUS_CODE and PENDING_*; the limits there today are approved), and a tranche's activation or reversal
    /// waits for another user (TRS_FACILITY_TRANCHES.PENDING_*). The setting TRS.ALLOW_ESCROW_PAYMENT is removed (an escrow account never pays).
    /// </summary>
    public partial class TrsApprovals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "APPROVAL_STATUS_CODE", table: "TRS_CREDIT_FACILITIES", type: "character varying(20)", maxLength: 20,
                nullable: false, defaultValue: "APPROVED");
            migrationBuilder.AddColumn<DateTime>(name: "PENDING_AT", table: "TRS_CREDIT_FACILITIES", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "PENDING_BY", table: "TRS_CREDIT_FACILITIES", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "PENDING_JSON", table: "TRS_CREDIT_FACILITIES", type: "character varying(4000)", maxLength: 4000, nullable: true);

            migrationBuilder.AddColumn<string>(name: "PENDING_ACTION_CODE", table: "TRS_FACILITY_TRANCHES", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "PENDING_AT", table: "TRS_FACILITY_TRANCHES", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "PENDING_BY", table: "TRS_FACILITY_TRANCHES", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "PENDING_DATE", table: "TRS_FACILITY_TRANCHES", type: "date", nullable: true);

            migrationBuilder.Sql("""DELETE FROM "ADM_MODULE_SETTINGS" WHERE "SETTING_CODE" = 'TRS.ALLOW_ESCROW_PAYMENT';""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "APPROVAL_STATUS_CODE", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "PENDING_AT", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "PENDING_BY", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "PENDING_JSON", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "PENDING_ACTION_CODE", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "PENDING_AT", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "PENDING_BY", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "PENDING_DATE", table: "TRS_FACILITY_TRANCHES");
        }
    }
}
