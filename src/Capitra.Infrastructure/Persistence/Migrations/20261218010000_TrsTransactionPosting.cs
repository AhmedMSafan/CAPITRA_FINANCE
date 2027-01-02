using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Transactions moved into Treasury › Transaction Posting (agreed with Ahmed, 18 Dec 2026): TXN_TRANSACTIONS becomes TRS_TRANSACTIONS; the journal
    /// categories TXN_CAPITAL_INCREASE and TXN_INSURER_PAYMENT become TRS_CAPITAL_INCREASE and TRS_INSURER_PAYMENT under the source TREASURY; the tran
    /// set counter TXN goes (Treasury's CAP-TRS-{year}-{number} is used); the journal source TRANSACTIONS is removed (switched off while a GL entry
    /// still holds it; the full reset removes it).
    /// </summary>
    public partial class TrsTransactionPosting : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "TXN_TRANSACTIONS" RENAME TO "TRS_TRANSACTIONS";
                ALTER TABLE "TRS_TRANSACTIONS" RENAME CONSTRAINT "PK_TXN_TRANSACTIONS" TO "PK_TRS_TRANSACTIONS";
                ALTER TABLE "TRS_TRANSACTIONS" RENAME CONSTRAINT "FK_TXN_TRANSACTIONS_TRS_BANK_ACCOUNTS" TO "FK_TRS_TRANSACTIONS_TRS_BANK_ACCOUNTS";
                ALTER INDEX "UQ_TXN_TRANSACTIONS_TRANSACTION_NO" RENAME TO "UQ_TRS_TRANSACTIONS_TRANSACTION_NO";
                ALTER INDEX "IX_TXN_TRANSACTIONS_ACCOUNT_ID" RENAME TO "IX_TRS_TRANSACTIONS_ACCOUNT_ID";
                ALTER SEQUENCE IF EXISTS "TXN_TRANSACTIONS_TRANSACTION_ID_seq" RENAME TO "TRS_TRANSACTIONS_TRANSACTION_ID_seq";

                DO $$
                DECLARE
                  v_by       text := 'SYSTEM';
                  v_treasury bigint;
                BEGIN
                  DELETE FROM "GL_TRAN_SET_SEQUENCES" WHERE "MODULE_CODE" = 'TXN';
                  SELECT "SOURCE_ID" INTO v_treasury FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TREASURY';
                  IF v_treasury IS NULL THEN
                    RAISE NOTICE 'No journal source TREASURY: categories TRS_CAPITAL_INCREASE and TRS_INSURER_PAYMENT skipped.';
                  ELSE
                    UPDATE "GL_JOURNAL_CATEGORIES" SET "CATEGORY_CODE" = 'TRS_' || substr("CATEGORY_CODE", 5), "DEFAULT_SOURCE_ID" = v_treasury,
                           "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "CATEGORY_CODE" IN ('TXN_CAPITAL_INCREASE', 'TXN_INSURER_PAYMENT');
                    INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                         "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                         "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                    SELECT x.code, x.name_en, x.name_ar, 'SOURCE_ACCOUNTING', v_treasury, false, false, true, true, x.descr, v_by, now(), 1
                      FROM (VALUES ('TRS_CAPITAL_INCREASE', 'Capital Increase', 'زيادة رأس المال',
                                    'The owners add capital into our current account: Dr the current account / Cr 310101 Share Capital.'),
                                   ('TRS_INSURER_PAYMENT', 'Insurance Premium to Insurer', 'سداد أقساط التأمين لشركة التأمين',
                                    'The insurance premiums collected from customers, paid to the insurer: Dr 230803 Insurance payable / Cr the current account.'))
                           AS x(code, name_en, name_ar, descr)
                     WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" c WHERE c."CATEGORY_CODE" = x.code);
                  END IF;
                END $$;
                """);
            // the journal source TRANSACTIONS is no longer kept: removed, or switched off while a GL entry holds it
            migrationBuilder.Sql(FinalNamingCleanup.OldSourcesSql);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
