using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Reversals after approval (agreed with Ahmed, 22 Dec 2026): a posted Treasury transaction, a legal fee, a repossession and a sale of
    /// repossessed goods can be reversed. The reversal waits for approval in the Inbox (four new approval types, default Yes, each with its switch).
    /// </summary>
    public partial class Reversals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_STATUS_CODE",
                table: "TRS_TRANSACTIONS",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REASON",
                table: "TRS_TRANSACTIONS",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REQUESTED_BY",
                table: "TRS_TRANSACTIONS",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSAL_REQUESTED_AT",
                table: "TRS_TRANSACTIONS",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSED_BY",
                table: "TRS_TRANSACTIONS",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSED_AT",
                table: "TRS_TRANSACTIONS",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_STATUS_CODE",
                table: "COL_LEGAL_FEES",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REASON",
                table: "COL_LEGAL_FEES",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REQUESTED_BY",
                table: "COL_LEGAL_FEES",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSAL_REQUESTED_AT",
                table: "COL_LEGAL_FEES",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSED_BY",
                table: "COL_LEGAL_FEES",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSED_AT",
                table: "COL_LEGAL_FEES",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_STATUS_CODE",
                table: "COL_REPOSSESSIONS",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REASON",
                table: "COL_REPOSSESSIONS",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REQUESTED_BY",
                table: "COL_REPOSSESSIONS",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSAL_REQUESTED_AT",
                table: "COL_REPOSSESSIONS",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSED_BY",
                table: "COL_REPOSSESSIONS",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "REVERSED_AT",
                table: "COL_REPOSSESSIONS",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_KIND_CODE",
                table: "COL_REPOSSESSIONS",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.module, v.code, v.name, v.descr, TRUE, FALSE, v.role, FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('TRS', 'TRS_TRANSACTION_REVERSE', 'Transaction reversal', 'A posted transaction: the GL and the account balance are reversed on approval', 'Treasury approver', 7),
                    ('COL', 'COL_LEGAL_FEE_REVERSE', 'Legal fee reversal', 'The fee''s GL is reversed on approval; the fee is no longer due', 'Collections supervisor', 11),
                    ('COL', 'COL_REPOSSESSION_REVERSE', 'Repossession reversal', 'A repossession not sold is stopped on approval', 'Collections supervisor', 12),
                    ('COL', 'COL_REPOSSESSION_SALE_REVERSE', 'Sale reversal', 'The sale''s GL is reversed and the finance is active again on approval', 'Collections supervisor', 13)
                  ) v(module, code, name, descr, role, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('TRS_TRANSACTION_REVERSE', 'COL_LEGAL_FEE_REVERSE', 'COL_REPOSSESSION_REVERSE', 'COL_REPOSSESSION_SALE_REVERSE');""");
            migrationBuilder.DropColumn(name: "REVERSAL_STATUS_CODE", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REASON", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_BY", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_AT", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSED_BY", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSED_AT", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_STATUS_CODE", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSAL_REASON", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_BY", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_AT", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSED_BY", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSED_AT", table: "COL_LEGAL_FEES");
            migrationBuilder.DropColumn(name: "REVERSAL_STATUS_CODE", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REASON", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_BY", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_AT", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSED_BY", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSED_AT", table: "COL_REPOSSESSIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_KIND_CODE", table: "COL_REPOSSESSIONS");
        }
    }
}
