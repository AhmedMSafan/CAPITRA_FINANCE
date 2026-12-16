using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The last naming clean-up (Ahmed, 16 Dec 2026: no old terms, no unused data):
    /// <list type="bullet">
    /// <item>reverse factoring is a product of business line FACTORING, not a business line: Treasury rules on business line REVERSE_FACTORING
    /// become rules on product REVERSE_FACTORING, sublimit scopes become FACTORING; SUBSIDIZED_MORTGAGE (not a business line) becomes MORTGAGE;
    /// their chart-of-accounts values and GL business lines are switched off or removed;</item>
    /// <item>journal source LENDING (Retail Lending) is merged into CONSUMER_FINANCE, its categories named Consumer Finance ...;</item>
    /// <item>journal sources CAPITRA does not use (old FINOVA ones such as CASH and FA) and their unused categories are removed; one still used
    /// by a GL entry is switched off and removed by the reset script once the entries are gone.</item>
    /// </list>
    /// </summary>
    public partial class FinalNamingCleanup : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by  text := 'SYSTEM';
                  v_cf  bigint;
                  v_old bigint;
                BEGIN
                  -- reverse factoring is a product; subsidized mortgage is mortgage
                  UPDATE "TRS_BANK_RULES" SET "SUBJECT_TYPE_CODE" = 'PRODUCT'
                   WHERE "SUBJECT_TYPE_CODE" = 'BUSINESS_LINE' AND "SUBJECT_VALUE" = 'REVERSE_FACTORING';
                  UPDATE "TRS_BANK_RULES" SET "SUBJECT_VALUE" = 'MORTGAGE'
                   WHERE "SUBJECT_TYPE_CODE" = 'BUSINESS_LINE' AND "SUBJECT_VALUE" = 'SUBSIDIZED_MORTGAGE';
                  DELETE FROM "TRS_SUBLIMIT_SCOPES" s
                   WHERE s."SCOPE_TYPE_CODE" = 'BUSINESS_LINE' AND s."SCOPE_VALUE" IN ('REVERSE_FACTORING', 'SUBSIDIZED_MORTGAGE')
                     AND EXISTS (SELECT 1 FROM "TRS_SUBLIMIT_SCOPES" o WHERE o."SUBLIMIT_ID" = s."SUBLIMIT_ID" AND o."SCOPE_TYPE_CODE" = 'BUSINESS_LINE'
                                  AND o."SCOPE_VALUE" = CASE s."SCOPE_VALUE" WHEN 'REVERSE_FACTORING' THEN 'FACTORING' ELSE 'MORTGAGE' END);
                  UPDATE "TRS_SUBLIMIT_SCOPES" SET "SCOPE_VALUE" = CASE "SCOPE_VALUE" WHEN 'REVERSE_FACTORING' THEN 'FACTORING' ELSE 'MORTGAGE' END
                   WHERE "SCOPE_TYPE_CODE" = 'BUSINESS_LINE' AND "SCOPE_VALUE" IN ('REVERSE_FACTORING', 'SUBSIDIZED_MORTGAGE');
                  UPDATE "GL_COA_SEGMENT_VALUES" sv SET "IS_ENABLED" = false, "IS_POSTING_ALLOWED" = false, "UPDATED_BY" = v_by, "UPDATED_AT" = now(),
                         "ROW_VERSION" = sv."ROW_VERSION" + 1
                    FROM "GL_COA_SEGMENTS" s
                   WHERE s."COA_SEGMENT_ID" = sv."COA_SEGMENT_ID" AND s."SEGMENT_CODE" = 'BUSINESS_LINE'
                     AND sv."VALUE_CODE" IN ('REVERSE_FACTORING', 'SUBSIDIZED_MORTGAGE') AND (sv."IS_ENABLED" OR sv."IS_POSTING_ALLOWED");
                  BEGIN
                    DELETE FROM "FIN_BUSINESS_LINES" WHERE "BUSINESS_LINE_CODE" IN ('REVERSE_FACTORING', 'SUBSIDIZED_MORTGAGE', 'MICROFINANCE', 'LEASING');
                  EXCEPTION WHEN foreign_key_violation OR restrict_violation THEN
                    RAISE NOTICE 'GL business lines kept: %', SQLERRM;
                  END;

                  -- LENDING (Retail Lending) merged into CONSUMER_FINANCE
                  SELECT "SOURCE_ID" INTO v_cf FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';
                  SELECT "SOURCE_ID" INTO v_old FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'LENDING';
                  IF v_cf IS NOT NULL AND v_old IS NOT NULL THEN
                    UPDATE "GL_JOURNAL_CATEGORIES" SET "DEFAULT_SOURCE_ID" = v_cf, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "DEFAULT_SOURCE_ID" = v_old;
                    UPDATE "ADM_PRODUCT_EVENT_RULES" SET "JOURNAL_SOURCE_ID" = v_cf, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "JOURNAL_SOURCE_ID" = v_old;
                  END IF;
                  UPDATE "GL_JOURNAL_CATEGORIES" c SET "CATEGORY_NAME_EN" = v.en, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = c."ROW_VERSION" + 1
                    FROM (VALUES ('LND_DISBURSEMENT', 'Consumer Finance Disbursement'), ('LND_RECEIPT', 'Consumer Finance Receipt'),
                                 ('LND_EOD', 'Consumer Finance End of Day'), ('LND_WRITE_OFF', 'Consumer Finance Write-off'),
                                 ('LND_RECOVERY', 'Consumer Finance Recovery')) AS v(code, en)
                   WHERE c."CATEGORY_CODE" = v.code AND c."CATEGORY_NAME_EN" IS DISTINCT FROM v.en;
                END $$;
                """);
            migrationBuilder.Sql(OldSourcesSql);
        }

        /// <summary>Removes the journal sources CAPITRA does not use (also run at the end of reset-all-portfolios.sql).</summary>
        internal const string OldSourcesSql = """
            DO $$
            DECLARE
              r record;
            BEGIN
              FOR r IN SELECT "SOURCE_ID", "SOURCE_CODE" FROM "GL_JOURNAL_SOURCES"
                        WHERE "SOURCE_CODE" NOT IN ('MANUAL', 'GL', 'FACTORING', 'CONSUMER_FINANCE', 'PURCHASED_PORTFOLIO', 'SCREENING', 'TREASURY',
                                                    'COLLECTION', 'CHEQUE_WALLET', 'TRANSACTIONS')
              LOOP
                BEGIN
                  DELETE FROM "GL_PERIOD_SOURCE_STATUSES" WHERE "SOURCE_CODE" = r."SOURCE_CODE";
                  DELETE FROM "GL_JOURNAL_NUMBERING_RULES" WHERE "SOURCE_ID" = r."SOURCE_ID";
                  DELETE FROM "GL_JOURNAL_VALIDATION_RULES" WHERE "SOURCE_ID" = r."SOURCE_ID";
                  DELETE FROM "GL_SOURCE_VALUE_DEFINITIONS" WHERE "SOURCE_ID" = r."SOURCE_ID";
                  DELETE FROM "GL_SOURCE_POSTING_LINKS" WHERE "SOURCE_ID" = r."SOURCE_ID";
                  DELETE FROM "GL_JOURNAL_CATEGORIES" c WHERE c."DEFAULT_SOURCE_ID" = r."SOURCE_ID"
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULES" x WHERE x."JOURNAL_CATEGORY_ID" = c."CATEGORY_ID");
                  DELETE FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_ID" = r."SOURCE_ID";
                EXCEPTION WHEN foreign_key_violation OR restrict_violation THEN
                  UPDATE "GL_JOURNAL_SOURCES" SET "IS_ACTIVE" = false WHERE "SOURCE_ID" = r."SOURCE_ID";
                  RAISE NOTICE 'Journal source % switched off (still used: %); the reset script removes it.', r."SOURCE_CODE", SQLERRM;
                END;
              END LOOP;
              DELETE FROM "GL_PERIOD_SOURCE_STATUSES" WHERE "SOURCE_CODE" IN ('CASH', 'FA', 'LEASING', 'MORTGAGE');
            END $$;
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
