using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Cancel a consumer finance after delivery (Ahmed, 28 Dec 2026; RFP 4.F.8 and 4.G.7): LND_CF_CANCELLATIONS (the request, its approval and the
    /// supplier's refund), LND_CF_CANCELLATION_PAYMENTS (the supplier's refund paid from its payment sources) and the approval type
    /// LND_CF_CANCELLATION (Lending approver).
    /// </summary>
    public partial class CfCancellation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LND_CF_CANCELLATIONS",
                columns: table => new
                {
                    CANCELLATION_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    SUPPLIER_CLIENT_ID = table.Column<long?>(type: "bigint", nullable: true),
                    REASON_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RETURN_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    NOTES = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    REQUESTED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    REQUESTED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    DECISION_NOTES = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CANCELLED_DATE = table.Column<DateOnly?>(type: "date", nullable: true),
                    COMMISSION_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SUPPLIER_REFUND_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SUPPLIER_REFUND_PAID_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SUPPLIER_REFUND_PAID_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    GL_TRAN_SET_IDS = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    MIME_TYPE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FILE_SIZE_BYTES = table.Column<long?>(type: "bigint", nullable: true),
                    SHA256_HASH = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_LND_CF_CANCELLATIONS", x => x.CANCELLATION_ID));
            migrationBuilder.CreateIndex(name: "IX_LND_CF_CANCELLATIONS_LOAN_ID", table: "LND_CF_CANCELLATIONS", column: "LOAN_ID");
            migrationBuilder.CreateIndex(name: "IX_LND_CF_CANCELLATIONS_SUPPLIER_CLIENT_ID", table: "LND_CF_CANCELLATIONS", column: "SUPPLIER_CLIENT_ID");
            migrationBuilder.CreateTable(
                name: "LND_CF_CANCELLATION_PAYMENTS",
                columns: table => new
                {
                    CANCELLATION_PAYMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CANCELLATION_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_SOURCE_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_TXN_ID = table.Column<long>(type: "bigint", nullable: false),
                    PAYMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAYMENT_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_LND_CF_CANCELLATION_PAYMENTS", x => x.CANCELLATION_PAYMENT_ID));
            migrationBuilder.CreateIndex(name: "IX_LND_CF_CANCELLATION_PAYMENTS_CANCELLATION_ID", table: "LND_CF_CANCELLATION_PAYMENTS", column: "CANCELLATION_ID");
            migrationBuilder.Sql("""
                INSERT INTO "WFE_APPROVAL_TYPES" ("MODULE_CODE", "TYPE_CODE", "TYPE_NAME", "DESCRIPTION", "IS_REQUIRED", "IS_ALWAYS", "APPROVER_ROLE",
                    "IS_MAKER_PICKS", "IS_DOCUMENT_NEEDED", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LND', 'LND_CF_CANCELLATION', 'Cancel a finance (goods returned)', 'A finance cancelled after delivery: the booking is reversed and the customer paid back on approval',
                       TRUE, FALSE, 'Lending approver', FALSE, FALSE, 60, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "WFE_APPROVAL_TYPES" t WHERE t."TYPE_CODE" = 'LND_CF_CANCELLATION');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_APPROVAL_TYPES" WHERE "TYPE_CODE" = 'LND_CF_CANCELLATION';""");
            migrationBuilder.DropTable(name: "LND_CF_CANCELLATION_PAYMENTS");
            migrationBuilder.DropTable(name: "LND_CF_CANCELLATIONS");
        }
    }
}
