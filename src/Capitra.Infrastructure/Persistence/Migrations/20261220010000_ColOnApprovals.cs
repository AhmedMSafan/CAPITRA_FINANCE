using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collection on the generic approval, through the Inbox (agreed with Ahmed, 20 Dec 2026, Preview 56): a bank transfer, its reversal and a
    /// payment reversal. The approver role is Collections supervisor. "Needs approval" of the two bank transfer types comes from the Yes/No setting
    /// they replace, which is removed. Transfers and reversals that were waiting the old way have no Inbox task: they are cancelled (reset data).
    /// </summary>
    public partial class ColOnApprovals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'COL', v.code, v.name, v.descr,
                       COALESCE((SELECT s."VALUE_TEXT" <> 'false' FROM "ADM_MODULE_SETTINGS" s WHERE s."SETTING_CODE" = v.setting), TRUE),
                       FALSE, 'Collections supervisor', FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('COL_BANK_TRANSFER', 'Bank transfer', 'The transfer is posted to the GL and becomes a payment source on approval', 'COL.BANK_TRANSFER_APPROVAL', 1),
                    ('COL_BANK_TRANSFER_REVERSE', 'Bank transfer reversal', 'The opposite GL entry posts on approval', 'COL.BANK_TRANSFER_APPROVAL', 2),
                    ('COL_PAYMENT_REVERSAL', 'Payment reversal', 'The payment is reversed and the dues are due again on approval', '-', 3)
                  ) v(code, name, descr, setting, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);

                DELETE FROM "ADM_MODULE_SETTINGS" WHERE "SETTING_CODE" = 'COL.BANK_TRANSFER_APPROVAL';
                UPDATE "COL_REPAYMENT_SOURCES" SET "STATUS_CODE" = 'CANCELLED'
                 WHERE "REPAYMENT_TXN_ID" IN (SELECT "REPAYMENT_TXN_ID" FROM "COL_REPAYMENT_TRANSACTIONS" WHERE "STATUS_CODE" = 'PENDING_APPROVAL');
                UPDATE "COL_REPAYMENT_TRANSACTIONS" SET "STATUS_CODE" = 'CANCELLED', "REVERSAL_REASON" = 'Cancelled: approvals moved to the Inbox.'
                 WHERE "STATUS_CODE" = 'PENDING_APPROVAL';
                UPDATE "COL_REPAYMENT_TRANSACTIONS" SET "STATUS_CODE" = 'UNALLOCATED', "REVERSAL_REQUESTED_BY" = NULL, "REVERSAL_REQUESTED_AT" = NULL, "REVERSAL_REASON" = NULL
                 WHERE "STATUS_CODE" = 'REVERSAL_PENDING';
                UPDATE "COL_PAYMENT_REVERSALS" SET "STATUS_CODE" = 'WITHDRAWN', "DECISION_NOTES" = 'Cancelled: approvals moved to the Inbox.'
                 WHERE "STATUS_CODE" = 'PENDING';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('COL_BANK_TRANSFER', 'COL_BANK_TRANSFER_REVERSE', 'COL_PAYMENT_REVERSAL');""");
        }
    }
}
