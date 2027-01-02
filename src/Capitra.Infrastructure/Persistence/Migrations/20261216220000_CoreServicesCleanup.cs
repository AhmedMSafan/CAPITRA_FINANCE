using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Core services cleaned up in the database to match the screens (agreed with Ahmed, 16 Dec 2026):
    /// <list type="bullet">
    /// <item>product TREASURY_FUNDING "Treasury Funding" becomes TREASURY "Treasury", and every stored reference to it (Treasury bank rules and
    /// sublimit scopes by product, GL auto-accounting rule sets and account lookup lines);</item>
    /// <item>the core services' products (TREASURY, COLLECTION, CHEQUE_WALLET) no longer say FACTORING: each gets its own business line, kept in
    /// the database only (inactive, so no screen lists it), and is marked a core module.</item>
    /// </list>
    /// GL entries already posted are not changed.
    /// </summary>
    public partial class CoreServicesCleanup : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by text := 'SYSTEM';
                BEGIN
                  INSERT INTO "ADM_LKP_BUSINESS_LINES" ("CODE", "NAME_EN", "NAME_AR", "DESCRIPTION", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT v.code, v.en, v.ar, 'Core service, not a business line: used by its product in the database only.', 90, false, v_by, now(), 1
                    FROM (VALUES ('TREASURY', 'Treasury', 'الخزينة'), ('COLLECTION', 'Collection', 'التحصيل'),
                                 ('CHEQUE_WALLET', 'Cheques Wallet', 'محفظة الشيكات')) AS v(code, en, ar)
                   WHERE NOT EXISTS (SELECT 1 FROM "ADM_LKP_BUSINESS_LINES" b WHERE b."CODE" = v.code);

                  IF EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'TREASURY_FUNDING')
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'TREASURY') THEN
                    UPDATE "ADM_PRODUCTS" SET "PRODUCT_CODE" = 'TREASURY', "PRODUCT_NAME_EN" = 'Treasury', "PRODUCT_NAME_AR" = 'الخزينة',
                           "PRODUCT_TYPE_CODE" = 'TREASURY', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_CODE" = 'TREASURY_FUNDING';
                    UPDATE "TRS_BANK_RULES" SET "SUBJECT_VALUE" = 'TREASURY', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "SUBJECT_TYPE_CODE" = 'PRODUCT' AND "SUBJECT_VALUE" = 'TREASURY_FUNDING';
                    UPDATE "TRS_SUBLIMIT_SCOPES" SET "SCOPE_VALUE" = 'TREASURY', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "SCOPE_TYPE_CODE" = 'PRODUCT' AND "SCOPE_VALUE" = 'TREASURY_FUNDING';
                    UPDATE "GL_AUTO_ACCOUNTING_RULE_SETS" SET "PRODUCT_CODE" = 'TREASURY', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_CODE" = 'TREASURY_FUNDING';
                    UPDATE "GL_ACCOUNTING_ACCOUNT_LOOKUP_LINES" SET "PRODUCT_CODE" = 'TREASURY', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_CODE" = 'TREASURY_FUNDING';
                  END IF;

                  UPDATE "ADM_PRODUCTS" SET "BUSINESS_LINE_CODE" = "PRODUCT_CODE", "IS_CORE_MODULE" = true,
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "PRODUCT_CODE" IN ('TREASURY', 'COLLECTION', 'CHEQUE_WALLET')
                     AND ("BUSINESS_LINE_CODE" IS DISTINCT FROM "PRODUCT_CODE" OR NOT "IS_CORE_MODULE");
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
