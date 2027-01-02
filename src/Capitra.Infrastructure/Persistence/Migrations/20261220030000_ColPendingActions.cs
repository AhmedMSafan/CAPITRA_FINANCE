using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collection on the generic approval, part 3 (agreed with Ahmed, 20 Dec 2026): paying dues, returned cheque results and a legal fee can wait
    /// for approval in the Inbox. COL_PENDING_ACTIONS keeps each request as entered; HELD_AMOUNT on a payment source is the money held by a
    /// payment that waits. The three approval types start at No, approver role Collections supervisor.
    /// </summary>
    public partial class ColPendingActions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "HELD_AMOUNT",
                table: "COL_REPAYMENT_SOURCES",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "COL_PENDING_ACTIONS",
                columns: table => new
                {
                    ACTION_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TYPE_CODE = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    KIND_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: true),
                    REFERENCE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TITLE = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    PAYLOAD_JSON = table.Column<string>(type: "text", nullable: false),
                    HOLDS_JSON = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RESULT_TEXT = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COL_PENDING_ACTIONS", x => x.ACTION_ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_COL_PENDING_ACTIONS_TYPE_CODE_STATUS_CODE",
                table: "COL_PENDING_ACTIONS",
                columns: new[] { "TYPE_CODE", "STATUS_CODE" });

            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'COL', v.code, v.name, v.descr, FALSE, FALSE, 'Collections supervisor', FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('COL_PAY_DUE', 'Paying dues', 'A due or a finance paid from payment sources; the money is held until approval', 3),
                    ('COL_CHEQUE_RESULTS', 'Returned cheque result', 'The bank''s cheque results are posted on approval', 8),
                    ('COL_LEGAL_FEE', 'Legal fee', 'The fee is posted to the GL on approval', 9)
                  ) v(code, name, descr, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);
                UPDATE "WFE_APPROVAL_TYPES" SET "SORT_ORDER" = 4 WHERE "TYPE_CODE" = 'COL_PAYMENT_REVERSAL';
                UPDATE "WFE_APPROVAL_TYPES" SET "SORT_ORDER" = 5 WHERE "TYPE_CODE" = 'COL_SETTLEMENT';
                UPDATE "WFE_APPROVAL_TYPES" SET "SORT_ORDER" = 6 WHERE "TYPE_CODE" = 'COL_REPOSSESSION';
                UPDATE "WFE_APPROVAL_TYPES" SET "SORT_ORDER" = 7 WHERE "TYPE_CODE" = 'COL_REPOSSESSION_SALE';
                UPDATE "WFE_APPROVAL_TYPES" SET "SORT_ORDER" = 10 WHERE "TYPE_CODE" = 'COL_ASSIGN_RULE';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('COL_PAY_DUE', 'COL_CHEQUE_RESULTS', 'COL_LEGAL_FEE');""");
            migrationBuilder.DropTable(name: "COL_PENDING_ACTIONS");
            migrationBuilder.DropColumn(name: "HELD_AMOUNT", table: "COL_REPAYMENT_SOURCES");
        }
    }
}
