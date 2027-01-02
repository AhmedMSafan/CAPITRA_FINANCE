using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A refund is not a use (Ahmed, 26 Dec 2026): REFUNDED_AMOUNT on payment sources and their transactions. Refunds made before it are filled in
    /// from the customer account movements (COL_CUSTOMER_REFUND), on the transaction and its first active source; the status is worked out again.
    /// </summary>
    public partial class RefundedAmount : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "REFUNDED_AMOUNT", table: "COL_REPAYMENT_TRANSACTIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "REFUNDED_AMOUNT", table: "COL_REPAYMENT_SOURCES", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.Sql("""
                WITH r AS (SELECT "REPAYMENT_TXN_ID" id, -sum("AMOUNT") amt FROM "COL_CUSTOMER_ACCOUNT_MOVEMENTS"
                            WHERE "SOURCE_CODE" = 'COL_CUSTOMER_REFUND' AND "REPAYMENT_TXN_ID" IS NOT NULL GROUP BY "REPAYMENT_TXN_ID")
                UPDATE "COL_REPAYMENT_TRANSACTIONS" t SET "REFUNDED_AMOUNT" = r.amt FROM r WHERE t."REPAYMENT_TXN_ID" = r.id AND r.amt > 0;

                WITH r AS (SELECT "REPAYMENT_TXN_ID" id, -sum("AMOUNT") amt FROM "COL_CUSTOMER_ACCOUNT_MOVEMENTS"
                            WHERE "SOURCE_CODE" = 'COL_CUSTOMER_REFUND' AND "REPAYMENT_TXN_ID" IS NOT NULL GROUP BY "REPAYMENT_TXN_ID"),
                     s AS (SELECT DISTINCT ON ("REPAYMENT_TXN_ID") "REPAYMENT_SOURCE_ID" sid, "REPAYMENT_TXN_ID" id FROM "COL_REPAYMENT_SOURCES"
                            WHERE "STATUS_CODE" = 'ACTIVE' ORDER BY "REPAYMENT_TXN_ID", "REPAYMENT_SOURCE_ID")
                UPDATE "COL_REPAYMENT_SOURCES" x SET "REFUNDED_AMOUNT" = r.amt FROM r JOIN s ON s.id = r.id WHERE x."REPAYMENT_SOURCE_ID" = s.sid AND r.amt > 0;

                UPDATE "COL_REPAYMENT_TRANSACTIONS" t SET "STATUS_CODE" = CASE
                         WHEN t."ALLOCATED_AMOUNT" >= t."RECEIPT_AMOUNT" AND t."REFUNDED_AMOUNT" >= t."ALLOCATED_AMOUNT" THEN 'REFUNDED'
                         WHEN t."ALLOCATED_AMOUNT" >= t."RECEIPT_AMOUNT" THEN 'ALLOCATED'
                         ELSE 'PARTIALLY_ALLOCATED' END
                 WHERE t."REFUNDED_AMOUNT" > 0 AND t."STATUS_CODE" IN ('UNALLOCATED', 'PARTIALLY_ALLOCATED', 'ALLOCATED');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "REFUNDED_AMOUNT", table: "COL_REPAYMENT_SOURCES");
            migrationBuilder.DropColumn(name: "REFUNDED_AMOUNT", table: "COL_REPAYMENT_TRANSACTIONS");
        }
    }
}
