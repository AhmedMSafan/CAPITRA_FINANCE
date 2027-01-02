using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collection on the generic approval, part 2 (agreed with Ahmed, 20 Dec 2026, Preview 56): a settlement, a repossession, the sale of
    /// the repossessed goods and an assignment rule, all through the Inbox; approver role Collections supervisor. Every Collection approval starts at No. What was waiting the old way has
    /// no Inbox task of the generic approval: it is rejected (reset data), and the old settlement tasks are cancelled.
    /// </summary>
    public partial class ColOnApprovals2 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'COL', v.code, v.name, v.descr, FALSE, FALSE, 'Collections supervisor', FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('COL_SETTLEMENT', 'Settlement', 'Part of the pay-off waived; agreed on approval', 4),
                    ('COL_REPOSSESSION', 'Repossession', 'Interest and late fees stop and the goods are taken back on approval', 5),
                    ('COL_REPOSSESSION_SALE', 'Sale of the repossessed goods', 'The finance is settled and closed and the GL posts on approval', 6),
                    ('COL_ASSIGN_RULE', 'Assignment rule change', 'A new or changed rule assigns finances once approved', 7)
                  ) v(code, name, descr, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);
                -- every Collection approval starts at No (Ahmed, 20 Dec 2026)
                UPDATE "WFE_APPROVAL_TYPES" SET "IS_REQUIRED" = FALSE, "IS_ALWAYS" = FALSE WHERE "MODULE_CODE" = 'COL';

                UPDATE "COL_SETTLEMENTS" SET "STATUS_CODE" = 'REJECTED', "DECISION_COMMENT" = 'Cancelled: approvals moved to the Inbox.', "CLOSED_DATE" = CURRENT_DATE
                 WHERE "STATUS_CODE" = 'PENDING';
                UPDATE "WFE_INBOX" SET "INBOX_STATUS" = 'CANCELLED'
                 WHERE "INBOX_STATUS" IN ('OPEN', 'CLAIMED', 'IN_PROGRESS') AND "WORKFLOW_INSTANCE_ID" IN (
                    SELECT i."WORKFLOW_INSTANCE_ID" FROM "WFE_WORKFLOW_INSTANCES" i
                      JOIN "WFE_WORKFLOW_DEFINITIONS" d ON d."WORKFLOW_DEFINITION_ID" = i."WORKFLOW_DEFINITION_ID"
                     WHERE d."WORKFLOW_CODE" = 'COL_SETTLEMENT_APPROVAL');
                UPDATE "COL_REPOSSESSIONS" SET "STATUS_CODE" = 'REJECTED', "DECISION_COMMENT" = 'Cancelled: approvals moved to the Inbox.'
                 WHERE "STATUS_CODE" = 'PENDING';
                UPDATE "COL_REPOSSESSIONS" SET "SALE_STATUS_CODE" = NULL, "SALE_DATE" = NULL, "BUYER" = NULL, "SALE_PRICE" = NULL, "ACCOUNT_ID" = NULL,
                       "SURPLUS_RULE" = NULL, "SALE_BY" = NULL
                 WHERE "SALE_STATUS_CODE" = 'PENDING';
                DELETE FROM "COL_ASSIGN_RULES" WHERE "IS_APPROVED" = FALSE;
                UPDATE "COL_ASSIGN_RULES" SET "PENDING_JSON" = NULL, "PENDING_BY" = NULL, "PENDING_AT" = NULL WHERE "PENDING_BY" IS NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('COL_SETTLEMENT', 'COL_REPOSSESSION', 'COL_REPOSSESSION_SALE', 'COL_ASSIGN_RULE');""");
        }
    }
}
