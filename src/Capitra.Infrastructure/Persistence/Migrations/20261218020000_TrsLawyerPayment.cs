using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury › Transaction Posting: Legal fees to lawyer (agreed with Ahmed, 18 Dec 2026, Preview 31). COL_LEGAL_FEES.LAWYER_PAID_AMOUNT (what
    /// Treasury has paid the case's lawyer of each fee), TRS_TRANSACTIONS.LAWYER_CODE (the lawyer a payment is for) and the journal category
    /// TRS_LAWYER_PAYMENT under the source TREASURY: Dr 230105 Legal Fees Payable / Cr the current account.
    /// </summary>
    public partial class TrsLawyerPayment : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "LAWYER_PAID_AMOUNT", table: "COL_LEGAL_FEES", type: "numeric(18,2)", precision: 18, scale: 2,
                nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<string>(name: "LAWYER_CODE", table: "TRS_TRANSACTIONS", type: "character varying(30)", maxLength: 30, nullable: true);
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_treasury bigint;
                BEGIN
                  SELECT "SOURCE_ID" INTO v_treasury FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'TREASURY';
                  IF v_treasury IS NULL THEN
                    RAISE NOTICE 'No journal source TREASURY: category TRS_LAWYER_PAYMENT skipped.';
                    RETURN;
                  END IF;
                  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'TRS_LAWYER_PAYMENT', 'Legal Fees to Lawyer', 'سداد المصروفات القضائية للمحامي', 'SOURCE_ACCOUNTING', v_treasury, false, false, true, true,
                         'The legal fees due to a lawyer, paid from our current account: Dr 230105 Legal Fees Payable / Cr the current account.', 'SYSTEM', now(), 1
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TRS_LAWYER_PAYMENT');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TRS_LAWYER_PAYMENT';""");
            migrationBuilder.DropColumn(name: "LAWYER_CODE", table: "TRS_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "LAWYER_PAID_AMOUNT", table: "COL_LEGAL_FEES");
        }
    }
}
