using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The customer's account with us (agreed with Ahmed, 11 Dec 2026): COL_CUSTOMER_ACCOUNTS keeps each customer's own balance (their part of
    /// GL 230104 Customer Unallocated Receipts) and COL_CUSTOMER_ACCOUNT_MOVEMENTS its history. Built here from what was already posted:
    /// bank transfers posted and cheques collected (in), factoring and consumer finance claims paid from them (out).
    /// </summary>
    public partial class ColCustomerAccounts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_CUSTOMER_ACCOUNTS",
                columns: table => new
                {
                    CUSTOMER_ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    BALANCE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LAST_MOVEMENT_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COL_CUSTOMER_ACCOUNTS", x => x.CUSTOMER_ACCOUNT_ID);
                    table.ForeignKey(name: "FK_COL_CUSTOMER_ACCOUNTS_CRM_CLIENTS", column: x => x.CLIENT_ID, principalTable: "CRM_CLIENTS",
                        principalColumn: "CLIENT_ID", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "UQ_COL_CUSTOMER_ACCOUNTS_CLIENT_ID", table: "COL_CUSTOMER_ACCOUNTS", column: "CLIENT_ID", unique: true);

            migrationBuilder.CreateTable(
                name: "COL_CUSTOMER_ACCOUNT_MOVEMENTS",
                columns: table => new
                {
                    MOVEMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CUSTOMER_ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: false),
                    MOVEMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BALANCE_AFTER_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SOURCE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SOURCE_REF = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    REPAYMENT_TXN_ID = table.Column<long>(type: "bigint", nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COL_CUSTOMER_ACCOUNT_MOVEMENTS", x => x.MOVEMENT_ID);
                    table.ForeignKey(name: "FK_COL_CUSTOMER_ACCOUNT_MOVEMENTS_COL_CUSTOMER_ACCOUNTS", column: x => x.CUSTOMER_ACCOUNT_ID,
                        principalTable: "COL_CUSTOMER_ACCOUNTS", principalColumn: "CUSTOMER_ACCOUNT_ID", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(name: "FK_COL_CUSTOMER_ACCOUNT_MOVEMENTS_COL_REPAYMENT_TRANSACTIONS", column: x => x.REPAYMENT_TXN_ID,
                        principalTable: "COL_REPAYMENT_TRANSACTIONS", principalColumn: "REPAYMENT_TXN_ID", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_COL_CUSTOMER_ACCOUNT_MOVEMENTS_CUSTOMER_ACCOUNT_ID_MOVEMENT_DATE", table: "COL_CUSTOMER_ACCOUNT_MOVEMENTS",
                columns: ["CUSTOMER_ACCOUNT_ID", "MOVEMENT_DATE"]);
            migrationBuilder.CreateIndex(name: "IX_COL_CUSTOMER_ACCOUNT_MOVEMENTS_REPAYMENT_TXN_ID", table: "COL_CUSTOMER_ACCOUNT_MOVEMENTS", column: "REPAYMENT_TXN_ID");

            migrationBuilder.Sql(Rebuild);
        }

        /// <summary>The accounts and their history from what was already posted.</summary>
        internal const string Rebuild = """
            CREATE TEMP TABLE m ON COMMIT DROP AS
            SELECT t."CLIENT_ID" AS client, COALESCE(t."APPROVED_AT", t."CREATED_AT")::date AS d, t."RECEIPT_AMOUNT" AS amount, 'COL_BANK_TRANSFER' AS src,
                   t."REPAYMENT_TXN_ID" AS txn, t."REPAYMENT_NUMBER" AS ref, 'Bank transfer received' AS text, t."GL_TRAN_SET_ID" AS ts, 1 AS k, t."REPAYMENT_TXN_ID" AS id
              FROM "COL_REPAYMENT_TRANSACTIONS" t
             WHERE t."BUSINESS_LINE_CODE" = 'FACTORING' AND t."REPAYMENT_METHOD" = 'BANK_TRANSFER' AND t."GL_TRAN_SET_ID" IS NOT NULL
               AND t."STATUS_CODE" NOT IN ('PENDING_APPROVAL', 'CANCELLED', 'REVERSED')
            UNION ALL
            SELECT t."CLIENT_ID", t."TRANSACTION_DATE", s.amount, 'COL_CHEQUES', t."REPAYMENT_TXN_ID", t."REPAYMENT_NUMBER",
                   s.n || ' cheque(s) collected', t."GL_TRAN_SET_ID", 1, t."REPAYMENT_TXN_ID"
              FROM "COL_REPAYMENT_TRANSACTIONS" t
              JOIN (SELECT "REPAYMENT_TXN_ID", sum("SOURCE_AMOUNT") AS amount, count(*) AS n FROM "COL_REPAYMENT_SOURCES"
                     WHERE "SOURCE_TYPE" <> 'CREDIT_BALANCE' GROUP BY "REPAYMENT_TXN_ID") s ON s."REPAYMENT_TXN_ID" = t."REPAYMENT_TXN_ID"
             WHERE t."BUSINESS_LINE_CODE" = 'FACTORING' AND t."REPAYMENT_METHOD" = 'CHEQUE' AND t."GL_TRAN_SET_ID" IS NOT NULL
               AND t."STATUS_CODE" NOT IN ('CANCELLED', 'REVERSED')
            UNION ALL
            SELECT t."CLIENT_ID", p."PAYMENT_DATE", -p."PAYMENT_AMOUNT", 'FCT_CLAIM_PAYMENT', t."REPAYMENT_TXN_ID", t."REPAYMENT_NUMBER",
                   'Claim paid · ' || c."CLAIM_NUMBER", p."GL_TRAN_SET_ID", 2, p."CLAIM_PAYMENT_ID"
              FROM "FCT_CUSTOMER_CLAIM_PAYMENTS" p
              JOIN "FCT_CUSTOMER_CLAIMS" c ON c."CLAIM_ID" = p."CLAIM_ID"
              JOIN "COL_REPAYMENT_TRANSACTIONS" t ON t."REPAYMENT_TXN_ID" = p."REPAYMENT_TXN_ID"
            UNION ALL
            SELECT t."CLIENT_ID", p."PAYMENT_DATE", -p."PAYMENT_AMOUNT", 'CF_CLAIM_PAYMENT', t."REPAYMENT_TXN_ID", t."REPAYMENT_NUMBER",
                   'Claim paid · ' || l."LOAN_NUMBER", p."GL_TRAN_SET_ID", 3, p."CLAIM_PAYMENT_ID"
              FROM "LND_CF_CLAIM_PAYMENTS" p
              JOIN "LND_LOANS" l ON l."LOAN_ID" = p."LOAN_ID"
              JOIN "COL_REPAYMENT_TRANSACTIONS" t ON t."REPAYMENT_TXN_ID" = p."REPAYMENT_TXN_ID";

            INSERT INTO "COL_CUSTOMER_ACCOUNTS" ("CLIENT_ID", "CURRENCY_CODE", "BALANCE_AMOUNT", "LAST_MOVEMENT_DATE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
            SELECT client, 'EGP', sum(amount), max(d), 'SYSTEM', now(), 1 FROM m GROUP BY client;

            INSERT INTO "COL_CUSTOMER_ACCOUNT_MOVEMENTS" ("CUSTOMER_ACCOUNT_ID", "MOVEMENT_DATE", "AMOUNT", "BALANCE_AFTER_AMOUNT", "SOURCE_CODE", "SOURCE_REF",
                                                         "DESCRIPTION", "REPAYMENT_TXN_ID", "GL_TRAN_SET_ID", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
            SELECT a."CUSTOMER_ACCOUNT_ID", m.d, m.amount, sum(m.amount) OVER (PARTITION BY m.client ORDER BY m.d, m.k, m.id ROWS UNBOUNDED PRECEDING),
                   m.src, m.ref, m.text, m.txn, m.ts, 'SYSTEM', now(), 1
              FROM m JOIN "COL_CUSTOMER_ACCOUNTS" a ON a."CLIENT_ID" = m.client
             ORDER BY m.client, m.d, m.k, m.id;
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COL_CUSTOMER_ACCOUNT_MOVEMENTS");
            migrationBuilder.DropTable(name: "COL_CUSTOMER_ACCOUNTS");
        }
    }
}
