using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Activate a tranche (agreed with Ahmed, 10 Dec 2026): a tranche is paid into one of our current accounts at the bank, and its
    /// activation posts Dr that account / Cr the bank's principal under a CAP-TRS transaction set. Adds the tranche's current account
    /// and transaction set, the TRS counter (if missing), the business line value TREASURY (copied from FACTORING) and the journal
    /// category TRS_TRANCHE.
    /// </summary>
    public partial class TrsTrancheActivate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "ACCOUNT_ID", table: "TRS_FACILITY_TRANCHES", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<string>(name: "GL_TRAN_SET_ID", table: "TRS_FACILITY_TRANCHES", type: "character varying(40)", maxLength: 40, nullable: true);
            migrationBuilder.CreateIndex(name: "IX_TRS_FACILITY_TRANCHES_ACCOUNT_ID", table: "TRS_FACILITY_TRANCHES", column: "ACCOUNT_ID");
            migrationBuilder.AddForeignKey(name: "FK_TRS_FACILITY_TRANCHES_TRS_BANK_ACCOUNTS", table: "TRS_FACILITY_TRANCHES", column: "ACCOUNT_ID",
                principalTable: "TRS_BANK_ACCOUNTS", principalColumn: "ACCOUNT_ID", onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by     text := 'SYSTEM';
                  v_source bigint;
                BEGIN
                  -- the Treasury counter: CAP-TRS-{year}-{number}
                  INSERT INTO "GL_TRAN_SET_SEQUENCES" ("MODULE_CODE", "YEAR_NO", "APP_CODE", "MODULE_NAME_EN", "LAST_NO", "DIGITS", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TRS', extract(year FROM now())::int, 'TRS', 'Treasury', 0, 8, true, v_by, now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" WHERE "MODULE_CODE" = 'TRS');

                  -- the business line value TREASURY, copied from FACTORING
                  INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID", "IS_SUMMARY",
                                                       "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT f."COA_SEGMENT_ID", 'TREASURY', 'Treasury', 'الخزينة', 'Treasury: bank tranches, repayments and interest', f."PARENT_VALUE_ID", false, true, true,
                         f."EFFECTIVE_START_DATE", f."SORT_ORDER" + 9, v_by, now(), 1
                    FROM "GL_COA_SEGMENTS" s
                    JOIN "GL_COA_SEGMENT_VALUES" f ON f."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND f."VALUE_CODE" = 'FACTORING'
                   WHERE s."SEGMENT_CODE" = 'BUSINESS_LINE'
                     AND NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND x."VALUE_CODE" = 'TREASURY');

                  -- the journal category of a tranche received, under the source the Treasury postings use
                  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'FACTORING';
                  IF v_source IS NULL THEN
                    RAISE NOTICE 'No journal source FACTORING: category TRS_TRANCHE skipped.';
                    RETURN;
                  END IF;
                  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TRS_TRANCHE', 'Treasury Tranche Received', 'استلام شريحة', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
                         'A bank tranche paid into our current account: Dr the current account / Cr the bank loan principal.', v_by, now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TRS_TRANCHE');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_TRS_FACILITY_TRANCHES_TRS_BANK_ACCOUNTS", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropIndex(name: "IX_TRS_FACILITY_TRANCHES_ACCOUNT_ID", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "ACCOUNT_ID", table: "TRS_FACILITY_TRANCHES");
            migrationBuilder.DropColumn(name: "GL_TRAN_SET_ID", table: "TRS_FACILITY_TRANCHES");
        }
    }
}
