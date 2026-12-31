using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Purchased Portfolio, the developer's limit (Ahmed, 31 Dec 2026; FRD Portfolio acquisition 2 and 3): MTG_DEVELOPERS.LIMIT_AMOUNT and the new
    /// limit waiting for approval, and the approval type MPP_DEVELOPER_LIMIT (any admin).
    /// </summary>
    public partial class DeveloperLimit : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "LIMIT_AMOUNT", table: "MTG_DEVELOPERS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "PENDING_LIMIT_AMOUNT", table: "MTG_DEVELOPERS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "PENDING_LIMIT_AT", table: "MTG_DEVELOPERS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "PENDING_LIMIT_BY", table: "MTG_DEVELOPERS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "PENDING_LIMIT_REASON", table: "MTG_DEVELOPERS", type: "character varying(500)", maxLength: 500, nullable: true);
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'MPP', 'MPP_DEVELOPER_LIMIT', 'A developer''s limit', 'A new limit for a real estate developer: it applies when approved',
                       TRUE, FALSE, 'ADMIN', FALSE, FALSE, 10, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'MPP_DEVELOPER_LIMIT');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'MPP_DEVELOPER_LIMIT';""");
            migrationBuilder.DropColumn(name: "LIMIT_AMOUNT", table: "MTG_DEVELOPERS");
            migrationBuilder.DropColumn(name: "PENDING_LIMIT_AMOUNT", table: "MTG_DEVELOPERS");
            migrationBuilder.DropColumn(name: "PENDING_LIMIT_AT", table: "MTG_DEVELOPERS");
            migrationBuilder.DropColumn(name: "PENDING_LIMIT_BY", table: "MTG_DEVELOPERS");
            migrationBuilder.DropColumn(name: "PENDING_LIMIT_REASON", table: "MTG_DEVELOPERS");
        }
    }
}
