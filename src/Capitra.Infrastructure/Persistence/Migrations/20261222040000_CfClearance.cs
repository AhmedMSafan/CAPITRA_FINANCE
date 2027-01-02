using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Final clearance confirmed by a second user (RFP 5.C.5; Ahmed, 22 Dec 2026): a closed finance is cleared through the Inbox (approval type
    /// LND_CLEARANCE, Lending approver, default Yes); the clearance letter gets its number on approval.
    /// </summary>
    public partial class CfClearance : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "CLEARANCE_STATUS_CODE", table: "LND_LOANS", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CLEARANCE_NO", table: "LND_LOANS", type: "character varying(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CLEARANCE_REQUESTED_BY", table: "LND_LOANS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CLEARANCE_REQUESTED_AT", table: "LND_LOANS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CLEARED_BY", table: "LND_LOANS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CLEARED_AT", table: "LND_LOANS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CLEARANCE_REJECT_REASON", table: "LND_LOANS", type: "character varying(500)", maxLength: 500, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CLEARANCE_PRINTED_AT", table: "LND_LOANS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.CreateIndex(name: "UQ_LND_LOANS_CLEARANCE_NO", table: "LND_LOANS", column: "CLEARANCE_NO", unique: true);
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LND', 'LND_CLEARANCE', 'Final clearance', 'A closed finance is cleared and its clearance letter numbered on approval',
                       TRUE, FALSE, 'Lending approver', FALSE, FALSE, 5, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'LND_CLEARANCE');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'LND_CLEARANCE';""");
            migrationBuilder.DropIndex(name: "UQ_LND_LOANS_CLEARANCE_NO", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_STATUS_CODE", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_NO", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_REQUESTED_BY", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_REQUESTED_AT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARED_BY", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARED_AT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_REJECT_REASON", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLEARANCE_PRINTED_AT", table: "LND_LOANS");
        }
    }
}
