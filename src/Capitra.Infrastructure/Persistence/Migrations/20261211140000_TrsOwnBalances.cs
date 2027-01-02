using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Own balances (agreed with Ahmed, 11 Dec 2026): the GL keeps the consolidated balance; each current account keeps its own
    /// (TRS_BANK_ACCOUNTS.CURRENT_BALANCE, with its history in TRS_BANK_ACCOUNT_MOVEMENTS), each tranche its own outstanding and interest
    /// due, and each facility its own limit fee due, all updated with the GL posting. They are rebuilt here from what was already posted.
    /// </summary>
    public partial class TrsOwnBalances : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "OUTSTANDING_AMOUNT", table: "TRS_FACILITY_TRANCHES", type: "numeric(18,3)", precision: 18, scale: 3,
                nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "INTEREST_DUE_AMOUNT", table: "TRS_FACILITY_TRANCHES", type: "numeric(18,2)", precision: 18, scale: 2,
                nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "LIMIT_FEE_DUE_AMOUNT", table: "TRS_CREDIT_FACILITIES", type: "numeric(18,2)", precision: 18, scale: 2,
                nullable: false, defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "TRS_BANK_ACCOUNT_MOVEMENTS",
                columns: table => new
                {
                    MOVEMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: false),
                    MOVEMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    BALANCE_AFTER_AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    SOURCE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SOURCE_REF = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRS_BANK_ACCOUNT_MOVEMENTS", x => x.MOVEMENT_ID);
                    table.ForeignKey(
                        name: "FK_TRS_BANK_ACCOUNT_MOVEMENTS_TRS_BANK_ACCOUNTS",
                        column: x => x.ACCOUNT_ID,
                        principalTable: "TRS_BANK_ACCOUNTS",
                        principalColumn: "ACCOUNT_ID",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_TRS_BANK_ACCOUNT_MOVEMENTS_ACCOUNT_ID_MOVEMENT_DATE", table: "TRS_BANK_ACCOUNT_MOVEMENTS",
                columns: ["ACCOUNT_ID", "MOVEMENT_DATE"]);

            migrationBuilder.Sql(Rebuild);
        }

        /// <summary>The own balances from what was already posted: active tranches, executed Treasury payments and confirmed supplier transfers.</summary>
        internal const string Rebuild = """
            UPDATE "TRS_FACILITY_TRANCHES" SET "OUTSTANDING_AMOUNT" = "TRANCHE_AMOUNT" WHERE "STATUS_CODE" = 'ACTIVE';
            UPDATE "TRS_FACILITY_TRANCHES" t SET "INTEREST_DUE_AMOUNT" = a.total
              FROM (SELECT "TRANCHE_ID", sum("INTEREST_AMOUNT") AS total FROM "TRS_TRANCHE_ACCRUALS" GROUP BY "TRANCHE_ID") a
             WHERE a."TRANCHE_ID" = t."TRANCHE_ID";
            UPDATE "TRS_CREDIT_FACILITIES" f SET "LIMIT_FEE_DUE_AMOUNT" = a.total
              FROM (SELECT "FACILITY_ID", sum("FEE_AMOUNT") AS total FROM "TRS_FACILITY_FEE_ACCRUALS" GROUP BY "FACILITY_ID") a
             WHERE a."FACILITY_ID" = f."FACILITY_ID";

            WITH m AS (
                SELECT t."ACCOUNT_ID", t."RELEASED_DATE" AS d, t."TRANCHE_AMOUNT" AS amount, 'TRS_TRANCHE' AS src,
                       f."FACILITY_REF" || ' / ' || t."TRANCHE_NAME" AS ref, t."TRANCHE_NAME" || ' received - ' || f."FACILITY_REF" AS text,
                       t."GL_TRAN_SET_ID" AS ts, 1 AS k, t."TRANCHE_ID" AS id
                  FROM "TRS_FACILITY_TRANCHES" t JOIN "TRS_CREDIT_FACILITIES" f ON f."FACILITY_ID" = t."FACILITY_ID"
                 WHERE t."STATUS_CODE" = 'ACTIVE' AND t."ACCOUNT_ID" IS NOT NULL AND t."RELEASED_DATE" IS NOT NULL
                UNION ALL
                SELECT x."PAID_FROM_ACCOUNT_ID", COALESCE(x."EXECUTED_AT", x."CHANGED_AT")::date, x."FUNDED_AMOUNT", 'BANK_DRAWDOWN', d."DISBURSEMENT_NUMBER",
                       'Bank drawdown for disbursement ' || d."DISBURSEMENT_NUMBER", x."GL_TRAN_SET_ID", 2, x."FUNDING_ID"
                  FROM "TRS_DISBURSEMENT_FUNDINGS" x JOIN "FCT_DISBURSEMENTS" d ON d."DISBURSEMENT_ID" = x."DISBURSEMENT_ID"
                 WHERE x."STATUS_CODE" = 'EXECUTED' AND x."SOURCE_TYPE_CODE" = 'BANK' AND x."PAID_FROM_ACCOUNT_ID" IS NOT NULL
                   AND x."GL_TRAN_SET_ID" IS NOT NULL AND x."FUNDED_AMOUNT" <> 0
                UNION ALL
                SELECT x."PAID_FROM_ACCOUNT_ID", COALESCE(x."EXECUTED_AT", x."CHANGED_AT")::date, -x."FUNDED_AMOUNT", 'FCT_DISBURSE', d."DISBURSEMENT_NUMBER",
                       'Paid out - disbursement ' || d."DISBURSEMENT_NUMBER", x."GL_TRAN_SET_ID", 3, x."FUNDING_ID"
                  FROM "TRS_DISBURSEMENT_FUNDINGS" x JOIN "FCT_DISBURSEMENTS" d ON d."DISBURSEMENT_ID" = x."DISBURSEMENT_ID"
                 WHERE x."STATUS_CODE" = 'EXECUTED' AND x."PAID_FROM_ACCOUNT_ID" IS NOT NULL AND x."GL_TRAN_SET_ID" IS NOT NULL AND x."FUNDED_AMOUNT" <> 0
                   AND NOT EXISTS (SELECT 1 FROM "TRS_SUPPLIER_TRANSFERS" s WHERE s."DISBURSEMENT_ID" = x."DISBURSEMENT_ID")
                UNION ALL
                SELECT s."PAID_FROM_ACCOUNT_ID", COALESCE(s."CONFIRMED_AT", s."SENT_AT")::date, -s."AMOUNT", 'RF_TRANSFER', d."DISBURSEMENT_NUMBER",
                       'Transfer to ' || s."SUPPLIER_NAME" || ' - ' || d."DISBURSEMENT_NUMBER", s."GL_TRAN_SET_ID", 4, s."TRANSFER_ID"
                  FROM "TRS_SUPPLIER_TRANSFERS" s JOIN "FCT_DISBURSEMENTS" d ON d."DISBURSEMENT_ID" = s."DISBURSEMENT_ID"
                 WHERE s."GL_TRAN_SET_ID" IS NOT NULL AND s."AMOUNT" <> 0)
            INSERT INTO "TRS_BANK_ACCOUNT_MOVEMENTS" ("ACCOUNT_ID", "MOVEMENT_DATE", "AMOUNT", "BALANCE_AFTER_AMOUNT", "SOURCE_CODE", "SOURCE_REF",
                   "DESCRIPTION", "GL_TRAN_SET_ID", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
            SELECT "ACCOUNT_ID", d, amount, sum(amount) OVER (PARTITION BY "ACCOUNT_ID" ORDER BY d, k, id), src, left(ref, 100), left(text, 240), ts,
                   'MIGRATION', now(), 0
              FROM m ORDER BY "ACCOUNT_ID", d, k, id;

            UPDATE "TRS_BANK_ACCOUNTS" a SET "CURRENT_BALANCE" = COALESCE((SELECT sum(m."AMOUNT") FROM "TRS_BANK_ACCOUNT_MOVEMENTS" m
                                                                         WHERE m."ACCOUNT_ID" = a."ACCOUNT_ID"), 0);
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TRS_BANK_ACCOUNT_MOVEMENTS");
            migrationBuilder.DropColumn(name: "OUTSTANDING_AMOUNT", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "INTEREST_DUE_AMOUNT", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "LIMIT_FEE_DUE_AMOUNT", table: "TRS_CREDIT_FACILITIES");
        }
    }
}
