using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Transaction posting: Insurance premium to insurer (Ahmed, 16 Dec 2026), Dr 230803 Insurance payable / Cr the current account. Its GL
    /// journal category TXN_INSURER_PAYMENT, under the source TRANSACTIONS.
    /// </summary>
    public partial class TxnInsurerPayment : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE v_source bigint;
                BEGIN
                  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TRANSACTIONS';
                  IF v_source IS NULL THEN
                    RAISE NOTICE 'No journal source TRANSACTIONS: category TXN_INSURER_PAYMENT skipped.';
                    RETURN;
                  END IF;
                  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TXN_INSURER_PAYMENT', 'Insurance Premium to Insurer', 'سداد أقساط التأمين لشركة التأمين', 'SOURCE_ACCOUNTING', v_source,
                         false, false, true, true,
                         'The premiums collected from customers, paid to the insurer: Dr 230803 Insurance payable / Cr the current account.', 'SYSTEM', now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TXN_INSURER_PAYMENT');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""DELETE FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TXN_INSURER_PAYMENT';""");
    }
}
