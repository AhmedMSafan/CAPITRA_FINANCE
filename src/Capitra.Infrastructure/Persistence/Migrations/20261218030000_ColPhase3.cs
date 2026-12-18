using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collections Phase 3 (agreed with Ahmed, 18 Dec 2026, Previews 32 to 35): COL_ASSIGN_RULES (automatic assignment), COL_VISITS (field visits),
    /// COL_REPOSSESSIONS (repossession of consumer finance goods), LND_PRODUCT_VERSIONS.RESALE_SURPLUS_CODE (a resale surplus goes to the customer,
    /// the default, or our income), and the GL accounts 510106 Finance Resale Losses (copied from 510105) and 410806 Consumer Finance Resale Surplus
    /// Income (copied from 410801).
    /// </summary>
    public partial class ColPhase3 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_ASSIGN_RULES",
                columns: table => new
                {
                    RULE_ID = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ORDER_NO = table.Column<int>(type: "integer", nullable: false),
                    RULE_NAME = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DAYS_FROM = table.Column<int>(type: "integer", nullable: true),
                    DAYS_TO = table.Column<int>(type: "integer", nullable: true),
                    AMOUNT_FROM = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    AMOUNT_TO = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    PRODUCT_CODE = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    GOVERNORATES = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    COLLECTORS = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PICK_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    MAX_PER_COLLECTOR = table.Column<int>(type: "integer", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "boolean", nullable: false),
                    IS_APPROVED = table.Column<bool>(type: "boolean", nullable: false),
                    LAST_PICKED = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PENDING_JSON = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    PENDING_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PENDING_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    APPROVED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    APPROVED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_ASSIGN_RULES", x => x.RULE_ID));

            migrationBuilder.CreateTable(
                name: "COL_VISITS",
                columns: table => new
                {
                    VISIT_ID = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    VISIT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    COLLECTOR_USER_NAME = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ADDRESS = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NOTE = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OUTCOME_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    RESULT_NOTE = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DONE_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DONE_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_VISITS", x => x.VISIT_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_VISITS_LOAN_ID", table: "COL_VISITS", column: "LOAN_ID");
            migrationBuilder.CreateIndex(name: "IX_COL_VISITS_COLLECTOR_USER_NAME", table: "COL_VISITS", column: "COLLECTOR_USER_NAME");

            migrationBuilder.CreateTable(
                name: "COL_REPOSSESSIONS",
                columns: table => new
                {
                    REPOSSESSION_ID = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OPENED_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DECISION_COMMENT = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    REPOSSESSED_ON = table.Column<DateOnly>(type: "date", nullable: true),
                    OWED_AT_REPOSSESSION = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    TAKEN_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    STORAGE = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CONDITION_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ESTIMATED_VALUE = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    SALE_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    BUYER = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SALE_PRICE = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: true),
                    SURPLUS_RULE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    SALE_STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SALE_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SALE_APPROVED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SALE_APPROVED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RESALE_LOSS = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    SURPLUS = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_REPOSSESSIONS", x => x.REPOSSESSION_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_REPOSSESSIONS_LOAN_ID", table: "COL_REPOSSESSIONS", column: "LOAN_ID");

            migrationBuilder.AddColumn<string>(name: "RESALE_SURPLUS_CODE", table: "LND_PRODUCT_VERSIONS", type: "character varying(10)", maxLength: 10,
                nullable: false, defaultValue: "CUSTOMER");

            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by   text := 'SYSTEM';
                  v_tmpl record;
                  v_sv   record;
                  acct   record;
                BEGIN
                  FOR acct IN SELECT * FROM (VALUES
                      ('510106', 'Finance Resale Losses', 'خسائر إعادة بيع السلع المستردة', 'What the sale of repossessed goods brings in less than the finance owed.', 106, '510105'),
                      ('410806', 'Consumer Finance Resale Surplus Income', 'إيراد فائض إعادة بيع السلع المستردة', 'What the sale of repossessed goods brings in above the finance owed, when kept as income.', 4114, '410801'))
                      AS t(code, en, ar, descr, sort, tmpl)
                  LOOP
                    SELECT * INTO v_tmpl FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = acct.tmpl AND "IS_ACTIVE" ORDER BY "ACCOUNT_ID" LIMIT 1;
                    IF v_tmpl."ACCOUNT_ID" IS NULL THEN
                      RAISE NOTICE 'GL account % to copy is missing: % not added.', acct.tmpl, acct.code;
                      CONTINUE;
                    END IF;
                    IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = v_tmpl."COA_ID" AND "ACCOUNT_CODE" = acct.code) THEN
                      CONTINUE;
                    END IF;
                    SELECT * INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = v_tmpl."ACCOUNT_SEGMENT_VALUE_ID";
                    IF v_sv."SEGMENT_VALUE_ID" IS NOT NULL THEN
                      INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                                           "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                                           "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                      SELECT v_sv."COA_SEGMENT_ID", acct.code, acct.en, acct.ar, acct.descr, v_sv."PARENT_VALUE_ID", false, true, true, v_sv."EFFECTIVE_START_DATE", acct.sort, v_by, now(), 1
                       WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = v_sv."COA_SEGMENT_ID" AND x."VALUE_CODE" = acct.code);
                    END IF;
                    INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                                               "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                                               "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                                               "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                                               "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                    VALUES (v_tmpl."COA_ID", acct.code, acct.en, acct.ar, acct.descr, v_tmpl."PARENT_ACCOUNT_ID",
                            (SELECT "SEGMENT_VALUE_ID" FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = v_sv."COA_SEGMENT_ID" AND x."VALUE_CODE" = acct.code),
                            v_tmpl."ACCOUNT_TYPE", v_tmpl."NORMAL_BALANCE", v_tmpl."FINANCIAL_STATEMENT_CLASS", v_tmpl."CASH_FLOW_CLASS",
                            false, true, v_tmpl."IS_CONTROL_ACCOUNT", v_tmpl."IS_RECONCILIATION", v_tmpl."IS_BRANCH_REQUIRED",
                            v_tmpl."IS_COST_CENTER_REQUIRED", v_tmpl."IS_BUSINESS_LINE_REQUIRED", v_tmpl."IS_MANUAL_JOURNAL_ALLOWED", v_tmpl."IS_SUBLEDGER_POSTING_ALLOWED",
                            v_tmpl."IS_CURRENCY_REVALUATION", false, true, v_tmpl."EFFECTIVE_START_DATE", acct.sort, v_by, now(), 1);
                  END LOOP;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "RESALE_SURPLUS_CODE", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropTable(name: "COL_REPOSSESSIONS");
            migrationBuilder.DropTable(name: "COL_VISITS");
            migrationBuilder.DropTable(name: "COL_ASSIGN_RULES");
        }
    }
}
