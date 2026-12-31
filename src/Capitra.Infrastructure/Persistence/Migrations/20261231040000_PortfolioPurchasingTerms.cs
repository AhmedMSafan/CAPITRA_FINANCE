using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Portfolio Purchasing Terms (Ahmed, 31 Dec 2026): new rates of the Mortgage Portfolio Purchasing product wait for approval
    /// (MPP_TERMS, any admin) in ADM_PRODUCTS.MPP_PENDING_*; they apply when approved.
    /// </summary>
    public partial class PortfolioPurchasingTerms : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_PV_RATE", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_LATE_FEE_RATE", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_RESERVED_AMOUNT_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_INVESTOR_PAYMENT_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<string>(name: "MPP_PENDING_REASON", table: "ADM_PRODUCTS", type: "character varying(500)", maxLength: 500, nullable: true);
            migrationBuilder.AddColumn<string>(name: "MPP_PENDING_BY", table: "ADM_PRODUCTS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "MPP_PENDING_AT", table: "ADM_PRODUCTS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'MPP', 'MPP_TERMS', 'Portfolio purchasing terms', 'New rates of the Portfolio Purchasing product: they apply when approved',
                       TRUE, FALSE, 'ADMIN', FALSE, FALSE, 30, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'MPP_TERMS');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'MPP_TERMS';""");
            migrationBuilder.DropColumn(name: "MPP_PENDING_PV_RATE", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_LATE_FEE_RATE", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_RESERVED_AMOUNT_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_INVESTOR_PAYMENT_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_REASON", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_BY", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_AT", table: "ADM_PRODUCTS");
        }
    }
}
