using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Business lines cleaned up to match the screens (agreed with Ahmed, 16 Dec 2026):
    /// <list type="bullet">
    /// <item>Microfinance (line MICROFINANCE, licence MF) and Leasing (line LEASING) are removed: their line, products, product rules and terms,
    /// MF parameter values, the LEASING journal source and period statuses, the GL business lines and the Treasury rules on them. Anything a
    /// finance or a posted GL entry uses is kept and named in a notice (only switched off);</item>
    /// <item>journal source FACTORING is named "Factoring" (not "FINOVA Factoring Subledger");</item>
    /// <item>product SCR_SERVICES becomes SCREENING, and its stored references;</item>
    /// <item>GL transaction set codes: CHW belongs to Cheques Wallet (not FCT); Consumer Goods Finance (CONSUMER_GOODS_FINANCE) posts under its
    /// own code CGF; LND ("Retail Lending") and CFL are kept for the numbers already given but no longer used.</item>
    /// </list>
    /// GL entries already posted are not changed.
    /// </summary>
    public partial class BusinessLinesCleanup : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by   text := 'SYSTEM';
                  v_year int := extract(year FROM now())::int;
                  v_line text;
                BEGIN
                  -- Factoring's journal source name
                  UPDATE "GL_JOURNAL_SOURCES" SET "SOURCE_NAME_EN" = 'Factoring', "SOURCE_NAME_AR" = 'التخصيم',
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "SOURCE_CODE" = 'FACTORING' AND "SOURCE_NAME_EN" IS DISTINCT FROM 'Factoring';

                  -- Screening's product code
                  IF EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'SCR_SERVICES')
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'SCREENING') THEN
                    UPDATE "ADM_PRODUCTS" SET "PRODUCT_CODE" = 'SCREENING', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_CODE" = 'SCR_SERVICES';
                    UPDATE "TRS_BANK_RULES" SET "SUBJECT_VALUE" = 'SCREENING' WHERE "SUBJECT_TYPE_CODE" = 'PRODUCT' AND "SUBJECT_VALUE" = 'SCR_SERVICES';
                    UPDATE "TRS_SUBLIMIT_SCOPES" SET "SCOPE_VALUE" = 'SCREENING' WHERE "SCOPE_TYPE_CODE" = 'PRODUCT' AND "SCOPE_VALUE" = 'SCR_SERVICES';
                    UPDATE "GL_AUTO_ACCOUNTING_RULE_SETS" SET "PRODUCT_CODE" = 'SCREENING' WHERE "PRODUCT_CODE" = 'SCR_SERVICES';
                    UPDATE "GL_ACCOUNTING_ACCOUNT_LOOKUP_LINES" SET "PRODUCT_CODE" = 'SCREENING' WHERE "PRODUCT_CODE" = 'SCR_SERVICES';
                  END IF;

                  -- GL transaction set codes
                  UPDATE "GL_TRAN_SET_SEQUENCES" SET "APP_CODE" = 'CHW', "MODULE_NAME_EN" = 'Cheques Wallet', "MODULE_NAME_AR" = 'محفظة الشيكات',
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "MODULE_CODE" = 'CHW' AND "APP_CODE" IS DISTINCT FROM 'CHW';
                  IF EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE')
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "GL_TRAN_SET_CODE" = 'CGF' AND "PRODUCT_CODE" <> 'CONSUMER_GOODS_FINANCE') THEN
                    UPDATE "ADM_PRODUCTS" SET "GL_TRAN_SET_CODE" = 'CGF', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE' AND "GL_TRAN_SET_CODE" IS DISTINCT FROM 'CGF';
                    INSERT INTO "GL_TRAN_SET_SEQUENCES" ("MODULE_CODE", "YEAR_NO", "APP_CODE", "MODULE_NAME_EN", "MODULE_NAME_AR", "LAST_NO", "DIGITS", "IS_ACTIVE",
                                                         "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                    SELECT 'CGF', v_year, 'LND', 'Consumer Goods Finance', 'تمويل السلع الاستهلاكية', 0, 8, true, v_by, now(), 1
                     WHERE NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" WHERE "MODULE_CODE" = 'CGF');
                  END IF;
                  UPDATE "GL_TRAN_SET_SEQUENCES" SET "IS_ACTIVE" = false,
                         "MODULE_NAME_EN" = CASE "MODULE_CODE" WHEN 'LND' THEN 'Consumer finance (numbers before CGF)' ELSE 'Consumer finance claims (numbers before CGF)' END,
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "MODULE_CODE" IN ('LND', 'CFL') AND "IS_ACTIVE";

                  -- Microfinance and Leasing
                  FOREACH v_line IN ARRAY ARRAY['MICROFINANCE', 'LEASING'] LOOP
                    IF EXISTS (SELECT 1 FROM "LND_LOANS" l JOIN "ADM_PRODUCTS" p ON p."PRODUCT_ID" = l."PRODUCT_ID" WHERE p."BUSINESS_LINE_CODE" = v_line)
                       OR (v_line = 'MICROFINANCE' AND EXISTS (SELECT 1 FROM "LND_LOANS" WHERE "LICENCE_CODE" = 'MF')) THEN
                      UPDATE "ADM_PRODUCTS" SET "IS_ACTIVE" = false WHERE "BUSINESS_LINE_CODE" = v_line;
                      UPDATE "ADM_LKP_BUSINESS_LINES" SET "IS_ACTIVE" = false WHERE "CODE" = v_line;
                      RAISE NOTICE 'Business line % kept (switched off): finances use its products.', v_line;
                    ELSE
                      BEGIN
                        DELETE FROM "ADM_PRODUCT_ACTIONS" WHERE "PRODUCT_ID" IN (SELECT "PRODUCT_ID" FROM "ADM_PRODUCTS" WHERE "BUSINESS_LINE_CODE" = v_line);
                        DELETE FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" WHERE "PRODUCT_EVENT_RULE_ID" IN (SELECT r."PRODUCT_EVENT_RULE_ID" FROM "ADM_PRODUCT_EVENT_RULES" r
                          JOIN "ADM_PRODUCTS" p ON p."PRODUCT_ID" = r."PRODUCT_ID" WHERE p."BUSINESS_LINE_CODE" = v_line);
                        DELETE FROM "ADM_PRODUCT_EVENT_RULE_CHARGES" WHERE "PRODUCT_EVENT_RULE_ID" IN (SELECT r."PRODUCT_EVENT_RULE_ID" FROM "ADM_PRODUCT_EVENT_RULES" r
                          JOIN "ADM_PRODUCTS" p ON p."PRODUCT_ID" = r."PRODUCT_ID" WHERE p."BUSINESS_LINE_CODE" = v_line);
                        DELETE FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" IN (SELECT "PRODUCT_ID" FROM "ADM_PRODUCTS" WHERE "BUSINESS_LINE_CODE" = v_line);
                        DELETE FROM "LND_PRODUCT_VERSIONS" WHERE "PRODUCT_ID" IN (SELECT "PRODUCT_ID" FROM "ADM_PRODUCTS" WHERE "BUSINESS_LINE_CODE" = v_line);
                        DELETE FROM "ADM_PRODUCTS" WHERE "BUSINESS_LINE_CODE" = v_line;
                        DELETE FROM "ADM_LKP_BUSINESS_LINES" WHERE "CODE" = v_line;
                      EXCEPTION WHEN foreign_key_violation OR restrict_violation THEN
                        UPDATE "ADM_PRODUCTS" SET "IS_ACTIVE" = false WHERE "BUSINESS_LINE_CODE" = v_line;
                        UPDATE "ADM_LKP_BUSINESS_LINES" SET "IS_ACTIVE" = false WHERE "CODE" = v_line;
                        RAISE NOTICE 'Business line % kept (switched off): %', v_line, SQLERRM;
                      END;
                    END IF;

                    -- what refers to the line by its code
                    DELETE FROM "TRS_BANK_RULES" WHERE "SUBJECT_TYPE_CODE" = 'BUSINESS_LINE' AND "SUBJECT_VALUE" = v_line;
                    DELETE FROM "TRS_SUBLIMIT_SCOPES" s WHERE s."SCOPE_TYPE_CODE" = 'BUSINESS_LINE' AND s."SCOPE_VALUE" = v_line
                       AND EXISTS (SELECT 1 FROM "TRS_SUBLIMIT_SCOPES" o WHERE o."SUBLIMIT_ID" = s."SUBLIMIT_ID" AND o."SCOPE_ID" <> s."SCOPE_ID");
                    IF EXISTS (SELECT 1 FROM "TRS_SUBLIMIT_SCOPES" WHERE "SCOPE_TYPE_CODE" = 'BUSINESS_LINE' AND "SCOPE_VALUE" = v_line) THEN
                      RAISE NOTICE 'A Treasury sublimit is scoped to % only: kept, change it in Treasury.', v_line;
                    END IF;
                    BEGIN
                      DELETE FROM "FIN_BUSINESS_LINES" WHERE "BUSINESS_LINE_CODE" = v_line;
                    EXCEPTION WHEN foreign_key_violation OR restrict_violation THEN
                      RAISE NOTICE 'GL business line % kept: %', v_line, SQLERRM;
                    END;
                  END LOOP;

                  DELETE FROM "LND_PARAMETER_VALUES" WHERE "SCOPE_CODE" = 'MF'
                     AND NOT EXISTS (SELECT 1 FROM "LND_LOANS" WHERE "LICENCE_CODE" = 'MF');
                  DELETE FROM "GL_PERIOD_SOURCE_STATUSES" WHERE "SOURCE_CODE" = 'LEASING';
                  BEGIN
                    DELETE FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'LEASING';
                  EXCEPTION WHEN foreign_key_violation OR restrict_violation THEN
                    UPDATE "GL_JOURNAL_SOURCES" SET "IS_ACTIVE" = false WHERE "SOURCE_CODE" = 'LEASING';
                    RAISE NOTICE 'Journal source LEASING kept (switched off): %', SQLERRM;
                  END;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
