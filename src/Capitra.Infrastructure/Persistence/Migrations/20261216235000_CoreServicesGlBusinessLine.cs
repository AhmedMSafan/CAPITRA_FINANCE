using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The core services post under their own business line in the chart of accounts (Ahmed, 16 Dec 2026, option A): the business line
    /// segment gets the values TREASURY, COLLECTION and CHEQUE_WALLET (copies of FACTORING) when missing, and so do the GL business lines.
    /// Microfinance and Leasing were removed: their segment values are switched off (kept for any combination already made).
    /// </summary>
    public partial class CoreServicesGlBusinessLine : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(CoreServicesGlBusinessLineSql.Sql);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }

    /// <summary>The SQL of the migration.</summary>
    internal static class CoreServicesGlBusinessLineSql
    {
        public const string Sql = """
            DO $$
            DECLARE
              v_by text := 'SYSTEM';
            BEGIN
              INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID", "IS_SUMMARY",
                                                   "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER", "REFERENCE_BUSINESS_LINE_CODE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
              SELECT f."COA_SEGMENT_ID", v.code, v.en, v.ar, v.en || ' (core service)', f."PARENT_VALUE_ID", false, true, true, f."EFFECTIVE_START_DATE",
                     f."SORT_ORDER" + v.n, v.code, v_by, now(), 1
                FROM "GL_COA_SEGMENTS" s
                JOIN "GL_COA_SEGMENT_VALUES" f ON f."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND f."VALUE_CODE" = 'FACTORING'
               CROSS JOIN (VALUES ('TREASURY', 'Treasury', 'الخزينة', 50), ('COLLECTION', 'Collection', 'التحصيل', 51),
                                  ('CHEQUE_WALLET', 'Cheques Wallet', 'محفظة الشيكات', 52)) AS v(code, en, ar, n)
               WHERE s."SEGMENT_CODE" = 'BUSINESS_LINE'
                 AND NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND x."VALUE_CODE" = v.code);

              UPDATE "GL_COA_SEGMENT_VALUES" sv SET "IS_ENABLED" = false, "IS_POSTING_ALLOWED" = false,
                     "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = sv."ROW_VERSION" + 1
                FROM "GL_COA_SEGMENTS" s
               WHERE s."COA_SEGMENT_ID" = sv."COA_SEGMENT_ID" AND s."SEGMENT_CODE" = 'BUSINESS_LINE'
                 AND sv."VALUE_CODE" IN ('MICROFINANCE', 'LEASING') AND (sv."IS_ENABLED" OR sv."IS_POSTING_ALLOWED");

              BEGIN
                INSERT INTO "FIN_BUSINESS_LINES" ("BUSINESS_LINE_CODE", "BUSINESS_LINE_NAME", "BUSINESS_LINE_NAME_AR", "MODULE_CODE", "DESCRIPTION",
                                                  "IS_ACTIVE", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.code, v.en, v.ar, v.module, v.en || ' (core service)', true, f."SORT_ORDER" + v.n, v_by, now(), 1
                  FROM "FIN_BUSINESS_LINES" f
                 CROSS JOIN (VALUES ('TREASURY', 'Treasury', 'الخزينة', 'TRS', 50), ('COLLECTION', 'Collection', 'التحصيل', 'COL', 51),
                                    ('CHEQUE_WALLET', 'Cheques Wallet', 'محفظة الشيكات', 'CHW', 52)) AS v(code, en, ar, module, n)
                 WHERE f."BUSINESS_LINE_CODE" = 'FACTORING'
                   AND NOT EXISTS (SELECT 1 FROM "FIN_BUSINESS_LINES" x WHERE x."BUSINESS_LINE_CODE" = v.code);
              EXCEPTION WHEN OTHERS THEN
                RAISE NOTICE 'GL business lines not added: %', SQLERRM;
              END;
            END $$;
            """;
    }
}
