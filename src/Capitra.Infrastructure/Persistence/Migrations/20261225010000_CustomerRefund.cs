using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Refund to the customer (Ahmed, 25 Dec 2026): approval type COL_CUSTOMER_REFUND (Collections supervisor, on by default: money leaves the
    /// company). Data only; the model does not change. Its GL rule is made by database/scripts/setup-customer-refund-gl.sql.
    /// </summary>
    public partial class CustomerRefund : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'COL', 'COL_CUSTOMER_REFUND', 'Refund to the customer', 'The customer''s money is paid back to their bank account on approval; it is held until then',
                       TRUE, FALSE, 'Collections supervisor', FALSE, FALSE, 10, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'COL_CUSTOMER_REFUND');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'COL_CUSTOMER_REFUND';""");
        }
    }
}
