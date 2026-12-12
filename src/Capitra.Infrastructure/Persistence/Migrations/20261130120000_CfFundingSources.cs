using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The source of funds of a consumer finance's supplier payment (Ahmed, 30 Nov 2026), as factoring's Treasury Disburse: own capital or
    /// bank sublimits. LND_CF_FUNDINGS keeps each line; TRS_SUBLIMIT_MOVEMENTS.LOAN_ID (nullable) ties a bank line's reserve and drawdown to
    /// the finance; the rule CF_SUPPLIER_PAYMENT gets the bank drawdown journal. Finances already paid stay as they are (own capital).
    /// </summary>
    public partial class CfFundingSources : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LND_CF_FUNDINGS",
                columns: table => new
                {
                    FUNDING_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    SOURCE_TYPE_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SUBLIMIT_ID = table.Column<long>(type: "bigint", nullable: true),
                    FACILITY_ID = table.Column<long>(type: "bigint", nullable: true),
                    BANK_ID = table.Column<long>(type: "bigint", nullable: true),
                    FUNDED_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IS_OVERRIDE_REQUIRED = table.Column<bool>(type: "boolean", nullable: false),
                    OVERRIDE_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OVERRIDE_APPROVED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OVERRIDE_APPROVED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PAID_FROM_ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: true),
                    EXECUTED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    EXECUTED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LND_CF_FUNDINGS", x => x.FUNDING_ID);
                    table.ForeignKey(
                        name: "FK_LND_CF_FUNDINGS_LND_LOANS",
                        column: x => x.LOAN_ID,
                        principalTable: "LND_LOANS",
                        principalColumn: "LOAN_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LND_CF_FUNDINGS_LOAN_ID_STATUS_CODE",
                table: "LND_CF_FUNDINGS",
                columns: new[] { "LOAN_ID", "STATUS_CODE" });

            migrationBuilder.CreateIndex(
                name: "IX_LND_CF_FUNDINGS_SUBLIMIT_ID",
                table: "LND_CF_FUNDINGS",
                column: "SUBLIMIT_ID");

            migrationBuilder.AddColumn<long>(name: "LOAN_ID", table: "TRS_SUBLIMIT_MOVEMENTS", type: "bigint", nullable: true);
            migrationBuilder.CreateIndex(name: "IX_TRS_SUBLIMIT_MOVEMENTS_LOAN_ID", table: "TRS_SUBLIMIT_MOVEMENTS", column: "LOAN_ID");

            // the supplier payment rule gets the bank drawdown (journal 2, bank lines only): DR our account at that bank / CR bank borrowings
            // 220101 Bank Facilities - Short Term, as factoring's Treasury rule; a rule that already has a drawdown line is kept
            migrationBuilder.Sql("""
                DO $$
                DECLARE v_borr bigint;
                BEGIN
                  SELECT "ACCOUNT_ID" INTO v_borr FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '220101' AND "IS_ACTIVE" ORDER BY "ACCOUNT_ID" LIMIT 1;
                  IF v_borr IS NULL THEN
                    RAISE NOTICE 'GL account 220101 not found: add the BANK_DRAWDOWN lines to rule CF_SUPPLIER_PAYMENT in Admin Setup.';
                    RETURN;
                  END IF;
                  INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                                 "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                                 "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT er."PRODUCT_EVENT_RULE_ID", NULL, 2, gl.no, gl.dc, 'BANK_DRAWDOWN', gl.src, CASE WHEN gl.src = 'ACCOUNT' THEN v_borr END,
                         gl.descr, true, 'SYSTEM', now(), 1
                    FROM "ADM_PRODUCT_EVENT_RULES" er
                    CROSS JOIN (VALUES (10, 'D', 'BANK_ACCOUNT', 'Bank drawdown received in our account'),
                                       (20, 'C', 'ACCOUNT', 'Bank borrowings')) AS gl(no, dc, src, descr)
                   WHERE er."RULE_CODE" = 'CF_SUPPLIER_PAYMENT'
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" x
                                      WHERE x."PRODUCT_EVENT_RULE_ID" = er."PRODUCT_EVENT_RULE_ID" AND x."AMOUNT_CODE" = 'BANK_DRAWDOWN');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_TRS_SUBLIMIT_MOVEMENTS_LOAN_ID", table: "TRS_SUBLIMIT_MOVEMENTS");
            migrationBuilder.DropColumn(name: "LOAN_ID", table: "TRS_SUBLIMIT_MOVEMENTS");
            migrationBuilder.DropTable(name: "LND_CF_FUNDINGS");
        }
    }
}
