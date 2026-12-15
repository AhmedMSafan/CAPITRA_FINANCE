using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Reversing a Pay Customer Dues payment (Ahmed, 15 Dec 2026, Preview 7): COL_PAYMENT_REVERSALS keeps each request and its decision;
    /// LND_LOAN_EVENTS.REVERSAL_DATA keeps what a finance payment changed; LND_CF_CLAIM_PAYMENTS.IS_REVERSED marks a reversed claim payment.
    /// </summary>
    public partial class ColPaymentReversals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_PAYMENT_REVERSALS",
                columns: table => new
                {
                    REVERSAL_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KIND_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    PAYMENT_GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PAYMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    REASON = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DECISION_NOTES = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RESULT_NOTE = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_PAYMENT_REVERSALS", x => x.REVERSAL_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_PAYMENT_REVERSALS_PAYMENT_GL_TRAN_SET_ID", table: "COL_PAYMENT_REVERSALS", column: "PAYMENT_GL_TRAN_SET_ID");

            migrationBuilder.AddColumn<string>(name: "REVERSAL_DATA", table: "LND_LOAN_EVENTS", type: "text", nullable: true);
            migrationBuilder.AddColumn<bool>(name: "IS_REVERSED", table: "LND_CF_CLAIM_PAYMENTS", type: "boolean", nullable: false, defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COL_PAYMENT_REVERSALS");
            migrationBuilder.DropColumn(name: "REVERSAL_DATA", table: "LND_LOAN_EVENTS");
            migrationBuilder.DropColumn(name: "IS_REVERSED", table: "LND_CF_CLAIM_PAYMENTS");
        }
    }
}
