using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Returned cheque charge payments (Ahmed, 15 Dec 2026): COL_CHQ_CHARGE_PAYMENTS keeps each payment source's part, so a payment can be
    /// shown in Payments History and reversed; COL_PAYMENT_REVERSALS.LOAN_ID may be empty and CHARGE_ID names the charge of a CHQ reversal.
    /// </summary>
    public partial class ColChqChargePayments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_CHQ_CHARGE_PAYMENTS",
                columns: table => new
                {
                    CHARGE_PAYMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CHARGE_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_SOURCE_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_TXN_ID = table.Column<long>(type: "bigint", nullable: false),
                    PAYMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAYMENT_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IS_REVERSED = table.Column<bool>(type: "boolean", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_CHQ_CHARGE_PAYMENTS", x => x.CHARGE_PAYMENT_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_CHQ_CHARGE_PAYMENTS_CHARGE_ID", table: "COL_CHQ_CHARGE_PAYMENTS", column: "CHARGE_ID");
            migrationBuilder.CreateIndex(name: "IX_COL_CHQ_CHARGE_PAYMENTS_GL_TRAN_SET_ID", table: "COL_CHQ_CHARGE_PAYMENTS", column: "GL_TRAN_SET_ID");

            migrationBuilder.AlterColumn<long>(name: "LOAN_ID", table: "COL_PAYMENT_REVERSALS", type: "bigint", nullable: true,
                oldClrType: typeof(long), oldType: "bigint");
            migrationBuilder.AddColumn<long>(name: "CHARGE_ID", table: "COL_PAYMENT_REVERSALS", type: "bigint", nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COL_CHQ_CHARGE_PAYMENTS");
            migrationBuilder.DropColumn(name: "CHARGE_ID", table: "COL_PAYMENT_REVERSALS");
            migrationBuilder.AlterColumn<long>(name: "LOAN_ID", table: "COL_PAYMENT_REVERSALS", type: "bigint", nullable: false, defaultValue: 0L,
                oldClrType: typeof(long), oldType: "bigint", oldNullable: true);
        }
    }
}
