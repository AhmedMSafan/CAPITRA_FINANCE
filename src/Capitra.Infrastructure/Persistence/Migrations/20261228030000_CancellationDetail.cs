using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// What a finance's cancellation did, shown on the finance (Ahmed, 28 Dec 2026): each step's GL and amounts. A cancellation approved before has
    /// its booking GL from the first of GL_TRAN_SET_IDS.
    /// </summary>
    public partial class CancellationDetail : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "BOOKING_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS", type: "character varying(50)", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<string>(name: "COMMISSION_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS", type: "character varying(50)", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<string>(name: "ACCRUAL_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS", type: "character varying(50)", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<string>(name: "PROVISION_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS", type: "character varying(50)", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "INTEREST_REVERSED_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "LATE_FEE_REVERSED_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "PROVISION_RELEASED_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "INSURANCE_BACK_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "DOWN_PAYMENT_BACK_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "FEES_KEPT_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.Sql("""
                UPDATE "LND_CF_CANCELLATIONS" SET "BOOKING_GL_TRAN_SET_ID" = trim(split_part("GL_TRAN_SET_IDS", ',', 1))
                 WHERE "GL_TRAN_SET_IDS" IS NOT NULL AND "BOOKING_GL_TRAN_SET_ID" IS NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "BOOKING_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "COMMISSION_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "ACCRUAL_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "PROVISION_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "INTEREST_REVERSED_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "LATE_FEE_REVERSED_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "PROVISION_RELEASED_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "INSURANCE_BACK_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "DOWN_PAYMENT_BACK_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "FEES_KEPT_AMOUNT", table: "LND_CF_CANCELLATIONS");
        }
    }
}
