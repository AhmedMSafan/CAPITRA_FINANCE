using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury on the generic approval (agreed with Ahmed, 19 Dec 2026, Preview 42e): the role Treasury approver (TRS.VIEW, TRS.VERIFY) and the
    /// approval types of Treasury: a new or changed limit, activating and reversing a tranche, a bank rule, going above a rule (with the approval
    /// document) and Transaction Posting (always). "Needs approval" comes from the five Yes/No settings they replace, which are removed. Tranches
    /// that were waiting the old way go back to waiting nothing (activate or reverse them again).
    /// </summary>
    public partial class TrsOnApprovals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "SEC_ROLES" ("ROLE_ID", "ROLE_NAME", "NORMALIZED_ROLE_NAME", "CONCURRENCY_STAMP", "DESCRIPTION", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT gen_random_uuid()::text, 'Treasury approver', 'TREASURY APPROVER', gen_random_uuid()::text,
                       'Treasury: approves limits, tranches, bank rules and postings from the Inbox', 'SYSTEM', now(), 1
                 WHERE NOT EXISTS (SELECT 1 FROM "SEC_ROLES" r WHERE r."NORMALIZED_ROLE_NAME" = 'TREASURY APPROVER');
                INSERT INTO "SEC_ROLE_CLAIMS" ("ROLE_ID", "CLAIM_TYPE", "CLAIM_VALUE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT r."ROLE_ID", 'permission', v.perm, 'SYSTEM', now(), 1
                  FROM "SEC_ROLES" r CROSS JOIN (VALUES ('TRS.VIEW'), ('TRS.VERIFY')) v(perm)
                 WHERE r."NORMALIZED_ROLE_NAME" = 'TREASURY APPROVER'
                   AND NOT EXISTS (SELECT 1 FROM "SEC_ROLE_CLAIMS" c WHERE c."ROLE_ID" = r."ROLE_ID" AND c."CLAIM_TYPE" = 'permission' AND c."CLAIM_VALUE" = v.perm);

                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'TRS', v.code, v.name, v.descr,
                       COALESCE((SELECT s."VALUE_TEXT" <> 'false' FROM "ADM_MODULE_SETTINGS" s WHERE s."SETTING_CODE" = v.setting), TRUE) OR v.always,
                       v.always, 'Treasury approver', FALSE, v.doc, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('TRS_LIMIT', 'New or changed limit', 'A new limit, or a change to its amount, account, dates or rules', 'TRS.LIMIT_SECOND_USER', FALSE, FALSE, 1),
                    ('TRS_TRANCHE_ACTIVATE', 'Activate a tranche', 'The GL (Dr our account, Cr the bank loan) posts on approval', 'TRS.TRANCHE_ACTIVATE_SECOND_USER', FALSE, FALSE, 2),
                    ('TRS_TRANCHE_REVERSE', 'Reverse a tranche', 'The opposite GL entry posts on approval', 'TRS.TRANCHE_REVERSE_SECOND_USER', FALSE, FALSE, 3),
                    ('TRS_BANK_RULE', 'New or changed bank rule', 'Business-line rules included', 'TRS.BANK_RULE_MAKER_CHECKER', FALSE, FALSE, 4),
                    ('TRS_OVERRIDE', 'Going above a rule', 'The approver attaches the approval document', 'TRS.OVERRIDE_SECOND_USER', FALSE, TRUE, 5),
                    ('TRS_TRANSACTION', 'Transaction Posting', 'Capital increase, insurer and lawyer payments', '-', TRUE, FALSE, 6)
                  ) v(code, name, descr, setting, always, doc, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);

                DELETE FROM "ADM_MODULE_SETTINGS" WHERE "SETTING_CODE" IN ('TRS.LIMIT_SECOND_USER', 'TRS.TRANCHE_ACTIVATE_SECOND_USER',
                    'TRS.TRANCHE_REVERSE_SECOND_USER', 'TRS.BANK_RULE_MAKER_CHECKER', 'TRS.OVERRIDE_SECOND_USER');
                UPDATE "TRS_FACILITY_TRANCHES" SET "PENDING_ACTION_CODE" = NULL, "PENDING_DATE" = NULL, "PENDING_BY" = NULL, "PENDING_AT" = NULL
                 WHERE "PENDING_ACTION_CODE" IS NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "MODULE_CODE" = 'TRS';""");
        }
    }
}
