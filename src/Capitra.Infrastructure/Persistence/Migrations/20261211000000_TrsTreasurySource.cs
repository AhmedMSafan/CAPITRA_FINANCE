using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury postings get their own journal source (agreed with Ahmed, 10 Dec 2026): TREASURY, copied from FACTORING. The Treasury
    /// categories (TRS_TRANCHE, TRS_DISBURSE, TRS_RF) and the product rules that post under them move to it. One-time clean-up: an Active
    /// tranche with no GL entry whose money is not used goes back to Requested, to be activated (and posted) the normal way; a used one
    /// stays Active as opening data.
    /// </summary>
    public partial class TrsTreasurySource : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by     text := 'SYSTEM';
                  v_source bigint;
                BEGIN
                  INSERT INTO "GL_JOURNAL_SOURCES" ("SOURCE_CODE", "SOURCE_NAME_EN", "SOURCE_NAME_AR", "SOURCE_GROUP_CODE", "DESCRIPTION", "IS_SYSTEM_SOURCE",
                                                    "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED",
                                                    "IS_DUPLICATE_CHECK", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TREASURY', 'Treasury', 'الخزينة', "SOURCE_GROUP_CODE", 'Treasury: bank tranches, drawdowns, repayments and interest', "IS_SYSTEM_SOURCE",
                         "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED", "IS_DUPLICATE_CHECK", true,
                         v_by, now(), 1
                    FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'FACTORING'
                     AND NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TREASURY');
                  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TREASURY';

                  IF v_source IS NOT NULL THEN
                    UPDATE "GL_JOURNAL_CATEGORIES" SET "DEFAULT_SOURCE_ID" = v_source, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "CATEGORY_CODE" IN ('TRS_TRANCHE', 'TRS_DISBURSE', 'TRS_RF') AND "DEFAULT_SOURCE_ID" IS DISTINCT FROM v_source;
                    UPDATE "ADM_PRODUCT_EVENT_RULES" r SET "JOURNAL_SOURCE_ID" = v_source, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = r."ROW_VERSION" + 1
                      FROM "GL_JOURNAL_CATEGORIES" c
                     WHERE c."CATEGORY_ID" = r."JOURNAL_CATEGORY_ID" AND c."CATEGORY_CODE" IN ('TRS_TRANCHE', 'TRS_DISBURSE', 'TRS_RF')
                       AND r."JOURNAL_SOURCE_ID" IS DISTINCT FROM v_source;
                  ELSE
                    RAISE NOTICE 'No journal source FACTORING to copy: source TREASURY skipped (add it in GL setup).';
                  END IF;

                  -- one-time clean-up: Active with no GL entry and unused -> Requested
                  UPDATE "TRS_FACILITY_TRANCHES" t SET "STATUS_CODE" = 'DRAFT', "RELEASED_DATE" = NULL,
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = t."ROW_VERSION" + 1
                   WHERE t."STATUS_CODE" = 'ACTIVE' AND t."GL_TRAN_SET_ID" IS NULL
                     AND NOT EXISTS (SELECT 1 FROM "TRS_SUBLIMIT_MOVEMENTS" m JOIN "TRS_FACILITY_SUBLIMITS" s ON s."SUBLIMIT_ID" = m."SUBLIMIT_ID"
                                      WHERE s."TRANCHE_ID" = t."TRANCHE_ID" AND (m."OUTSTANDING_CHANGE" <> 0 OR m."RESERVED_CHANGE" <> 0));
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
