using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Hardship cases and the late fee waiver (Ahmed, 22 Dec 2026): LND_HARDSHIP_CASES and LND_LATE_FEE_WAIVERS; four approval types through the
    /// Inbox (Collections supervisor, default Yes); and their CF line parameters, approved defaults.
    /// </summary>
    public partial class HardshipWaiver : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LND_HARDSHIP_CASES",
                columns: table => new
                {
                    HARDSHIP_CASE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    REASON_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FROM_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    TO_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    NOTES = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DOCUMENT_ID = table.Column<long>(type: "bigint", nullable: true),
                    IS_LATE_FEE_STOPPED = table.Column<bool>(type: "boolean", nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    REJECT_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ENDED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    ENDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    END_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CHANGE_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CHANGE_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CHANGE_REQUESTED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CHANGE_REQUESTED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LND_HARDSHIP_CASES", x => x.HARDSHIP_CASE_ID);
                    table.ForeignKey(name: "FK_LND_HARDSHIP_CASES_LND_LOANS", column: x => x.LOAN_ID,
                        principalTable: "LND_LOANS", principalColumn: "LOAN_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_LND_HARDSHIP_CASES_LOAN_ID", table: "LND_HARDSHIP_CASES", column: "LOAN_ID");

            migrationBuilder.CreateTable(
                name: "LND_LATE_FEE_WAIVERS",
                columns: table => new
                {
                    LATE_FEE_WAIVER_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    REASON_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NOTES = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DOCUMENT_ID = table.Column<long>(type: "bigint", nullable: true),
                    WAIVER_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SUSPENSE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LINES_JSON = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    REJECT_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    WAIVED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    REVERSAL_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    REVERSAL_REQUESTED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    REVERSAL_REQUESTED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    REVERSED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    REVERSED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LND_LATE_FEE_WAIVERS", x => x.LATE_FEE_WAIVER_ID);
                    table.ForeignKey(name: "FK_LND_LATE_FEE_WAIVERS_LND_LOANS", column: x => x.LOAN_ID,
                        principalTable: "LND_LOANS", principalColumn: "LOAN_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_LND_LATE_FEE_WAIVERS_LOAN_ID", table: "LND_LATE_FEE_WAIVERS", column: "LOAN_ID");

            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LND', v.code, v.name, v.descr, TRUE, FALSE, 'Collections supervisor', FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND_HARDSHIP_OPEN', 'Hardship case', 'A hardship case of an active finance opens on approval', 6),
                    ('LND_HARDSHIP_CHANGE', 'Hardship change', 'Stop late fees on or off, or ending a hardship case early, on approval', 7),
                    ('LND_LATE_FEE_WAIVER', 'Late fee waiver', 'Late fees already charged are waived and posted on approval', 8),
                    ('LND_LATE_FEE_WAIVER_REVERSE', 'Late fee waiver reversal', 'The waiver''s GL is reversed and the late fees are due again on approval', 9)
                  ) v(code, name, descr, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);
                """);
            migrationBuilder.Sql("""
                INSERT INTO "LND_PARAMETER_VALUES" ("PARAMETER_CODE", "SCOPE_CODE", "VALUE_TEXT", "EFFECTIVE_FROM_DATE", "DECISION_REFERENCE", "REQUEST_REASON",
                    "STATUS_CODE", "REQUESTED_BY", "REQUESTED_AT", "DECIDED_BY", "DECIDED_AT", "DECISION_NOTES", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.code, 'CF', v.val, DATE '2026-01-01', 'FRA consumer finance guide (2026)', 'Default (Ahmed, 22 Dec 2026)',
                       'APPROVED', 'SYSTEM', now(), 'SYSTEM', now(), 'Default', 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND.HARDSHIP_ALLOWED', 'true'),
                    ('LND.HARDSHIP_MAX_DAYS', '90'),
                    ('LND.HARDSHIP_STOP_LATE_FEES', 'true'),
                    ('LND.HARDSHIP_STOP_COLLECTION', 'true'),
                    ('LND.LATE_FEE_WAIVER_ALLOWED', 'true'),
                    ('LND.LATE_FEE_WAIVER_MAX_PCT', '100'),
                    ('LND.LATE_FEE_WAIVER_REASON', 'true')
                  ) v(code, val)
                 WHERE NOT EXISTS (SELECT 1 FROM "LND_PARAMETER_VALUES" x WHERE x."PARAMETER_CODE" = v.code AND x."SCOPE_CODE" = 'CF');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" IN ('LND.HARDSHIP_ALLOWED', 'LND.HARDSHIP_MAX_DAYS', 'LND.HARDSHIP_STOP_LATE_FEES', 'LND.HARDSHIP_STOP_COLLECTION', 'LND.LATE_FEE_WAIVER_ALLOWED', 'LND.LATE_FEE_WAIVER_MAX_PCT', 'LND.LATE_FEE_WAIVER_REASON') AND "REQUESTED_BY" = 'SYSTEM';""");
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('LND_HARDSHIP_OPEN', 'LND_HARDSHIP_CHANGE', 'LND_LATE_FEE_WAIVER', 'LND_LATE_FEE_WAIVER_REVERSE');""");
            migrationBuilder.DropTable(name: "LND_LATE_FEE_WAIVERS");
            migrationBuilder.DropTable(name: "LND_HARDSHIP_CASES");
        }
    }
}
