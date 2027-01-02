using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Transactions (agreed with Ahmed, 13 Dec 2026): TXN_TRANSACTIONS, built-in transaction types with fixed GL entries, saved by one user and
    /// approved by another. The GL journal source TRANSACTIONS (copied from TREASURY), the category TXN_CAPITAL_INCREASE (Dr the current
    /// account / Cr 310101 Share Capital) and the tran set counter CAP-TXN-{year}-{number}.
    /// </summary>
    public partial class TxnTransactions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TXN_TRANSACTIONS",
                columns: table => new
                {
                    TRANSACTION_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TRANSACTION_NO = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TYPE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ACCOUNT_ID = table.Column<long>(type: "bigint", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VALUE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    REFERENCE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NOTE = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    STATUS_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    REJECT_REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TXN_TRANSACTIONS", x => x.TRANSACTION_ID);
                    table.ForeignKey(name: "FK_TXN_TRANSACTIONS_TRS_BANK_ACCOUNTS", column: x => x.ACCOUNT_ID, principalTable: "TRS_BANK_ACCOUNTS",
                        principalColumn: "ACCOUNT_ID", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "UQ_TXN_TRANSACTIONS_TRANSACTION_NO", table: "TXN_TRANSACTIONS", column: "TRANSACTION_NO", unique: true);
            migrationBuilder.CreateIndex(name: "IX_TXN_TRANSACTIONS_ACCOUNT_ID", table: "TXN_TRANSACTIONS", column: "ACCOUNT_ID");

            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by     text := 'SYSTEM';
                  v_source bigint;
                BEGIN
                  -- the counter: CAP-TXN-{year}-{number}
                  INSERT INTO "GL_TRAN_SET_SEQUENCES" ("MODULE_CODE", "YEAR_NO", "APP_CODE", "MODULE_NAME_EN", "LAST_NO", "DIGITS", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TXN', extract(year FROM now())::int, 'TXN', 'Transactions', 0, 8, true, v_by, now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" WHERE "MODULE_CODE" = 'TXN');

                  -- the journal source, copied from TREASURY
                  INSERT INTO "GL_JOURNAL_SOURCES" ("SOURCE_CODE", "SOURCE_NAME_EN", "SOURCE_NAME_AR", "SOURCE_GROUP_CODE", "DESCRIPTION", "IS_SYSTEM_SOURCE",
                                                    "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED",
                                                    "IS_DUPLICATE_CHECK", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TRANSACTIONS', 'Transactions', 'المعاملات', "SOURCE_GROUP_CODE", 'Built-in transactions: capital increase and the like', "IS_SYSTEM_SOURCE",
                         "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED", "IS_DUPLICATE_CHECK", true,
                         v_by, now(), 1
                    FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TREASURY'
                     AND NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TRANSACTIONS');
                  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TRANSACTIONS';
                  IF v_source IS NULL THEN
                    RAISE NOTICE 'No journal source TREASURY to copy: source TRANSACTIONS and category TXN_CAPITAL_INCREASE skipped.';
                    RETURN;
                  END IF;

                  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TXN_CAPITAL_INCREASE', 'Capital Increase', 'زيادة رأس المال', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
                         'The owners add capital into our current account: Dr the current account / Cr 310101 Share Capital.', v_by, now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TXN_CAPITAL_INCREASE');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TXN_TRANSACTIONS");
        }
    }
}
