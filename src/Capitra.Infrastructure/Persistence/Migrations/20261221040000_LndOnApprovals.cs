using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Consumer finance on the generic approval (agreed with Ahmed, 21 Dec 2026): a new CF line parameter value and a change of a product's terms
    /// go to the Inbox when their approval type is on (both start at Yes, approver role Lending approver, a new role). A value or change that was
    /// waiting goes back to its maker to send again: values are withdrawn, changes of terms become drafts.
    /// </summary>
    public partial class LndOnApprovals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "SEC_ROLES" ("ROLE_ID", "ROLE_NAME", "NORMALIZED_ROLE_NAME", "CONCURRENCY_STAMP", "DESCRIPTION", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT gen_random_uuid()::text, 'Lending approver', 'LENDING APPROVER', gen_random_uuid()::text,
                       'Consumer finance: approves line parameter values and product terms from the Inbox', 'SYSTEM', now(), 1
                 WHERE NOT EXISTS (SELECT 1 FROM "SEC_ROLES" r WHERE r."NORMALIZED_ROLE_NAME" = 'LENDING APPROVER');
                INSERT INTO "SEC_ROLE_CLAIMS" ("ROLE_ID", "CLAIM_TYPE", "CLAIM_VALUE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT r."ROLE_ID", 'permission', v.perm, 'SYSTEM', now(), 1
                  FROM "SEC_ROLES" r CROSS JOIN (VALUES ('LND.PARAMETERS.VIEW'), ('ADM.PRODUCT.VIEW')) v(perm)
                 WHERE r."NORMALIZED_ROLE_NAME" = 'LENDING APPROVER'
                   AND NOT EXISTS (SELECT 1 FROM "SEC_ROLE_CLAIMS" c WHERE c."ROLE_ID" = r."ROLE_ID" AND c."CLAIM_TYPE" = 'permission' AND c."CLAIM_VALUE" = v.perm);

                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LND', v.code, v.name, v.descr, TRUE, FALSE, 'Lending approver', FALSE, FALSE, v.sort, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND_PARAMETER_CHANGE', 'CF line parameter value', 'A new value of a consumer finance line parameter, in force from its date', 1),
                    ('LND_PRODUCT_TERMS', 'Change of product terms', 'A change of a consumer finance product''s terms, for new finances from its approval', 2)
                  ) v(code, name, descr, sort)
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = v.code);

                UPDATE "LND_PARAMETER_VALUES" SET "STATUS_CODE" = 'WITHDRAWN', "DECIDED_BY" = 'SYSTEM', "DECIDED_AT" = now(),
                       "DECISION_NOTES" = 'Approvals moved to the Inbox (21 Dec 2026): ask for the value again.'
                 WHERE "STATUS_CODE" = 'PENDING';
                UPDATE "LND_PRODUCT_VERSIONS" SET "STATUS_CODE" = 'DRAFT', "REQUESTED_BY" = NULL, "REQUESTED_AT" = NULL
                 WHERE "STATUS_CODE" = 'PENDING';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" IN ('LND_PARAMETER_CHANGE', 'LND_PRODUCT_TERMS');""");
        }
    }
}
