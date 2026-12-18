using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Bank transfer approval as the rest of CAPITRA (Ahmed, 11 Dec 2026): any user other than the one who saved it approves it on the
    /// transfer's page. The Inbox workflow COL_BANK_TRANSFER_APPROVAL, its runs and the role COL_APPROVER are removed; a transfer
    /// waiting for its run stays PENDING_APPROVAL and is approved the new way.
    /// </summary>
    public partial class ColBankTransferSecondUser : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "WFE_ALERTS" WHERE "WORKFLOW_INSTANCE_ID" IN (
                    SELECT i."WORKFLOW_INSTANCE_ID" FROM "WFE_WORKFLOW_INSTANCES" i
                      JOIN "WFE_WORKFLOW_DEFINITIONS" d ON d."WORKFLOW_DEFINITION_ID" = i."WORKFLOW_DEFINITION_ID"
                     WHERE d."WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL');
                DELETE FROM "WFE_WORKFLOW_INSTANCES" WHERE "WORKFLOW_DEFINITION_ID" IN (
                    SELECT "WORKFLOW_DEFINITION_ID" FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL');
                DELETE FROM "WFE_FORMS" WHERE "WORKFLOW_DEFINITION_ID" IN (
                    SELECT "WORKFLOW_DEFINITION_ID" FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL');
                DELETE FROM "WFE_DEFINITION_VERSIONS" WHERE "WORKFLOW_DEFINITION_ID" IN (
                    SELECT "WORKFLOW_DEFINITION_ID" FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL');
                DELETE FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL';

                DELETE FROM "SEC_USER_ROLES" WHERE "ROLE_ID" IN (SELECT "ROLE_ID" FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" = 'COL_APPROVER');
                DELETE FROM "SEC_ROLE_CLAIMS" WHERE "ROLE_ID" IN (SELECT "ROLE_ID" FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" = 'COL_APPROVER');
                DELETE FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" = 'COL_APPROVER';
                """);
            migrationBuilder.DropColumn(name: "WORKFLOW_INSTANCE_ID", table: "COL_REPAYMENT_TRANSACTIONS");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "WORKFLOW_INSTANCE_ID", table: "COL_REPAYMENT_TRANSACTIONS", type: "bigint", nullable: true);
        }
    }
}
