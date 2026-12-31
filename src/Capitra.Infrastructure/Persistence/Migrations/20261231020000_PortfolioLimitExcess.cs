using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A purchased portfolio over its developer's limit (Ahmed, 31 Dec 2026): MTG_PURCHASED_PORTFOLIOS.LIMIT_EXCESS_* (the approval of the excess
    /// before the board accepts) and the approval type MPP_LIMIT_EXCESS (any admin).
    /// </summary>
    public partial class PortfolioLimitExcess : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "LIMIT_EXCESS_AMOUNT", table: "MTG_PURCHASED_PORTFOLIOS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "LIMIT_EXCESS_DECIDED_AT", table: "MTG_PURCHASED_PORTFOLIOS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "LIMIT_EXCESS_DECIDED_BY", table: "MTG_PURCHASED_PORTFOLIOS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "LIMIT_EXCESS_STATUS_CODE", table: "MTG_PURCHASED_PORTFOLIOS", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'MPP', 'MPP_LIMIT_EXCESS', 'A portfolio over the developer''s limit', 'The board can accept a purchased portfolio over its developer''s limit only after this approval',
                       TRUE, FALSE, 'ADMIN', FALSE, FALSE, 20, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'MPP_LIMIT_EXCESS');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'MPP_LIMIT_EXCESS';""");
            migrationBuilder.DropColumn(name: "LIMIT_EXCESS_AMOUNT", table: "MTG_PURCHASED_PORTFOLIOS");
            migrationBuilder.DropColumn(name: "LIMIT_EXCESS_DECIDED_AT", table: "MTG_PURCHASED_PORTFOLIOS");
            migrationBuilder.DropColumn(name: "LIMIT_EXCESS_DECIDED_BY", table: "MTG_PURCHASED_PORTFOLIOS");
            migrationBuilder.DropColumn(name: "LIMIT_EXCESS_STATUS_CODE", table: "MTG_PURCHASED_PORTFOLIOS");
        }
    }
}
