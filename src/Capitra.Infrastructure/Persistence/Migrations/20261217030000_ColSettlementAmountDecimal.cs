using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Fix (17 Dec 2026): the settlement approval workflow's data field "amount" was a whole number (Number), so proposing a settlement of
    /// 10,000.00 failed with "amount must be a whole number". It is now an amount (Decimal).
    /// </summary>
    public partial class ColSettlementAmountDecimal : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "WFE_WORKFLOW_DEFINITIONS"
                   SET "BPMN_XML" = replace("BPMN_XML", '&#34;name&#34;:&#34;amount&#34;,&#34;type&#34;:&#34;Number&#34;', '&#34;name&#34;:&#34;amount&#34;,&#34;type&#34;:&#34;Decimal&#34;')
                 WHERE "WORKFLOW_CODE" = 'COL_SETTLEMENT_APPROVAL';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
