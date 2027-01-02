using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The approvals still made on a page go through the Inbox (Ahmed, 22 Dec 2026): a write-off and a change of a consumer finance supplier's
    /// terms (approver Lending approver), and verifying a company's compliance profile (AML_OFFICER) and a customer's bank account
    /// (OPERATIONS_OFFICER). Each is an approval type with its switch, default Yes; the two customer types take the value of the old
    /// maker-checker settings, which are removed.
    /// </summary>
    public partial class InboxApprovals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.module, v.code, v.name, v.descr,
                       COALESCE((SELECT s."VALUE_TEXT" <> 'false' FROM "ADM_MODULE_SETTINGS" s WHERE s."SETTING_CODE" = v.setting), TRUE),
                       FALSE, v.role, FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND', 'LND_WRITE_OFF', 'Write-off', 'The GL posts and the finance is written off on approval', 'Lending approver', '-', 3),
                    ('LND', 'CF_SUPPLIER_CHANGE', 'Supplier terms change', 'A change of an active supplier''s terms applies on approval', 'Lending approver', '-', 4),
                    ('CRM', 'CRM_COMPLIANCE_VERIFY', 'Verify compliance profile', 'A company''s changed KYC, AML, sanctions, risk grade or owners', 'AML_OFFICER', 'CRM.COMPLIANCE_MAKER_CHECKER', 1),
                    ('CRM', 'CRM_BANK_ACCOUNT_VERIFY', 'Verify bank account', 'A new or changed customer bank account, before it can be paid', 'OPERATIONS_OFFICER', 'CRM.BANK_ACCOUNT_MAKER_CHECKER', 2)
                  ) v(module, code, name, descr, role, setting, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);
                DELETE FROM "ADM_MODULE_SETTINGS" WHERE "SETTING_CODE" IN ('CRM.COMPLIANCE_MAKER_CHECKER', 'CRM.BANK_ACCOUNT_MAKER_CHECKER');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('LND_WRITE_OFF', 'CF_SUPPLIER_CHANGE', 'CRM_COMPLIANCE_VERIFY', 'CRM_BANK_ACCOUNT_VERIFY');""");
        }
    }
}
